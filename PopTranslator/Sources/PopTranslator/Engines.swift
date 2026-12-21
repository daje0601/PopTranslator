import Foundation
import Translation

struct EngineError: LocalizedError {
    let message: String
    init(_ message: String) { self.message = message }
    var errorDescription: String? { message }
}

protocol TranslationEngine {
    /// Streams the translation so far (each element is the whole text up to that point).
    func translate(_ text: String, source: String, target: String) -> AsyncThrowingStream<String, Error>
}

/// Register (tone) of the translation: automatic, formal or informal.
enum Formality: String, CaseIterable, Identifiable {
    case auto, formal, informal

    var id: String { rawValue }
    var title: String {
        switch self {
        case .auto: "자동"
        case .formal: "격식"
        case .informal: "반말"
        }
    }

    static var saved: Formality {
        get { Formality(rawValue: UserDefaults.standard.string(forKey: "formality") ?? "") ?? .auto }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: "formality") }
    }

    /// The instruction added to LLM prompts; nil for `.auto`.
    func instruction(target: String) -> String? {
        let t = Languages.englishName(target)
        let base = target.split(separator: "-").first.map(String.init) ?? target
        switch self {
        case .auto:
            return nil
        case .formal:
            let hint = ["ko": " (존댓말, e.g. -습니다/-요)", "ja": " (です/ます調)", "de": " (address the reader as Sie)",
                        "fr": " (address the reader as vous)", "es": " (address the reader as usted)"][base] ?? ""
            return "Use a formal, polite register in \(t)\(hint)."
        case .informal:
            let hint = ["ko": " (반말, e.g. -해/-야/-자)", "ja": " (タメ口, plain form)", "de": " (address the reader as du)",
                        "fr": " (address the reader as tu)", "es": " (address the reader as tú)"][base] ?? ""
            return "Use a casual, informal register in \(t)\(hint), as if talking to a close friend."
        }
    }
}

/// Which engine the user picked: Apple's built-in translator, or an Ollama model by name.
enum EngineChoice: Hashable {
    case apple
    case ollama(String)

    /// Most natural in our tests (tone, idioms) and fastest once loaded; translategemma:4b stays selectable.
    static let defaultModel = "gemma4:e2b"
    private static let key = "engine"

    var title: String {
        switch self {
        case .apple: "Apple 내장 번역"
        // "hf.co/KRAFTON/Raon-1-mini-gguf:Q4_K_M" → "Raon-1-mini-gguf:Q4_K_M"
        case .ollama(let model): model.split(separator: "/").last.map(String.init) ?? model
        }
    }

    /// Apple's translator has no formality option.
    var supportsFormality: Bool { self != .apple }

    func makeEngine(formality: Formality = .auto) -> TranslationEngine {
        switch self {
        case .apple: AppleEngine()
        case .ollama(let model): OllamaEngine(model: model, formality: formality)
        }
    }

    static var saved: EngineChoice {
        get {
            let raw = UserDefaults.standard.string(forKey: key) ?? "ollama:\(defaultModel)"
            return raw == "apple" ? .apple : .ollama(String(raw.dropFirst("ollama:".count)))
        }
        set {
            switch newValue {
            case .apple: UserDefaults.standard.set("apple", forKey: key)
            case .ollama(let model): UserDefaults.standard.set("ollama:\(model)", forKey: key)
            }
        }
    }
}

// MARK: - Apple (on-device, macOS 26+)

struct AppleEngine: TranslationEngine {
    func translate(_ text: String, source: String, target: String) -> AsyncThrowingStream<String, Error> {
        AsyncThrowingStream { continuation in
            let task = Task {
                do {
                    let src = Locale.Language(identifier: source)
                    let tgt = Locale.Language(identifier: target)
                    switch await LanguageAvailability().status(from: src, to: tgt) {
                    case .installed:
                        break
                    case .supported:
                        throw EngineError("\(Languages.koreanName(source))→\(Languages.koreanName(target)) 언어팩이 없어요. "
                            + "시스템 설정 › 일반 › 언어 및 지역 › 번역 언어에서 받아 주세요.")
                    default:
                        throw EngineError("Apple 번역은 \(Languages.koreanName(source))→\(Languages.koreanName(target))를 지원하지 않아요.")
                    }
                    let session = TranslationSession(installedSource: src, target: tgt)
                    let response = try await session.translate(text)
                    continuation.yield(response.targetText)
                    continuation.finish()
                } catch {
                    continuation.finish(throwing: error)
                }
            }
            continuation.onTermination = { _ in task.cancel() }
        }
    }
}

// MARK: - Ollama (local LLM server)

struct OllamaEngine: TranslationEngine {
    static let baseURL = URL(string: "http://127.0.0.1:11434")!
    /// How long Ollama keeps the model in memory after the last request, so the next popup is instant.
    static let keepAlive = "30m"

    let model: String
    var formality: Formality = .auto

    func messages(_ text: String, source: String, target: String) -> [[String: String]] {
        let s = Languages.englishName(source), t = Languages.englishName(target)
        let tone = formality.instruction(target: target)
        if model.lowercased().contains("translategemma") {
            // Official TranslateGemma format (two blank lines before the text), left untouched.
            let user = "You are a professional \(s) (\(source)) to \(t) (\(target)) translator. Your goal is to accurately "
                + "convey the meaning and nuances of the original \(s) text while adhering to \(t) grammar, "
                + "vocabulary, and cultural sensitivities.\nProduce only the \(t) translation, without any "
                + "additional explanations or commentary. Please translate the following \(s) text into \(t):"
                + "\n\n\n\(text)"
            // The tone goes in a system message: inside the prompt, TranslateGemma often ignores
            // "informal" for polite requests; as a system message it follows it (tested 2026-12-18).
            guard let tone else { return [["role": "user", "content": user]] }
            return [["role": "system", "content": tone], ["role": "user", "content": user]]
        }
        let style = tone ?? "Keep the original tone and formality (casual stays casual, polite stays polite)."
        let user = "Translate the following \(s) text into natural \(t). \(style) Convey the meaning of idioms rather "
            + "than translating them word for word, and keep line breaks. Output only the translation.\n\n\(text)"
        return [["role": "user", "content": user]]
    }

    func translate(_ text: String, source: String, target: String) -> AsyncThrowingStream<String, Error> {
        AsyncThrowingStream { continuation in
            let task = Task {
                do {
                    do {
                        try await stream(text, source, target, disableThinking: true, into: continuation)
                    } catch let error as EngineError where error.message.localizedCaseInsensitiveContains("think") {
                        // Some models (e.g. gpt-oss) refuse `think: false`; retry without it.
                        try await stream(text, source, target, disableThinking: false, into: continuation)
                    }
                    continuation.finish()
                } catch {
                    continuation.finish(throwing: error)
                }
            }
            continuation.onTermination = { _ in task.cancel() }
        }
    }

    private func stream(_ text: String, _ source: String, _ target: String, disableThinking: Bool,
                        into continuation: AsyncThrowingStream<String, Error>.Continuation) async throws {
        var body: [String: Any] = [
            "model": model,
            "stream": true,
            "keep_alive": Self.keepAlive,
            "options": ["temperature": 0],
            "messages": messages(text, source: source, target: target),
        ]
        if disableThinking { body["think"] = false }

        var request = URLRequest(url: Self.baseURL.appendingPathComponent("api/chat"))
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.timeoutInterval = 300
        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (bytes, response) = try await URLSession.shared.bytes(for: request)
        let status = (response as? HTTPURLResponse)?.statusCode ?? 0

        var output = ""
        for try await line in bytes.lines {
            guard let data = line.data(using: .utf8),
                  let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { continue }
            if let error = obj["error"] as? String { throw EngineError("Ollama(\(model)): \(error)") }
            if let piece = (obj["message"] as? [String: Any])?["content"] as? String, !piece.isEmpty {
                output += piece
                continuation.yield(output.trimmingCharacters(in: .whitespacesAndNewlines))
            }
            if obj["done"] as? Bool == true { break }
        }
        if status != 200 { throw EngineError("Ollama(\(model)) 응답 오류 \(status)") }
    }

    /// Names of installed models, minus embedding-only ones.
    static func installedModels() async throws -> [String] {
        var request = URLRequest(url: baseURL.appendingPathComponent("api/tags"))
        request.timeoutInterval = 3
        let (data, _) = try await URLSession.shared.data(for: request)
        return parseModels(data)
    }

    /// Blocking variant for building the menu bar menu, which must be filled in synchronously.
    /// Ollama runs locally and answers in milliseconds; returns nil if it doesn't answer within `timeout`.
    static func installedModelsNow(timeout: TimeInterval = 0.3) -> [String]? {
        final class Box: @unchecked Sendable { var models: [String]? }
        let box = Box()
        let done = DispatchSemaphore(value: 0)
        var request = URLRequest(url: baseURL.appendingPathComponent("api/tags"))
        request.timeoutInterval = timeout
        URLSession.shared.dataTask(with: request) { data, _, _ in
            if let data { box.models = parseModels(data) }
            done.signal()
        }.resume()
        _ = done.wait(timeout: .now() + timeout + 0.05)
        return box.models
    }

    private static func parseModels(_ data: Data) -> [String] {
        let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any]
        let models = (obj?["models"] as? [[String: Any]] ?? []).compactMap { $0["name"] as? String }
        return models.filter { !$0.localizedCaseInsensitiveContains("embed") }.sorted()
    }

    /// Loads the model into memory ahead of time so the first popup doesn't wait for it.
    static func warmUp(_ model: String) {
        var request = URLRequest(url: baseURL.appendingPathComponent("api/generate"))
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.httpBody = try? JSONSerialization.data(withJSONObject: ["model": model, "keep_alive": keepAlive])
        URLSession.shared.dataTask(with: request).resume()
    }

    static func isConnectionError(_ error: Error) -> Bool {
        guard let urlError = error as? URLError else { return false }
        return [.cannotConnectToHost, .cannotFindHost, .networkConnectionLost, .notConnectedToInternet]
            .contains(urlError.code)
    }
}
