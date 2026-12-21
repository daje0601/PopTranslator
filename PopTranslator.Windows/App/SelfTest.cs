using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PopTranslator;

/// <summary>
/// `PopTranslator.exe --selftest "text" [--tone formal|informal] [--model name] [--out result.txt]`:
/// detects the language and translates with the installed default models, without any window.
/// Prints to the console it was started from, and to --out if given.
/// </summary>
static class SelfTest
{
    public static int Run(string[] args)
    {
        Native.AttachConsole(-1);  // a WinExe has no console of its own
        string? outPath = Arg(args, "--out");
        using var file = outPath != null ? new StreamWriter(outPath) { AutoFlush = true } : null;
        void Print(string line)
        {
            Console.WriteLine(line);
            file?.WriteLine(line);
        }

        string text = Arg(args, "--selftest") ?? "Break a leg tonight!";
        var tone = FormalityInfo.Parse(Arg(args, "--tone"));
        return Task.Run(async () =>
        {
            var (source, target) = Languages.DefaultPair(text);
            Print($"원문: {text}\n감지: {source} → {target}, 말투: {tone.Title()}, Ollama: {Settings.Current.OllamaUrl}");

            System.Collections.Generic.List<OllamaModel> models;
            try
            {
                models = await OllamaClient.InstalledModelsAsync();
            }
            catch (Exception e)
            {
                Print($"Ollama 연결 실패: {e.Message}");
                return 1;
            }
            Print("설치된 모델: " + string.Join(", ", models.Select(m => $"{m.Title} ({m.SizeText})")));

            string[] names = Arg(args, "--model") is { } one
                ? new[] { one }
                : new[] { OllamaClient.DefaultModel, "translategemma:4b" }.Where(n => models.Any(m => m.Name == n)).ToArray();
            if (names.Length == 0) Print("시험할 모델이 없어요 (--model 이름 으로 지정하세요)");

            int failures = 0;
            foreach (string name in names)
            {
                int chunks = 0;
                string last = "";
                var clock = Stopwatch.StartNew();
                try
                {
                    await OllamaClient.TranslateAsync(name, tone, text, source, target, p => { chunks++; last = p; }, CancellationToken.None);
                    Print($"[{name}] {clock.Elapsed.TotalSeconds:0.0}초, {chunks}조각: {last}");
                }
                catch (Exception e)
                {
                    failures++;
                    Print($"[{name}] 실패: {e.Message}");
                }
            }
            return failures == 0 && names.Length > 0 ? 0 : 1;
        }).GetAwaiter().GetResult();
    }

    static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
