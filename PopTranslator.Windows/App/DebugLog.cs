using System;
using System.IO;

namespace PopTranslator;

/// <summary>
/// Opt-in trace of window events, for problems that only show up on someone else's PC.
/// Writes only while %APPDATA%\PopTranslator\debug.log exists: create that empty file to turn it on, delete it to turn it off.
/// </summary>
static class DebugLog
{
    static readonly string file = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PopTranslator", "debug.log");

    public static void Write(string message)
    {
        if (!File.Exists(file)) return;  // checked every time, so deleting the file stops it right away
        try { File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}"); }
        catch (IOException) { }
    }
}
