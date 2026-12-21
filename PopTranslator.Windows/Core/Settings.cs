using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PopTranslator;

/// <summary>User settings, kept in %APPDATA%\PopTranslator\settings.json.</summary>
public sealed class Settings
{
    /// <summary>The Ollama model used for translation.</summary>
    public string Model { get; set; } = OllamaClient.DefaultModel;

    /// <summary>"auto", "formal" or "informal".</summary>
    public string Formality { get; set; } = "auto";

    /// <summary>Ollama models the user unchecked in the model manager (kept installed, just not offered).</summary>
    public List<string> HiddenModels { get; set; } = new();

    /// <summary>Where Ollama listens. Change it to use Ollama on another computer.</summary>
    public string OllamaUrl { get; set; } = "http://127.0.0.1:11434";

    public bool ShownWelcome { get; set; }

    static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PopTranslator");
    static readonly string FilePath = Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Settings Current { get; } = Load();

    static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // A broken settings file shouldn't stop the app; it is rewritten on the next change.
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"PopTranslator: could not save settings: {e.Message}");
        }
    }
}
