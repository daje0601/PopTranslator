using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PopTranslator;

/// <summary>State of the model manager window (the Mac app's ModelManager). It outlives the window, so downloads keep going when it is closed.</summary>
public sealed class ModelManagerViewModel : Observable
{
    readonly TranslatorViewModel translator;
    readonly Dictionary<string, PullRow> pulls = new();
    bool reachable = true;
    string? message;

    public ModelManagerViewModel(TranslatorViewModel translator)
    {
        this.translator = translator;
        Recommended = new ObservableCollection<RecommendedRow>(RecommendedModel.All.Select(r => new RecommendedRow(r)));
        translator.PropertyChanged += OnTranslatorChanged;
    }

    public ObservableCollection<InstalledRow> Installed { get; } = new();
    public ObservableCollection<RecommendedRow> Recommended { get; }

    /// <summary>Downloads typed in by hand (recommended ones show in their own row).</summary>
    public ObservableCollection<PullRow> OtherPulls { get; } = new();

    public bool Reachable { get => reachable; private set { if (Set(ref reachable, value)) OnChanged(nameof(Unreachable)); } }
    public bool Unreachable => !reachable;
    public string? Message { get => message; private set => Set(ref message, value); }

    public async Task RefreshAsync()
    {
        try
        {
            var models = await OllamaClient.InstalledModelsAsync();
            Installed.Clear();
            foreach (var m in models) Installed.Add(new InstalledRow(m, translator));
            Reachable = true;
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            Reachable = false;
        }
        UpdateRecommended();
    }

    bool IsInstalled(string name) => Installed.Any(m => m.Name == name || m.Name == name + ":latest");

    void UpdateRecommended()
    {
        foreach (var row in Recommended)
        {
            row.IsInstalled = IsInstalled(row.Name);
            row.Pull = pulls.GetValueOrDefault(row.Name);
        }
    }

    public async Task PullAsync(string rawName)
    {
        string name = rawName.Trim();
        if (name.Length == 0 || pulls.ContainsKey(name)) return;
        var row = new PullRow(name);
        pulls[name] = row;
        if (!RecommendedModel.All.Any(r => r.Name == name)) OtherPulls.Add(row);
        UpdateRecommended();
        Message = null;

        try
        {
            await OllamaClient.PullAsync(name, row.Update, row.Cancellation.Token);
            Message = $"{name} 받기 완료";
        }
        catch (Exception) when (row.Cancellation.IsCancellationRequested)
        {
            Message = $"{name} 받기를 취소했어요";
        }
        catch (Exception e)
        {
            Message = $"{name} 받기 실패: {e.Message}";
        }

        pulls.Remove(name);
        OtherPulls.Remove(row);
        row.Cancellation.Dispose();
        await RefreshAsync();
        translator.ModelsDidChange();
    }

    public void CancelPull(string name)
    {
        if (pulls.TryGetValue(name, out var row)) row.Cancellation.Cancel();
    }

    public async Task DeleteAsync(string name)
    {
        try
        {
            await OllamaClient.DeleteAsync(name);
            Message = $"{name}을(를) 삭제했어요";
        }
        catch (Exception e) when (e is OllamaException or System.Net.Http.HttpRequestException)
        {
            Message = $"{name} 삭제 실패: {e.Message}";
        }
        await RefreshAsync();
        translator.ModelsDidChange();
    }

    void OnTranslatorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TranslatorViewModel.Model))
            foreach (var row in Installed) row.RefreshInUse();
    }
}

public sealed class InstalledRow : Observable
{
    readonly TranslatorViewModel translator;

    public InstalledRow(OllamaModel model, TranslatorViewModel translator)
    {
        this.translator = translator;
        Name = model.Name;
        Title = model.Title;
        SizeText = model.SizeText;
    }

    public string Name { get; }
    public string Title { get; }
    public string SizeText { get; }

    /// <summary>Checked = offered in the engine list. Unchecking only hides it; the model stays installed.</summary>
    public bool IsShown
    {
        get => !translator.IsHidden(Name);
        set { translator.SetModelVisible(Name, value); OnChanged(); }
    }

    public bool IsInUse => translator.Model == Name;
    public void RefreshInUse() => OnChanged(nameof(IsInUse));
}

public sealed class RecommendedRow : Observable
{
    bool isInstalled;
    PullRow? pull;

    public RecommendedRow(RecommendedModel model)
    {
        Name = model.Name;
        Note = model.Note;
    }

    public string Name { get; }
    public string Note { get; }

    public bool IsInstalled
    {
        get => isInstalled;
        set { if (Set(ref isInstalled, value)) OnChanged(nameof(CanPull)); }
    }

    public PullRow? Pull
    {
        get => pull;
        set { if (Set(ref pull, value)) { OnChanged(nameof(IsPulling)); OnChanged(nameof(CanPull)); } }
    }

    public bool IsPulling => pull != null;
    public bool CanPull => !isInstalled && pull == null;
}

public sealed class PullRow : Observable
{
    string text = "준비 중";
    double fraction;
    bool isIndeterminate = true;

    public PullRow(string name) => Name = name;

    public string Name { get; }
    public CancellationTokenSource Cancellation { get; } = new();
    public string Text { get => text; private set => Set(ref text, value); }
    public double Fraction { get => fraction; private set => Set(ref fraction, value); }
    public bool IsIndeterminate { get => isIndeterminate; private set => Set(ref isIndeterminate, value); }

    public void Update(PullProgress progress)
    {
        Text = progress.Text;
        if (progress.Fraction is double f)
        {
            Fraction = f;
            IsIndeterminate = false;
        }
        else
        {
            IsIndeterminate = true;
        }
    }
}
