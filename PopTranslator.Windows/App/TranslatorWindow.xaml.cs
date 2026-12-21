using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace PopTranslator;

/// <summary>
/// The popup. Esc or clicking elsewhere hides it (unless pinned); it is reused, not recreated.
/// </summary>
public partial class TranslatorWindow : Window
{
    readonly TranslatorViewModel model;
    bool allowClose, syncingTone;

    public event Action<NoteAction>? NoteActionRequested;

    public TranslatorWindow(TranslatorViewModel model)
    {
        this.model = model;
        InitializeComponent();
        DataContext = model;
        SyncTone();
        model.PropertyChanged += OnModelChanged;
        Activated += (_, _) => DebugLog.Write("Activated");
        Deactivated += OnDeactivated;
        Closing += OnClosing;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <summary>Shows the popup next to the mouse pointer and translates <paramref name="text"/> (if any).</summary>
    public void ShowNear(string text)
    {
        if (text.Length > 0) model.Start(text);
        IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
        if (!IsVisible) Native.PlaceNearCursor(hwnd);
        DebugLog.Write($"ShowNear: {text.Length} chars");
        Show();
        Activate();
        Native.ForceForeground(hwnd);
        ResultBox.Focus();
        DebugLog.Write($"ShowNear done: visible={IsVisible} active={IsActive} inFront={Native.IsForeground(hwnd)}");
        _ = model.RefreshModelsAsync();
    }

    /// <summary>
    /// Hides the popup when the user clicks elsewhere. Not when the popup is still the foreground window:
    /// ForceForeground's AttachThreadInput hand-off sends a deactivation without anything else taking focus,
    /// and hiding then left an invisible window holding the focus.
    /// </summary>
    void OnDeactivated(object? sender, EventArgs e)
    {
        DebugLog.Write("Deactivated");
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (model.Pinned || IsActive || !IsVisible) return;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (Native.IsForeground(hwnd))
            {
                DebugLog.Write("Deactivated but still in front: activating again");
                Native.Reactivate(hwnd);  // Activate() would do nothing: the window is already in front
                return;
            }
            DebugLog.Write("Hide: clicked elsewhere");
            Hide();
        });
    }

    public void CloseForQuit()
    {
        allowClose = true;
        Close();
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (allowClose) return;
        e.Cancel = true;
        Hide();
    }

    void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        if (e.Key == Key.Escape)
        {
            if (e.OriginalSource is ComboBox { IsDropDownOpen: true } or ComboBoxItem) return;  // just close the list
            Hide();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && modifiers == ModifierKeys.Control)
        {
            model.Translate();
            e.Handled = true;
        }
        else if (e.Key == Key.C && modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            model.CopyResult();
            e.Handled = true;
        }
    }

    void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TranslatorViewModel.Formality)) SyncTone();
    }

    void SyncTone()
    {
        syncingTone = true;
        var button = model.Formality switch
        {
            Formality.Formal => ToneFormal,
            Formality.Informal => ToneInformal,
            _ => ToneAuto,
        };
        button.IsChecked = true;
        syncingTone = false;
    }

    void Tone_Checked(object sender, RoutedEventArgs e)
    {
        if (syncingTone || sender is not FrameworkElement { Tag: string key }) return;
        model.SetFormality(FormalityInfo.Parse(key), retranslate: true);
    }

    void Swap_Click(object sender, RoutedEventArgs e) => model.SwapLanguages();
    void Retranslate_Click(object sender, RoutedEventArgs e) => model.Translate();
    void Copy_Click(object sender, RoutedEventArgs e) => model.CopyResult();
    void NoteAction_Click(object sender, RoutedEventArgs e) => NoteActionRequested?.Invoke(model.NoteAction);
}
