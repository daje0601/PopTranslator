import AppKit

// `PopTranslator --selftest ["text"] [--tone auto|formal|informal]`:
// translate once with every engine in the terminal, then exit.
if let i = CommandLine.arguments.firstIndex(of: "--selftest") {
    let args = CommandLine.arguments
    let text = i + 1 < args.count ? args[i + 1] : "It's raining cats and dogs, so let's just order in tonight."
    let tone = args.firstIndex(of: "--tone").flatMap { $0 + 1 < args.count ? Formality(rawValue: args[$0 + 1]) : nil } ?? .auto
    Task { @MainActor in
        await SelfTest.run(text, tone: tone)
        exit(0)
    }
    RunLoop.main.run()
}

// `PopTranslator --models-test <model>`: download the model through the app's code path, then delete it.
// Use a tiny model you don't already have (e.g. smollm2:135m).
if let i = CommandLine.arguments.firstIndex(of: "--models-test"), i + 1 < CommandLine.arguments.count {
    let name = CommandLine.arguments[i + 1]
    Task { @MainActor in
        let before = (try? await OllamaEngine.installedModelDetails().map(\.name)) ?? []
        guard !before.contains(name) else { print("\(name)은(는) 이미 있어서 시험하지 않아요"); exit(1) }
        var last = ""
        do {
            for try await p in OllamaEngine.pull(name) where p.text != last {
                last = p.text
                if p.fraction == nil || Int((p.fraction ?? 0) * 100) % 25 == 0 { print("받기:", p.text) }
            }
            let afterPull = try await OllamaEngine.installedModelDetails()
            print("받은 뒤 목록에 있음:", afterPull.contains { $0.name == name }, afterPull.first { $0.name == name }?.sizeText ?? "")
            try await OllamaEngine.delete(name)
            let afterDelete = try await OllamaEngine.installedModelDetails().map(\.name)
            print("삭제 뒤 목록에 있음:", afterDelete.contains(name))
            do { try await OllamaEngine.delete("no-such-model:1b") } catch { print("없는 모델 삭제 오류:", error.localizedDescription) }
            do { for try await _ in OllamaEngine.pull("no-such-model-xyz:1b") {} } catch { print("없는 모델 받기 오류:", error.localizedDescription) }
        } catch {
            print("오류:", error.localizedDescription)
        }
        exit(0)
    }
    RunLoop.main.run()
}

MainActor.assumeIsolated {
    let app = NSApplication.shared
    let delegate = AppDelegate()
    app.delegate = delegate
    app.setActivationPolicy(.accessory)
    app.run()
}

enum SelfTest {
    @MainActor
    static func run(_ text: String, tone: Formality) async {
        let pair = Languages.defaultPair(for: text)
        print("감지: \(pair.source) → \(pair.target), 말투: \(tone.title)")
        let models = (try? await OllamaEngine.installedModels()) ?? []
        print("Ollama 모델: \(models.isEmpty ? "(연결 안 됨)" : models.joined(separator: ", "))")

        var choices: [EngineChoice] = [.apple]
        for name in [EngineChoice.defaultModel, "translategemma:4b"] where models.contains(name) {
            choices.append(.ollama(name))
        }
        for choice in choices {
            let started = Date()
            var last = "", chunks = 0
            do {
                for try await partial in choice.makeEngine(formality: tone).translate(text, source: pair.source, target: pair.target) {
                    last = partial
                    chunks += 1
                }
                print(String(format: "[%@] %.2f초, 조각 %d개: %@", choice.title, Date().timeIntervalSince(started), chunks, last))
            } catch {
                print("[\(choice.title)] 오류: \(error.localizedDescription)")
            }
        }
    }
}
