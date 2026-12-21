import AppKit
import Combine

@MainActor
final class TranslatorModel: ObservableObject {
    @Published var sourceText = ""
    @Published private(set) var translation = ""
    @Published var source = "en"
    @Published var target = "ko"
    @Published private(set) var engine: EngineChoice = EngineChoice.saved
    @Published private(set) var formality: Formality = Formality.saved
    @Published private(set) var ollamaModels: [String] = []
    @Published private(set) var ollamaReachable = true
    /// Ollama models the user unchecked in the model manager (kept installed, just not offered).
    @Published private(set) var hiddenModels = Set(UserDefaults.standard.stringArray(forKey: "hiddenModels") ?? [])
    @Published private(set) var isWorking = false
    @Published private(set) var note: String?
    @Published private(set) var status = ""
    @Published var pinned = false

    private var task: Task<Void, Never>?

    /// Engines to offer: Apple plus the installed Ollama models that aren't hidden
    /// (the one in use is always listed, even if hidden or missing).
    var engineChoices: [EngineChoice] {
        var models = ollamaModels.filter { !hiddenModels.contains($0) || engine == .ollama($0) }
        if case .ollama(let saved) = engine, !models.contains(saved) { models.insert(saved, at: 0) }
        return [.apple] + models.map { .ollama($0) }
    }

    func setModel(_ name: String, visible: Bool) {
        if visible { hiddenModels.remove(name) } else { hiddenModels.insert(name) }
        UserDefaults.standard.set(hiddenModels.sorted(), forKey: "hiddenModels")
    }

    /// After models were added or deleted: refresh, and if the engine in use was deleted,
    /// switch to the default model, then TranslateGemma, then any visible model, then Apple.
    func modelsDidChange() {
        refreshModelsNow()
        guard ollamaReachable, case .ollama(let current) = engine, !ollamaModels.contains(current) else { return }
        let fallback = [EngineChoice.defaultModel, "translategemma:4b"].first { ollamaModels.contains($0) }
            ?? ollamaModels.first { !hiddenModels.contains($0) }
        setEngine(fallback.map { .ollama($0) } ?? .apple, retranslate: false)
    }

    /// Languages to offer, always including the ones in use.
    var languageChoices: [String] {
        var list = Languages.common
        for code in [source, target] where !list.contains(code) { list.append(code) }
        return list
    }

    func refreshModels() async {
        do {
            ollamaModels = try await OllamaEngine.installedModels()
            ollamaReachable = true
        } catch {
            ollamaReachable = false
        }
    }

    /// Synchronous refresh, for the menu bar menu (which is built right before it opens).
    func refreshModelsNow() {
        if let models = OllamaEngine.installedModelsNow() {
            ollamaModels = models
            ollamaReachable = true
        } else {
            ollamaReachable = false
        }
    }

    func setEngine(_ choice: EngineChoice, retranslate: Bool) {
        engine = choice
        EngineChoice.saved = choice
        if case .ollama(let model) = choice { OllamaEngine.warmUp(model) }
        if retranslate { translate() }
    }

    func setFormality(_ value: Formality, retranslate: Bool) {
        formality = value
        Formality.saved = value
        if retranslate && engine.supportsFormality { translate() }
    }

    /// New text from ⌘C C: detect languages and translate.
    func start(with text: String) {
        sourceText = text
        let pair = Languages.defaultPair(for: text)
        source = pair.source
        target = pair.target
        translate()
    }

    func swapLanguages() {
        (source, target) = (target, source)
        if !translation.isEmpty { sourceText = translation }
        translate()
    }

    func translate() {
        task?.cancel()
        let text = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else {
            translation = ""
            status = ""
            return
        }
        if source == target { target = (source == "ko") ? "en" : "ko" }

        translation = ""
        note = nil
        isWorking = true
        status = "번역 중…"
        let choice = engine, tone = formality, src = source, tgt = target
        let started = Date()

        task = Task {
            var used = choice
            do {
                do {
                    try await run(choice.makeEngine(formality: tone), text, src, tgt)
                } catch where choice != .apple && OllamaEngine.isConnectionError(error) {
                    // Ollama isn't running: fall back to Apple's on-device translator.
                    used = .apple
                    note = "Ollama에 연결할 수 없어 Apple 내장 번역으로 대신했어요. Ollama 앱이 켜져 있는지 확인하세요."
                    try await run(AppleEngine(), text, src, tgt)
                }
                status = String(format: "%.1f초 · %@", Date().timeIntervalSince(started), used.title)
                if used.supportsFormality && tone != .auto { status += " · \(tone.title)" }
            } catch is CancellationError {
                return
            } catch {
                if Task.isCancelled { return }
                note = error.localizedDescription
                status = ""
            }
            isWorking = false
        }
    }

    func cancel() {
        task?.cancel()
        isWorking = false
    }

    func copyResult() {
        guard !translation.isEmpty else { return }
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(translation, forType: .string)
        status = "번역문을 복사했어요"
    }

    private func run(_ engine: TranslationEngine, _ text: String, _ src: String, _ tgt: String) async throws {
        for try await partial in engine.translate(text, source: src, target: tgt) {
            try Task.checkCancellation()
            translation = partial
        }
        try Task.checkCancellation()
    }
}
