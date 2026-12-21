using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace PopTranslator;

/// <summary>
/// Detects Ctrl+C pressed twice quickly anywhere in Windows with a low-level
/// keyboard hook. Unlike macOS, Windows needs no permission for this. The hook runs on its own thread,
/// so a busy UI thread can never make Windows drop it. Keys typed into apps running as administrator
/// are not seen (Windows blocks that for non-admin apps).
/// </summary>
sealed class DoubleCopyHook : IDisposable
{
    public event Action? DoubleCopy;

    /// <summary>Same as the Mac app: the second Ctrl+C must come within 0.5 s.</summary>
    static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    readonly Dispatcher dispatcher;
    Native.LowLevelKeyboardProc? proc;  // kept in a field so the GC doesn't collect the callback
    IntPtr hook;
    uint threadId;
    bool cIsDown;
    long lastPress = -1;

    public DoubleCopyHook(Dispatcher dispatcher) => this.dispatcher = dispatcher;

    public void Start()
    {
        var ready = new ManualResetEventSlim();
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            proc = HookProc;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) failure = new Win32Exception(Marshal.GetLastWin32Error());
            threadId = Native.GetCurrentThreadId();
            ready.Set();
            if (hook == IntPtr.Zero) return;
            // Windows calls the hook while this thread waits for messages.
            while (Native.GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
            Native.UnhookWindowsHookEx(hook);
        })
        { IsBackground = true, Name = "Ctrl+C C hook" };
        thread.Start();
        ready.Wait();
        if (failure != null) throw failure;
    }

    IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            if (info.vkCode == Native.VK_C)
            {
                int message = (int)wParam;
                if (message is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN)
                {
                    // Holding C repeats key-down events; only the first one counts.
                    if (!cIsDown)
                    {
                        cIsDown = true;
                        if (CtrlOnly()) OnCopyPress();
                    }
                }
                else if (message is Native.WM_KEYUP or Native.WM_SYSKEYUP)
                {
                    cIsDown = false;
                }
            }
        }
        return Native.CallNextHookEx(hook, nCode, wParam, lParam);
    }

    /// <summary>Ctrl without Alt (AltGr), Shift or Windows keys.</summary>
    static bool CtrlOnly() =>
        Native.IsDown(Native.VK_CONTROL) && !Native.IsDown(Native.VK_MENU) && !Native.IsDown(Native.VK_SHIFT)
        && !Native.IsDown(Native.VK_LWIN) && !Native.IsDown(Native.VK_RWIN);

    void OnCopyPress()
    {
        long now = Environment.TickCount64;
        if (lastPress >= 0 && now - lastPress <= Interval.TotalMilliseconds)
        {
            lastPress = -1;
            // Give the app in front time to finish copying before the clipboard is read.
            _ = Task.Delay(150).ContinueWith(_ => dispatcher.InvokeAsync(() => DoubleCopy?.Invoke()));
        }
        else
        {
            lastPress = now;
        }
    }

    public void Dispose()
    {
        if (threadId != 0) Native.PostThreadMessage(threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
    }
}
