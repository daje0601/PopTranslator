using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PopTranslator;

/// <summary>
/// `CoreCheck --bench [--models a,b] [--rounds 3] [--sustain 60] [--idle 30] [--out bench.json]`
/// Measures translation speed with exactly the app's prompts and Ollama calls, per model:
///   cold    – first translation after the model was unloaded (includes loading it into memory)
///   warm    – the 6 test sentences × rounds, model already loaded (what each Ctrl+C C feels like)
///   sustain – translating non-stop for N seconds (for heat and power, measured by a separate sampler)
/// Phase start/end times (Unix ms) go into the JSON so sensor logs can be matched to them.
/// </summary>
static class Bench
{
    static readonly (string Source, string Target, string Text)[] Samples =
    {
        ("en", "ko", "We should circle back on this after the stand-up; I don't want to boil the ocean before we have buy-in from legal."),
        ("en", "ko", "To reduce latency, the service caches embeddings in Redis and falls back to recomputing them when the cache misses."),
        ("en", "ko", "It's raining cats and dogs, so let's just order in tonight."),
        ("ko", "en", "이번 분기에는 신규 기능 출시보다 기존 사용자의 이탈을 줄이는 데 집중하기로 했습니다."),
        ("ko", "en", "회의 끝나고 잠깐 얘기 좀 할 수 있을까요? 급한 건 아니에요."),
        ("ko", "en", "이 함수는 입력값이 비어 있으면 예외를 던지지 않고 빈 배열을 반환합니다."),
    };

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static string Url(string path) => Settings.Current.OllamaUrl.TrimEnd('/') + "/" + path;
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    sealed record Run(string Direction, double FirstTokenS, double TotalS, long OutputTokens, double TokensPerSecond, double LoadS, string Output);

    public static async Task<int> RunAsync(string[] args)
    {
        string[] models = (Arg(args, "--models") ?? $"{OllamaClient.DefaultModel},translategemma:4b").Split(',');
        int rounds = int.Parse(Arg(args, "--rounds") ?? "3");
        int sustainSeconds = int.Parse(Arg(args, "--sustain") ?? "60");
        int idleSeconds = int.Parse(Arg(args, "--idle") ?? "30");
        string outPath = Arg(args, "--out") ?? "bench.json";

        var phases = new List<(string Name, long Start, long End)>();
        var results = new Dictionary<string, object>();
        var sampler = new WinSampler(TimeSpan.FromSeconds(1));  // Windows only; on the Mac run macmon alongside
        async Task Phase(string name, Func<Task> body)
        {
            long start = Now;
            await body();
            phases.Add((name, start, Now));
        }

        foreach (string model in models)
        {
            Console.WriteLine($"\n=== {model} ===");
            await UnloadAllAsync();
            await Phase($"idle:{model}", () => Task.Delay(TimeSpan.FromSeconds(idleSeconds)));  // cool down; sensor baseline

            Run? cold = null;
            await Phase($"cold:{model}", async () => cold = await TranslateOnce(model, Samples[0]));
            Console.WriteLine($"cold: {cold!.TotalS:0.00}s (로딩 {cold.LoadS:0.00}s) → {cold.Output}");
            var (size, vram) = await LoadedSizeAsync(model);
            Console.WriteLine($"memory: {OllamaClient.FormatBytes(size)} (GPU {OllamaClient.FormatBytes(vram)})");

            var warm = new List<Run>();
            await Phase($"warm:{model}", async () =>
            {
                for (int r = 0; r < rounds; r++)
                    foreach (var sample in Samples)
                    {
                        var run = await TranslateOnce(model, sample);
                        warm.Add(run);
                        if (r == 0) Console.WriteLine($"  {run.Direction} {run.TotalS:0.00}s, 첫 글자 {run.FirstTokenS:0.00}s, {run.TokensPerSecond:0} tok/s → {run.Output}");
                    }
            });

            int sustained = 0;
            await Phase($"sustain:{model}", async () =>
            {
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < sustainSeconds)
                {
                    await TranslateOnce(model, Samples[sustained % Samples.Length]);
                    sustained++;
                }
            });

            var summary = new
            {
                cold_total_s = cold.TotalS,
                cold_load_s = cold.LoadS,
                memory_bytes = size,
                memory_gpu_bytes = vram,
                warm_count = warm.Count,
                warm_total_median_s = Median(warm.Select(w => w.TotalS)),
                warm_total_max_s = warm.Max(w => w.TotalS),
                warm_first_token_median_s = Median(warm.Select(w => w.FirstTokenS)),
                warm_en_ko_median_s = Median(warm.Where(w => w.Direction == "en→ko").Select(w => w.TotalS)),
                warm_ko_en_median_s = Median(warm.Where(w => w.Direction == "ko→en").Select(w => w.TotalS)),
                tokens_per_second_mean = warm.Average(w => w.TokensPerSecond),
                sustain_seconds = sustainSeconds,
                sustain_translations = sustained,
                outputs = warm.Take(Samples.Length).Select(w => w.Output).ToArray(),
            };
            results[model] = summary;
            Console.WriteLine($"warm: 중앙값 {summary.warm_total_median_s:0.00}s (최대 {summary.warm_total_max_s:0.00}s), 첫 글자 {summary.warm_first_token_median_s:0.00}s, "
                + $"{summary.tokens_per_second_mean:0} tok/s · sustain {sustainSeconds}s 동안 {sustained}문장");
        }

        await UnloadAllAsync();
        var samples = await sampler.StopAsync();
        var resources = WinSampler.Summarize(phases, samples);
        if (resources.Count > 0)
        {
            Console.WriteLine("\n| 구간 | 초 | 전체 CPU 평균 (최고) | Ollama CPU | RAM 사용 평균 | Ollama 메모리 최고 |");
            Console.WriteLine("|---|---|---|---|---|---|");
            foreach (var r in resources)
                Console.WriteLine($"| {r.Name} | {r.Seconds:0} | {r.CpuPercentMean:0}% ({r.CpuPercentMax:0}%) | {r.OllamaCpuPercentMean:0}% "
                    + $"| {r.RamUsedMeanBytes / 1e9:0.0} / {r.RamTotalBytes / 1e9:0.0} GB | {OllamaClient.FormatBytes(r.OllamaWorkingSetMaxBytes)} |");
        }
        var report = new
        {
            os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            arch = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(),
            cpu_count = Environment.ProcessorCount,
            ollama = Settings.Current.OllamaUrl,
            phases = phases.Select(p => new { name = p.Name, start = p.Start, end = p.End }),
            results,
            resources,
            samples,
        };
        await File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,  // records → cpu_percent_mean etc., like the rest of the file
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
        Console.WriteLine($"\n→ {outPath}");
        return 0;
    }

    static async Task<Run> TranslateOnce(string model, (string Source, string Target, string Text) sample)
    {
        var clock = Stopwatch.StartNew();
        double firstToken = -1;
        string output = "";
        ChatStats? stats = null;
        await OllamaClient.TranslateAsync(model, Formality.Auto, sample.Text, sample.Source, sample.Target,
            partial => { if (firstToken < 0) firstToken = clock.Elapsed.TotalSeconds; output = partial; },
            CancellationToken.None, s => stats = s);
        double total = clock.Elapsed.TotalSeconds;
        return new Run($"{sample.Source}→{sample.Target}", firstToken, total, stats?.OutputTokens ?? 0,
            stats?.TokensPerSecond ?? 0, (stats?.LoadNs ?? 0) / 1e9, output);
    }

    /// <summary>Unloads every model (keep_alive 0) and waits until Ollama reports none loaded.</summary>
    static async Task UnloadAllAsync()
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            var loaded = await LoadedModelsAsync();
            if (loaded.Count == 0) return;
            foreach (string name in loaded)
            {
                var body = new StringContent(JsonSerializer.Serialize(new { model = name, keep_alive = 0 }), Encoding.UTF8, "application/json");
                using var _ = await Http.PostAsync(Url("api/generate"), body);
            }
            await Task.Delay(500);
        }
    }

    static async Task<List<string>> LoadedModelsAsync()
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(Url("api/ps")));
        return doc.RootElement.GetProperty("models").EnumerateArray().Select(m => m.GetProperty("name").GetString()!).ToList();
    }

    static async Task<(long Size, long Vram)> LoadedSizeAsync(string model)
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(Url("api/ps")));
        foreach (var m in doc.RootElement.GetProperty("models").EnumerateArray())
            if (m.GetProperty("name").GetString() == model)
                return (m.GetProperty("size").GetInt64(), m.TryGetProperty("size_vram", out var v) ? v.GetInt64() : 0);
        return (0, 0);
    }

    static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0) return 0;
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
