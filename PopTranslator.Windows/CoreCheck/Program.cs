using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PopTranslator;

// Checks the Core code against a real Ollama. Prints ✅/❌ per check and exits 1 if any failed.
// --pull-test <model>: also download, list and delete <model> (use a tiny model you don't have, e.g. smollm2:135m).
// --bench ...: speed benchmark instead of the checks (see Bench.cs).
// Windows consoles default to the legacy code page; Korean and ✅/❌ need UTF-8.
if (OperatingSystem.IsWindows()) Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Contains("--bench")) return await Bench.RunAsync(args);

int failures = 0;
void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "✅" : "❌")} {what}");
    if (!ok) failures++;
}

// 1. Language detection (same cases the Mac app was checked with, plus scripts Windows has to handle itself).
(string Text, string Expected)[] cases =
{
    ("universalAccessAuthWarn", "en"), ("fallback", "en"), ("Break a leg tonight!", "en"),
    ("The function returns null when the cache is empty.", "en"),
    ("Danke schön", "de"), ("Bonjour", "fr"), ("Hola, ¿cómo estás?", "es"), ("Obrigado, você é muito gentil", "pt"),
    ("이 함수는 Redis를 쓴다", "ko"), ("오늘 회의는 3시에 시작합니다.", "ko"),
    ("今日はいい天気ですね", "ja"), ("这个函数返回什么", "zh-Hans"), ("這個函數返回什麼", "zh-Hant"),
    ("Привет, как дела?", "ru"), ("สวัสดีครับ", "th"), ("Cảm ơn bạn rất nhiều", "vi"), ("Terima kasih banyak", "id"),
};
foreach (var (text, expected) in cases)
{
    string got = Languages.Detect(text);
    Check(got == expected, $"감지 \"{text}\" → {got}" + (got == expected ? "" : $" (기대: {expected})"));
}

// 2. Prompts: TranslateGemma gets the tone as a system message; other models inside the prompt.
var tg = Prompts.Messages("translategemma:4b", Formality.Informal, "Hi", "en", "ko");
Check(tg.Count == 2 && tg[0]["role"] == "system" && tg[0]["content"].Contains("반말"), "TranslateGemma 반말 → system 메시지");
var gm = Prompts.Messages("gemma4:e2b", Formality.Auto, "Hi", "en", "ko");
Check(gm.Count == 1 && gm[0]["content"].Contains("Keep the original tone"), "gemma4 자동 → 원문 말투 유지 지시");
Check(OllamaClient.ShortTitle("hf.co/KRAFTON/Raon-1-mini-gguf:Q4_K_M") == "Raon-1-mini-gguf:Q4_K_M", "긴 모델 이름 줄이기");
Check(OllamaClient.FormatBytes(7_480_000_000) == "7.48 GB" && OllamaClient.FormatBytes(522_700_000) == "522.7 MB", "크기 표시 (7.48 GB, 522.7 MB)");

// 3. Ollama: list, translate (streaming, tone), missing model.
var models = await OllamaClient.InstalledModelsAsync();
Check(models.Count > 0, "설치된 모델: " + string.Join(", ", models.Select(m => $"{m.Title} {m.SizeText}")));
string model = models.Any(m => m.Name == OllamaClient.DefaultModel) ? OllamaClient.DefaultModel : models[0].Name;

foreach (var (text, tone) in new[] { ("Break a leg tonight!", Formality.Auto), ("Could you send me the file by tomorrow?", Formality.Informal), ("Could you send me the file by tomorrow?", Formality.Formal) })
{
    var (src, tgt) = Languages.DefaultPair(text);
    int chunks = 0;
    string last = "";
    var sw = Stopwatch.StartNew();
    await OllamaClient.TranslateAsync(model, tone, text, src, tgt, p => { chunks++; last = p; }, CancellationToken.None);
    Check(chunks > 1 && last.Length > 0, $"번역 [{model}, {tone.Title()}] {sw.Elapsed.TotalSeconds:0.0}초, {chunks}조각: {last}");
}

try
{
    await OllamaClient.TranslateAsync("no-such-model:1b", Formality.Auto, "Hi", "en", "ko", _ => { }, CancellationToken.None);
    Check(false, "없는 모델 → 오류여야 함");
}
catch (OllamaException e)
{
    Check(e.Message.Contains("not found"), $"없는 모델 → {e.Message}");
}

// 4. Ollama not running: connection errors are recognised (the popup then shows the "Ollama 받기" button).
string saved = Settings.Current.OllamaUrl;
Settings.Current.OllamaUrl = "http://127.0.0.1:1";
try
{
    await OllamaClient.TranslateAsync(model, Formality.Auto, "Hi", "en", "ko", _ => { }, CancellationToken.None);
    Check(false, "꺼진 Ollama → 오류여야 함");
}
catch (Exception e)
{
    Check(OllamaClient.IsConnectionError(e), $"꺼진 Ollama → 연결 오류로 인식 ({e.GetType().Name})");
}
Settings.Current.OllamaUrl = saved;

// 5. Optional: pull (cancel, then full), list, delete.
int i = Array.IndexOf(args, "--pull-test");
if (i >= 0 && i + 1 < args.Length)
{
    string name = args[i + 1];
    Check(!models.Any(m => m.Name == name), $"{name}은(는) 아직 없음 (시험 조건)");

    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
    {
        try
        {
            await OllamaClient.PullAsync(name, _ => { }, cts.Token);
            Check(false, "1초 뒤 취소 → 취소되어야 함");
        }
        catch (OperationCanceledException)
        {
            Check(true, "받기 1초 뒤 취소됨");
        }
    }

    string lastText = "";
    await OllamaClient.PullAsync(name, p => lastText = p.Text, CancellationToken.None);
    var after = await OllamaClient.InstalledModelsAsync();
    Check(after.Any(m => m.Name == name), $"받기 완료 ({lastText}) → 목록에 있음");

    await OllamaClient.DeleteAsync(name);
    after = await OllamaClient.InstalledModelsAsync();
    Check(!after.Any(m => m.Name == name), "삭제 → 목록에서 사라짐");

    try { await OllamaClient.DeleteAsync("no-such-model:1b"); Check(false, "없는 모델 삭제 → 오류여야 함"); }
    catch (OllamaException e) { Check(true, $"없는 모델 삭제 → {e.Message}"); }
    try { await OllamaClient.PullAsync("no-such-model-xyz:1b", _ => { }, CancellationToken.None); Check(false, "없는 모델 받기 → 오류여야 함"); }
    catch (OllamaException e) { Check(true, $"없는 모델 받기 → {e.Message}"); }
}

Console.WriteLine(failures == 0 ? "\n모두 통과" : $"\n실패 {failures}개");
return failures == 0 ? 0 : 1;
