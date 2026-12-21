using System;
using System.Collections.Generic;

namespace PopTranslator;

/// <summary>Register (tone) of the translation: automatic, formal or informal.</summary>
public enum Formality { Auto, Formal, Informal }

public static class FormalityInfo
{
    public static readonly Formality[] All = { Formality.Auto, Formality.Formal, Formality.Informal };

    public static string Title(this Formality f) => f switch
    {
        Formality.Formal => "격식",
        Formality.Informal => "반말",
        _ => "자동",
    };

    public static string MenuTitle(this Formality f) => f switch
    {
        Formality.Formal => "격식 (존댓말)",
        Formality.Informal => "반말",
        _ => "자동 (원문 말투 유지)",
    };

    public static string Key(this Formality f) => f switch
    {
        Formality.Formal => "formal",
        Formality.Informal => "informal",
        _ => "auto",
    };

    public static Formality Parse(string? key) => key switch
    {
        "formal" => Formality.Formal,
        "informal" => Formality.Informal,
        _ => Formality.Auto,
    };

    /// <summary>The instruction added to LLM prompts; null for Auto. Same wording as the Mac app (Engines.swift).</summary>
    public static string? Instruction(this Formality f, string target)
    {
        string t = Languages.EnglishName(target);
        string b = target.Split('-')[0];
        switch (f)
        {
            case Formality.Formal:
            {
                string hint = b switch
                {
                    "ko" => " (존댓말, e.g. -습니다/-요)",
                    "ja" => " (です/ます調)",
                    "de" => " (address the reader as Sie)",
                    "fr" => " (address the reader as vous)",
                    "es" => " (address the reader as usted)",
                    _ => "",
                };
                return $"Use a formal, polite register in {t}{hint}.";
            }
            case Formality.Informal:
            {
                string hint = b switch
                {
                    "ko" => " (반말, e.g. -해/-야/-자)",
                    "ja" => " (タメ口, plain form)",
                    "de" => " (address the reader as du)",
                    "fr" => " (address the reader as tu)",
                    "es" => " (address the reader as tú)",
                    _ => "",
                };
                return $"Use a casual, informal register in {t}{hint}, as if talking to a close friend.";
            }
            default:
                return null;
        }
    }
}

/// <summary>Chat messages for Ollama. Keep in step with OllamaEngine.messages() in the Mac app.</summary>
public static class Prompts
{
    public static List<Dictionary<string, string>> Messages(string model, Formality formality, string text, string source, string target)
    {
        string s = Languages.EnglishName(source), t = Languages.EnglishName(target);
        string? tone = formality.Instruction(target);

        if (model.Contains("translategemma", StringComparison.OrdinalIgnoreCase))
        {
            // Official TranslateGemma format (two blank lines before the text), left untouched.
            string user = $"You are a professional {s} ({source}) to {t} ({target}) translator. Your goal is to accurately "
                + $"convey the meaning and nuances of the original {s} text while adhering to {t} grammar, "
                + $"vocabulary, and cultural sensitivities.\nProduce only the {t} translation, without any "
                + $"additional explanations or commentary. Please translate the following {s} text into {t}:"
                + $"\n\n\n{text}";
            // The tone goes in a system message: inside the prompt, TranslateGemma often ignores
            // "informal" for polite requests; as a system message it follows it.
            var list = new List<Dictionary<string, string>>();
            if (tone != null) list.Add(Message("system", tone));
            list.Add(Message("user", user));
            return list;
        }

        string style = tone ?? "Keep the original tone and formality (casual stays casual, polite stays polite).";
        string prompt = $"Translate the following {s} text into natural {t}. {style} Convey the meaning of idioms rather "
            + $"than translating them word for word, and keep line breaks. Output only the translation.\n\n{text}";
        return new List<Dictionary<string, string>> { Message("user", prompt) };
    }

    static Dictionary<string, string> Message(string role, string content) => new() { ["role"] = role, ["content"] = content };
}
