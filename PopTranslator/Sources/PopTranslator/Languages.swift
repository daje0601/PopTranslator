import Foundation
import NaturalLanguage

/// Language codes are BCP-47 style identifiers such as "en", "ko", "ja", "zh-Hans".
enum Languages {
    static let common = ["ko", "en", "ja", "zh-Hans", "zh-Hant", "de", "fr", "es", "it", "pt", "ru", "vi", "th", "id"]

    /// Detects the language of `text`. Text that is mostly Hangul is always Korean,
    /// which keeps mixed text such as "이 함수는 Redis를 쓴다" from being misread.
    static func detect(_ text: String) -> String {
        var letters = 0, hangul = 0
        for scalar in text.unicodeScalars where scalar.properties.isAlphabetic {
            letters += 1
            if (0xAC00...0xD7A3).contains(scalar.value) || (0x1100...0x11FF).contains(scalar.value)
                || (0x3130...0x318F).contains(scalar.value) {
                hangul += 1
            }
        }
        if letters > 0, hangul * 3 >= letters { return "ko" }

        let recognizer = NLLanguageRecognizer()
        recognizer.processString(text)
        guard let (lang, confidence) = recognizer.languageHypotheses(withMaximum: 1).first,
              lang != .undetermined else { return "en" }
        // Short or code-like ASCII text ("universalAccessAuthWarn", "fallback") gets low-confidence
        // guesses such as German; treat it as English. Real German/French scores much higher ("Danke" 0.96).
        if confidence < 0.5, text.unicodeScalars.allSatisfy(\.isASCII) { return "en" }
        return lang.rawValue
    }

    /// Korean text goes to English; everything else goes to Korean.
    static func defaultPair(for text: String) -> (source: String, target: String) {
        let source = detect(text)
        return (source, source == "ko" ? "en" : "ko")
    }

    /// "en" → "영어" (for the UI).
    static func koreanName(_ code: String) -> String {
        Locale(identifier: "ko").localizedString(forIdentifier: code) ?? code
    }

    /// "en" → "English", "zh-Hans" → "Chinese" (for prompts).
    static func englishName(_ code: String) -> String {
        Locale(identifier: "en").localizedString(forLanguageCode: code) ?? code
    }
}
