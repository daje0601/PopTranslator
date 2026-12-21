using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PopTranslator;

/// <summary>Language codes are BCP-47 style identifiers such as "en", "ko", "ja", "zh-Hans" (same as the Mac app).</summary>
public static class Languages
{
    public static readonly string[] Common =
        { "ko", "en", "ja", "zh-Hans", "zh-Hant", "de", "fr", "es", "it", "pt", "ru", "vi", "th", "id" };

    static readonly Dictionary<string, (string Korean, string English)> Names = new()
    {
        ["ko"] = ("한국어", "Korean"),
        ["en"] = ("영어", "English"),
        ["ja"] = ("일본어", "Japanese"),
        ["zh-Hans"] = ("중국어(간체)", "Simplified Chinese"),
        ["zh-Hant"] = ("중국어(번체)", "Traditional Chinese"),
        ["de"] = ("독일어", "German"),
        ["fr"] = ("프랑스어", "French"),
        ["es"] = ("스페인어", "Spanish"),
        ["it"] = ("이탈리아어", "Italian"),
        ["pt"] = ("포르투갈어", "Portuguese"),
        ["ru"] = ("러시아어", "Russian"),
        ["vi"] = ("베트남어", "Vietnamese"),
        ["th"] = ("태국어", "Thai"),
        ["id"] = ("인도네시아어", "Indonesian"),
    };

    /// <summary>"en" → "영어" (for the UI).</summary>
    public static string KoreanName(string code) => Names.TryGetValue(code, out var n) ? n.Korean : code;

    /// <summary>"en" → "English" (for prompts).</summary>
    public static string EnglishName(string code) => Names.TryGetValue(code, out var n) ? n.English : code;

    /// <summary>Korean text goes to English; everything else goes to Korean.</summary>
    public static (string Source, string Target) DefaultPair(string text)
    {
        string source = Detect(text);
        return (source, source == "ko" ? "en" : "ko");
    }

    /// <summary>
    /// Windows has no NLLanguageRecognizer (the Mac app's detector), so this looks at the writing
    /// system first and, for Latin text, at common words. As on the Mac, mostly-Hangul text is always
    /// Korean ("이 함수는 Redis를 쓴다"), and Latin text that doesn't clearly look like another language
    /// is English ("universalAccessAuthWarn", "fallback").
    /// </summary>
    public static string Detect(string text)
    {
        int letters = 0, hangul = 0, kana = 0, han = 0, cyrillic = 0, thai = 0, vietnamese = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            if (!Rune.IsLetter(r)) continue;
            letters++;
            int v = r.Value;
            if (v is >= 0xAC00 and <= 0xD7A3 or >= 0x1100 and <= 0x11FF or >= 0x3130 and <= 0x318F) hangul++;
            else if (v is >= 0x3040 and <= 0x30FF or >= 0x31F0 and <= 0x31FF or >= 0xFF66 and <= 0xFF9D) kana++;
            else if (v is >= 0x4E00 and <= 0x9FFF or >= 0x3400 and <= 0x4DBF or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x2FFFF) han++;
            else if (v is >= 0x0400 and <= 0x04FF) cyrillic++;
            else if (v is >= 0x0E00 and <= 0x0E7F) thai++;
            else if (v is >= 0x1EA0 and <= 0x1EF9 || (v <= 0xFFFF && VietnameseLetters.Contains((char)v))) vietnamese++;
        }

        if (letters == 0) return "en";
        if (hangul * 3 >= letters) return "ko";
        if (kana > 0 && (kana + han) * 2 >= letters) return "ja";
        if (han * 2 >= letters) return LooksTraditional(text) ? "zh-Hant" : "zh-Hans";
        if (cyrillic * 2 >= letters) return "ru";
        if (thai * 2 >= letters) return "th";
        if (vietnamese >= 2 || (vietnamese == 1 && letters < 20)) return "vi";
        return GuessLatin(text);
    }

    const string VietnameseLetters = "ơưđăƠƯĐĂ";

    // Characters that differ between the two scripts; whichever set appears more wins.
    const string TraditionalOnly = "這們個說對時會來為與國學開關問題從現還點經樣裡後發見讓實應體長東機車電話語書頭間無麼嗎號歡謝際";
    const string SimplifiedOnly = "这们个说对时会来为与国学开关问题从现还点经样里后发见让实应体长东机车电话语书头间无么吗号欢谢际";

    static bool LooksTraditional(string text) =>
        text.Count(c => TraditionalOnly.Contains(c)) > text.Count(c => SimplifiedOnly.Contains(c));

    static readonly (string Code, HashSet<string> Words, string Marks)[] Latin =
    {
        ("en", Words("the and is are was were of to in that it you this for with have has be not on at by from what how why my your we they will can do does"), ""),
        ("de", Words("der die das und ist nicht ich sie es ein eine zu mit den dem auf für von sich auch wir du danke schön bitte guten tag ja nein wie was wo"), "äöüß"),
        ("fr", Words("le la les et est un une des je vous pas du que qui ce bonjour merci avec pour dans sur nous il elle au aux mais oui non"), "èêçœùâî"),
        ("es", Words("el la los las y es un una del que no por para con se lo gracias hola está muy pero sí yo tú usted cómo qué"), "ñ¿¡"),
        ("it", Words("il lo gli e è di che non un una per con sono grazie ciao della del questo come anche ma si"), ""),
        ("pt", Words("o os as e é que não um uma para com obrigado obrigada você olá do da dos das em no na mas sim muito"), "ãõ"),
        ("id", Words("yang dan di ini itu dengan untuk tidak saya anda ke dari terima kasih apa ada akan bisa kami kita"), ""),
    };

    static HashSet<string> Words(string list) => new(list.Split(' '), StringComparer.Ordinal);

    /// <summary>Scores each language by common words and special letters; English wins ties and zero scores.</summary>
    static string GuessLatin(string text)
    {
        string lower = text.ToLowerInvariant();
        var words = new List<string>();
        var current = new StringBuilder();
        foreach (char c in lower + " ")
        {
            if (char.IsLetter(c)) { current.Append(c); continue; }
            if (current.Length > 0) { words.Add(current.ToString()); current.Clear(); }
        }

        string best = "en";
        int bestScore = 0;
        foreach (var (code, list, marks) in Latin)
        {
            int score = words.Count(list.Contains) + lower.Count(c => marks.Contains(c));
            if (score > bestScore) { best = code; bestScore = score; }
        }
        return best;
    }
}
