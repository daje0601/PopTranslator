using System;
using System.IO;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace PopTranslator;

/// <summary>The notification-area (tray) icon and its menu (the Mac app's menu bar menu).</summary>
sealed class TrayIcon : IDisposable
{
    readonly App app;
    readonly TranslatorViewModel model;
    readonly Forms.NotifyIcon icon;
    readonly Forms.ContextMenuStrip menu = new();

    public TrayIcon(App app, TranslatorViewModel model)
    {
        this.app = app;
        this.model = model;
        // Rebuilt every time it opens, so new models and settings show up. An empty menu cancels
        // opening by default, hence Cancel = false.
        menu.Opening += (_, e) => { Rebuild(); e.Cancel = false; };
        icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "PopTranslator · Ctrl+C C로 번역",
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) app.ShowTranslator(""); };

        if (!Settings.Current.ShownWelcome)
        {
            // Windows 11 hides new tray icons behind the ^ arrow, so say once where the app is.
            icon.ShowBalloonTip(8000, "PopTranslator가 실행됐어요",
                "글자를 선택하고 Ctrl+C를 빠르게 두 번 누르면 번역돼요. 설정은 작업 표시줄 오른쪽 아이콘에 있어요.",
                Forms.ToolTipIcon.Info);
            Settings.Current.ShownWelcome = true;
            Settings.Current.Save();
        }
    }

    static System.Drawing.Icon LoadIcon()
    {
        using Stream stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("app.ico")!;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    void Rebuild()
    {
        menu.Items.Clear();
        Label("Ctrl+C를 빠르게 두 번 누르면 번역");
        Item("번역 창 열기", () => app.ShowTranslator(""));
        Separator();

        Label("번역 엔진");
        model.RefreshModelsNow();
        foreach (var choice in model.EngineChoices)
        {
            string name = choice.Name;
            Item(choice.Title, () => model.SetEngine(name, retranslate: false), check: name == model.Model);
        }
        if (!model.OllamaReachable) Label("⚠ Ollama가 꺼져 있어요");
        Item("모델 관리…", app.ShowModelManager);
        Separator();

        Label("말투");
        foreach (var tone in FormalityInfo.All)
        {
            var value = tone;
            Item(tone.MenuTitle(), () => model.SetFormality(value, retranslate: false), check: tone == model.Formality);
        }
        Separator();

        Item("Windows 시작 시 자동 실행", AutoStart.Toggle, check: AutoStart.IsEnabled);
        Item("종료", app.Quit);
    }

    void Label(string text) => menu.Items.Add(new Forms.ToolStripMenuItem(text) { Enabled = false });
    void Separator() => menu.Items.Add(new Forms.ToolStripSeparator());

    void Item(string text, Action action, bool check = false)
    {
        var item = new Forms.ToolStripMenuItem(text) { Checked = check };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }
}

/// <summary>Launch at sign-in, through the current user's Run key (no admin rights needed).</summary>
static class AutoStart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "PopTranslator";

    static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>True only if the entry points at this exe (moving the exe turns it off until re-enabled).</summary>
    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value && value == Command;
        }
    }

    public static void Toggle()
    {
        bool enable = !IsEnabled;
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enable) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
