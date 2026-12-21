using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PopTranslator;

public sealed record LanguageItem(string Code, string Title);
public sealed record EngineItem(string Name, string Title);

/// <summary>What the button next to an error message does.</summary>
public enum NoteAction { None, InstallOllama, OpenModelManager }

/// <summary>State of the translation popup (the Mac app's TranslatorModel).</summary>
public sealed class TranslatorViewModel : Observable
{
    string sourceText = "", translation = "", source = "en", target = "ko", status = "";
    string model = Settings.Current.Model;
    Formality formality = FormalityInfo.Parse(Settings.Current.Formality);
    string? note;
    NoteAction noteAction;
    bool isWorking, pinned, ollamaReachable = true, suppressTranslate;
    List<string> installed = new();
    List<EngineItem> engineChoices = new();
    CancellationTokenSource? running;

    public TranslatorViewModel() => RebuildEngineChoices();

    public IReadOnlyList<LanguageItem> LanguageChoices { get; } =
        Languages.Common.Select(c => new LanguageItem(c, Languages.KoreanName(c))).ToList();

    public string SourceText { get => sourceText; set => Set(ref sourceText, value ?? ""); }
    public string Translation { get => translation; private set => Set(ref translation, value); }
    public string Status { get => status; private set => Set(ref status, value); }
    public bool IsWorking { get => isWorking; private set => Set(ref isWorking, value); }
    public bool Pinned { get => pinned; set => Set(ref pinned, value); }
    public bool OllamaReachable { get => ollamaReachable; private set => Set(ref ollamaReachable, value); }

    public string? Note { get => note; private set { if (Set(ref note, value)) OnChanged(nameof(HasNote)); } }
    public bool HasNote => note != null;
    public NoteAction NoteAction
    {
        get => noteAction;
        private set { if (Set(ref noteAction, value)) { OnChanged(nameof(HasNoteAction)); OnChanged(nameof(NoteActionTitle)); } }
    }
    public bool HasNoteAction => noteAction != NoteAction.None;
    public string NoteActionTitle => noteAction == NoteAction.InstallOllama ? "Ollama 받기" : "모델 관리 열기";

    /// <summary>Picking a language in the popup translates again.</summary>
    public string Source
    {
        get => source;
        set { if (!string.IsNullOrEmpty(value) && Set(ref source, value) && !suppressTranslate) Translate(); }
    }

    public string Target
    {
        get => target;
        set { if (!string.IsNullOrEmpty(value) && Set(ref target, value) && !suppressTranslate) Translate(); }
    }

    /// <summary>The Ollama model in use. Picking one in the popup translates again.</summary>
    public string Model
    {
        get => model;
        set { if (!string.IsNullOrEmpty(value) && value != model) SetEngine(value, retranslate: true); }
    }

    public Formality Formality => formality;

    /// <summary>Installed models that aren't hidden; the one in use is always listed, even if hidden or missing.</summary>
    public List<EngineItem> EngineChoices { get => engineChoices; private set => Set(ref engineChoices, value); }

    public IReadOnlyList<string> InstalledModels => installed;

    public bool IsHidden(string name) => Settings.Current.HiddenModels.Contains(name);

    public void SetModelVisible(string name, bool visible)
    {
        var hidden = Settings.Current.HiddenModels;
        hidden.Remove(name);
        if (!visible) hidden.Add(name);
        hidden.Sort(StringComparer.Ordinal);
        Settings.Current.Save();
        RebuildEngineChoices();
    }

    void RebuildEngineChoices()
    {
        var models = installed.Where(m => !IsHidden(m) || m == model).ToList();
        if (!models.Contains(model)) models.Insert(0, model);
        EngineChoices = models.Select(m => new EngineItem(m, OllamaClient.ShortTitle(m))).ToList();
    }

    public async Task RefreshModelsAsync()
    {
        try
        {
            installed = (await OllamaClient.InstalledModelsAsync()).Select(m => m.Name).ToList();
            OllamaReachable = true;
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            OllamaReachable = false;
        }
        RebuildEngineChoices();
    }

    /// <summary>Blocking refresh for the tray menu, which is filled in right before it opens. Ollama runs locally and answers in milliseconds.</summary>
    public void RefreshModelsNow()
    {
        try
        {
            var list = Task.Run(() => OllamaClient.InstalledModelsAsync(TimeSpan.FromMilliseconds(400))).GetAwaiter().GetResult();
            installed = list.Select(m => m.Name).ToList();
            OllamaReachable = true;
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            OllamaReachable = false;
        }
        RebuildEngineChoices();
    }

    public void SetEngine(string name, bool retranslate)
    {
        model = name;
        Settings.Current.Model = name;
        Settings.Current.Save();
        OnChanged(nameof(Model));
        RebuildEngineChoices();
        OllamaClient.WarmUp(name);
        if (retranslate) Translate();
    }

    public void SetFormality(Formality value, bool retranslate)
    {
        if (value == formality) return;
        formality = value;
        Settings.Current.Formality = value.Key();
        Settings.Current.Save();
        OnChanged(nameof(Formality));
        if (retranslate) Translate();
    }

    /// <summary>
    /// After models were added or deleted: refresh, and if the model in use was deleted, switch to
    /// the default model, then TranslateGemma, then any visible model.
    /// </summary>
    public void ModelsDidChange()
    {
        RefreshModelsNow();
        if (!OllamaReachable || installed.Contains(model)) return;
        string? fallback = new[] { OllamaClient.DefaultModel, "translategemma:4b" }.FirstOrDefault(installed.Contains)
            ?? installed.FirstOrDefault(m => !IsHidden(m));
        if (fallback != null) SetEngine(fallback, retranslate: false);
    }

    /// <summary>New text from Ctrl+C C: detect languages and translate.</summary>
    public void Start(string text)
    {
        var (s, t) = Languages.DefaultPair(text);
        suppressTranslate = true;
        SourceText = text;
        Source = s;
        Target = t;
        suppressTranslate = false;
        Translate();
    }

    public void SwapLanguages()
    {
        suppressTranslate = true;
        (Source, Target) = (target, source);
        if (translation.Length > 0) SourceText = translation;
        suppressTranslate = false;
        Translate();
    }

    public async void Translate()
    {
        running?.Cancel();
        string text = sourceText.Trim();
        if (text.Length == 0)
        {
            Translation = "";
            Status = "";
            IsWorking = false;
            return;
        }
        if (source == target)
        {
            suppressTranslate = true;
            Target = source == "ko" ? "en" : "ko";
            suppressTranslate = false;
        }

        var mine = running = new CancellationTokenSource();
        string usedModel = model;
        Formality tone = formality;
        Translation = "";
        Note = null;
        NoteAction = NoteAction.None;
        IsWorking = true;
        Status = "번역 중…";
        var clock = Stopwatch.StartNew();

        try
        {
            await OllamaClient.TranslateAsync(usedModel, tone, text, source, target,
                partial => { if (!mine.IsCancellationRequested) Translation = partial; }, mine.Token);
            if (mine.IsCancellationRequested) return;
            Status = clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "초 · "
                + OllamaClient.ShortTitle(usedModel) + (tone != Formality.Auto ? " · " + tone.Title() : "");
        }
        catch (Exception) when (mine.IsCancellationRequested)
        {
            // A newer translation replaced this one.
        }
        catch (Exception e)
        {
            Status = "";
            if (OllamaClient.IsConnectionError(e))
            {
                Note = "Ollama에 연결할 수 없어요. Ollama가 설치되어 켜져 있는지 확인하세요.";
                NoteAction = NoteAction.InstallOllama;
            }
            else if (e.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                Note = $"{OllamaClient.ShortTitle(usedModel)} 모델이 아직 없어요. 모델 관리에서 받아 주세요.";
                NoteAction = NoteAction.OpenModelManager;
            }
            else
            {
                Note = e.Message;
            }
        }
        finally
        {
            if (running == mine) IsWorking = false;
        }
    }

    public void CopyResult()
    {
        if (translation.Length == 0) return;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetText(translation);
                Status = "번역문을 복사했어요";
                return;
            }
            catch (COMException)
            {
                Thread.Sleep(30);  // another app has the clipboard open; try again shortly
            }
        }
        Status = "클립보드를 쓸 수 없어요. 다시 시도해 주세요.";
    }
}
