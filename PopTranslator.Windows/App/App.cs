using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PopTranslator;

/// <summary>
/// Entry point. Lives in the notification area; Ctrl+C C opens the popup.
/// Test flags (see README): --selftest, --show "text", --models, --snapshot path.png.
/// </summary>
public sealed class App : Application
{
    readonly string[] args;
    readonly TranslatorViewModel model = new();
    ModelManagerViewModel? managerModel;
    TranslatorWindow? popup;
    ModelManagerWindow? manager;
    DoubleCopyHook? hook;
    TrayIcon? tray;

    App(string[] args) => this.args = args;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--selftest")) return SelfTest.Run(args);

        bool testRun = IsTestRun(args);
        using var mutex = new Mutex(true, @"Local\PopTranslator", out bool firstInstance);
        if (!firstInstance && !testRun)
        {
            MessageBox.Show("PopTranslator가 이미 실행 중이에요.\n작업 표시줄 오른쪽 알림 영역의 아이콘을 확인하세요.", "PopTranslator");
            return 0;
        }

        System.Windows.Forms.Application.EnableVisualStyles();
        var app = new App(args);
        app.Run();
        return 0;
    }

    /// <summary>Test runs open a window and quit; they don't install the hotkey or the tray icon, so they can run next to the real app.</summary>
    static bool IsTestRun(string[] args) => args.Any(a => a is "--show" or "--models" or "--snapshot");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        ThemeMode = ThemeMode.System;  // Windows 11 look, light or dark like the system

        if (!IsTestRun(args))
        {
            hook = new DoubleCopyHook(Dispatcher);
            hook.DoubleCopy += OnDoubleCopy;
            try
            {
                hook.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ctrl+C C 단축키를 켤 수 없어요: {ex.Message}", "PopTranslator");
            }
            tray = new TrayIcon(this, model);
            OllamaClient.WarmUp(model.Model);  // so the first popup doesn't wait for the model to load
        }
        _ = model.RefreshModelsAsync();

        int show = Array.IndexOf(args, "--show");
        if (show >= 0) ShowTranslator(show + 1 < args.Length ? args[show + 1] : "");
        if (args.Contains("--models")) ShowModelManager();

        int snapshot = Array.IndexOf(args, "--snapshot");
        if (snapshot >= 0 && snapshot + 1 < args.Length)
        {
            string path = args[snapshot + 1];
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                SaveSnapshot((Window?)manager ?? popup, path);
                Quit();
            };
            timer.Start();
        }
    }

    void OnDoubleCopy()
    {
        string? text = ReadClipboard()?.Trim();
        if (!string.IsNullOrEmpty(text)) ShowTranslator(text);
    }

    static string? ReadClipboard()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : null;
            }
            catch (COMException)
            {
                Thread.Sleep(30);  // the copying app still has the clipboard open
            }
        }
        return null;
    }

    public void ShowTranslator(string text)
    {
        if (popup == null)
        {
            popup = new TranslatorWindow(model);
            popup.NoteActionRequested += action =>
            {
                if (action == NoteAction.OpenModelManager) ShowModelManager();
                else if (action == NoteAction.InstallOllama) OpenUrl("https://ollama.com/download");
            };
        }
        popup.ShowNear(text);
    }

    public void ShowModelManager()
    {
        managerModel ??= new ModelManagerViewModel(model);
        if (manager == null)
        {
            manager = new ModelManagerWindow(managerModel);
            manager.Closed += (_, _) => manager = null;
        }
        manager.Show();
        if (manager.WindowState == WindowState.Minimized) manager.WindowState = WindowState.Normal;
        manager.Activate();
        _ = managerModel.RefreshAsync();
    }

    public void Quit()
    {
        hook?.Dispose();
        tray?.Dispose();
        popup?.CloseForQuit();
        Shutdown();
    }

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    /// <summary>Test aid: saves the window's contents as a PNG (works without a visible desktop).</summary>
    static void SaveSnapshot(Window? window, string path)
    {
        if (window?.Content is not FrameworkElement root) return;
        var dpi = VisualTreeHelper.GetDpi(root);
        var size = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(SystemColors.WindowBrush, null, size);
            dc.DrawRectangle(new VisualBrush(root), null, size);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * dpi.DpiScaleX), (int)Math.Ceiling(size.Height * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
