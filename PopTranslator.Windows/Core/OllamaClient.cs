using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PopTranslator;

public sealed class OllamaException(string message) : Exception(message);

public sealed record OllamaModel(string Name, long Size)
{
    public string Title => OllamaClient.ShortTitle(Name);
    public string SizeText => OllamaClient.FormatBytes(Size);
}

/// <summary>Timings Ollama reports at the end of a reply (nanoseconds), for benchmarks.</summary>
public sealed record ChatStats(long LoadNs, long PromptTokens, long PromptNs, long OutputTokens, long OutputNs, long TotalNs)
{
    public double TokensPerSecond => OutputNs > 0 ? OutputTokens / (OutputNs / 1e9) : 0;
}

public sealed record PullProgress(string Status, long Completed, long Total)
{
    public double? Fraction => Total > 0 ? (double)Completed / Total : null;

    public string Text => Total > 0
        ? $"{Status} {OllamaClient.FormatBytes(Completed)} / {OllamaClient.FormatBytes(Total)}"
        : Status;
}

/// <summary>Models worth offering for translation, with a one-line note (same list as the Mac app).</summary>
public sealed record RecommendedModel(string Name, string Note)
{
    public static readonly RecommendedModel[] All =
    {
        new("gemma4:e2b", "기본 엔진 · 자연스럽고 빠름"),
        new("gemma4:e4b", "Gemma 4 큰 버전 · 더 무거움"),
        new("translategemma:4b", "번역 전용 · 가벼움"),
        new("translategemma:12b", "번역 전용 큰 버전 · 메모리를 많이 씀"),
    };
}

/// <summary>Ollama's native API (the same calls as the Mac app's OllamaEngine and ModelManager).</summary>
public static class OllamaClient
{
    /// <summary>Most natural in our tests (tone, idioms) and fast once loaded; translategemma:4b stays selectable.</summary>
    public const string DefaultModel = "gemma4:e2b";

    /// <summary>How long Ollama keeps the model in memory after the last request, so the next popup is instant.</summary>
    public const string KeepAlive = "30m";

    // UseProxy = false: Ollama runs on this PC (or the local network), and a system proxy would only
    // pass the selected text through another server.
    static readonly HttpClient Http = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5), UseProxy = false })
    {
        Timeout = Timeout.InfiniteTimeSpan,  // streams can run long; callers cancel instead
    };

    static Uri Endpoint(string path) => new(Settings.Current.OllamaUrl.TrimEnd('/') + "/" + path);

    /// <summary>"hf.co/KRAFTON/Raon-1-mini-gguf:Q4_K_M" → "Raon-1-mini-gguf:Q4_K_M".</summary>
    public static string ShortTitle(string model) => model.Split('/').Last();

    /// <summary>Decimal units, rounded like the Mac app (ByteCountFormatter): "65.37 GB", "522.7 MB", "3.3 GB".</summary>
    public static string FormatBytes(long bytes)
    {
        string[] units = { "bytes", "KB", "MB", "GB", "TB" };
        string[] formats = { "0", "0", "0.#", "0.##", "0.##" };
        double value = bytes;
        int unit = 0;
        while (value >= 1000 && unit < units.Length - 1) { value /= 1000; unit++; }
        return value.ToString(formats[unit], CultureInfo.InvariantCulture) + " " + units[unit];
    }

    /// <summary>True when Ollama isn't running (or isn't reachable at <see cref="Settings.OllamaUrl"/>).</summary>
    public static bool IsConnectionError(Exception e) =>
        e is HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError }
        || e.InnerException is System.Net.Sockets.SocketException
        || (e is TaskCanceledException && e.InnerException is TimeoutException);

    // MARK: Translation

    /// <summary>
    /// Streams the translation; <paramref name="onPartial"/> gets the whole text so far each time,
    /// <paramref name="onDone"/> (optional) Ollama's timings at the end.
    /// </summary>
    public static async Task TranslateAsync(string model, Formality formality, string text, string source, string target,
        Action<string> onPartial, CancellationToken ct, Action<ChatStats>? onDone = null)
    {
        try
        {
            await ChatAsync(model, formality, text, source, target, disableThinking: true, onPartial, onDone, ct);
        }
        catch (OllamaException e) when (e.Message.Contains("think", StringComparison.OrdinalIgnoreCase))
        {
            // Some models (e.g. gpt-oss) refuse `think: false`; retry without it.
            await ChatAsync(model, formality, text, source, target, disableThinking: false, onPartial, onDone, ct);
        }
    }

    static async Task ChatAsync(string model, Formality formality, string text, string source, string target,
        bool disableThinking, Action<string> onPartial, Action<ChatStats>? onDone, CancellationToken ct)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = model,
            ["stream"] = true,
            ["keep_alive"] = KeepAlive,
            ["options"] = new Dictionary<string, object> { ["temperature"] = 0 },
            ["messages"] = Prompts.Messages(model, formality, text, source, target),
        };
        if (disableThinking) body["think"] = false;

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint("api/chat")) { Content = Json(body) };
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

        var output = new StringBuilder();
        await foreach (var doc in ReadLines(response, ct))
        {
            using (doc)
            {
                var root = doc.RootElement;
                if (root.TryGetProperty("error", out var error))
                    throw new OllamaException($"Ollama({model}): {error.GetString()}");
                if (root.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content)
                    && content.GetString() is { Length: > 0 } piece)
                {
                    output.Append(piece);
                    onPartial(output.ToString().Trim());
                }
                if (root.TryGetProperty("done", out var done) && done.ValueKind == JsonValueKind.True)
                {
                    long Number(string key) => root.TryGetProperty(key, out var v) && v.TryGetInt64(out long n) ? n : 0;
                    onDone?.Invoke(new ChatStats(Number("load_duration"), Number("prompt_eval_count"), Number("prompt_eval_duration"),
                        Number("eval_count"), Number("eval_duration"), Number("total_duration")));
                    break;
                }
            }
        }
        if (!response.IsSuccessStatusCode)
            throw new OllamaException($"Ollama({model}) 응답 오류 {(int)response.StatusCode}");
    }

    // MARK: Models

    /// <summary>Installed models, minus embedding-only ones, sorted by name.</summary>
    public static async Task<List<OllamaModel>> InstalledModelsAsync(TimeSpan? timeout = null, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(3));
        using var response = await Http.GetAsync(Endpoint("api/tags"), cts.Token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));

        var list = new List<OllamaModel>();
        if (doc.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in models.EnumerateArray())
            {
                string? name = m.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (string.IsNullOrEmpty(name) || name.Contains("embed", StringComparison.OrdinalIgnoreCase)) continue;
                long size = m.TryGetProperty("size", out var s) && s.TryGetInt64(out long v) ? v : 0;
                list.Add(new OllamaModel(name, size));
            }
        }
        return list.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Downloads a model, reporting progress. Cancelling stops the download
    /// (Ollama keeps the partial files and resumes next time).
    /// </summary>
    public static async Task PullAsync(string name, Action<PullProgress> onProgress, CancellationToken ct)
    {
        var body = new Dictionary<string, object> { ["model"] = name, ["stream"] = true };
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint("api/pull")) { Content = Json(body) };
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

        var layers = new Dictionary<string, (long Completed, long Total)>();
        bool success = false;
        await foreach (var doc in ReadLines(response, ct))
        {
            using (doc)
            {
                var root = doc.RootElement;
                if (root.TryGetProperty("error", out var error))
                    throw new OllamaException(error.GetString() ?? "알 수 없는 오류");
                string raw = root.TryGetProperty("status", out var st) ? st.GetString() ?? "" : "";
                if (root.TryGetProperty("digest", out var digest) && root.TryGetProperty("total", out var t) && t.TryGetInt64(out long total))
                {
                    long completed = root.TryGetProperty("completed", out var c) && c.TryGetInt64(out long done) ? done : 0;
                    layers[digest.GetString() ?? ""] = (completed, total);
                }
                onProgress(new PullProgress(StatusText(raw), layers.Values.Sum(l => l.Completed), layers.Values.Sum(l => l.Total)));
                if (raw == "success") { success = true; break; }
            }
        }
        if (!success) throw new OllamaException("받기가 끝나지 않았어요 (모델 이름을 확인하세요)");
    }

    public static async Task DeleteAsync(string name)
    {
        var body = new Dictionary<string, object> { ["model"] = name };
        using var request = new HttpRequestMessage(HttpMethod.Delete, Endpoint("api/delete")) { Content = Json(body) };
        using var response = await Http.SendAsync(request);
        if (response.IsSuccessStatusCode) return;

        string text = await response.Content.ReadAsStringAsync();
        string? message = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("error", out var e)) message = e.GetString();
        }
        catch (JsonException) { /* not JSON: fall back to the status code */ }
        throw new OllamaException(message ?? $"응답 오류 {(int)response.StatusCode}");
    }

    /// <summary>Loads the model into memory ahead of time so the first popup doesn't wait for it.</summary>
    public static void WarmUp(string model) => _ = Task.Run(async () =>
    {
        try
        {
            var body = new Dictionary<string, object> { ["model"] = model, ["keep_alive"] = KeepAlive };
            using var response = await Http.PostAsync(Endpoint("api/generate"), Json(body));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Ollama isn't running: the popup says so when it's used.
        }
    });

    // MARK: Helpers

    static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    /// <summary>Ollama streams one JSON object per line.</summary>
    static async IAsyncEnumerable<JsonDocument> ReadLines(HttpResponseMessage response, [EnumeratorCancellation] CancellationToken ct)
    {
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (TryParse(line) is { } doc) yield return doc;
        }
    }

    static JsonDocument? TryParse(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        try { return JsonDocument.Parse(line); }
        catch (JsonException) { return null; }
    }

    static string StatusText(string status)
    {
        if (status.StartsWith("pulling manifest", StringComparison.Ordinal)) return "목록 확인 중";
        if (status.StartsWith("pulling", StringComparison.Ordinal) || status.StartsWith("downloading", StringComparison.Ordinal)) return "내려받는 중";
        if (status.StartsWith("verifying", StringComparison.Ordinal)) return "확인 중";
        if (status.StartsWith("writing", StringComparison.Ordinal) || status.StartsWith("removing", StringComparison.Ordinal)) return "마무리 중";
        if (status == "success") return "완료";
        return status;
    }
}
