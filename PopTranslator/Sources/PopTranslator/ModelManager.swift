import Foundation

struct OllamaModel: Identifiable, Hashable {
    let name: String
    let size: Int64
    var id: String { name }
    var sizeText: String { ByteCountFormatter.string(fromByteCount: size, countStyle: .file) }
}

/// Models worth offering for translation, with a one-line note.
struct RecommendedModel: Identifiable {
    let name: String
    let note: String
    var id: String { name }

    static let all = [
        RecommendedModel(name: "gemma4:e2b", note: "기본 엔진 · 자연스럽고 빠름"),
        RecommendedModel(name: "gemma4:e4b", note: "Gemma 4 큰 버전 · 더 무거움"),
        RecommendedModel(name: "translategemma:4b", note: "번역 전용 · 가벼움"),
        RecommendedModel(name: "translategemma:12b", note: "번역 전용 큰 버전 · 메모리를 많이 씀"),
    ]
}

struct PullProgress {
    var status = "준비 중"
    var completed: Int64 = 0
    var total: Int64 = 0

    var fraction: Double? { total > 0 ? Double(completed) / Double(total) : nil }
    var text: String {
        guard total > 0 else { return status }
        let done = ByteCountFormatter.string(fromByteCount: completed, countStyle: .file)
        let all = ByteCountFormatter.string(fromByteCount: total, countStyle: .file)
        return "\(status) \(done) / \(all)"
    }
}

// MARK: - Ollama model API

extension OllamaEngine {
    static func installedModelDetails() async throws -> [OllamaModel] {
        var request = URLRequest(url: baseURL.appendingPathComponent("api/tags"))
        request.timeoutInterval = 3
        let (data, _) = try await URLSession.shared.data(for: request)
        let obj = try JSONSerialization.jsonObject(with: data) as? [String: Any]
        return (obj?["models"] as? [[String: Any]] ?? [])
            .compactMap { m -> OllamaModel? in
                guard let name = m["name"] as? String, !name.localizedCaseInsensitiveContains("embed") else { return nil }
                return OllamaModel(name: name, size: (m["size"] as? NSNumber)?.int64Value ?? 0)
            }
            .sorted { $0.name < $1.name }
    }

    /// Downloads a model, streaming progress. Cancelling the consuming task stops the download
    /// (Ollama keeps the partial files and resumes next time).
    static func pull(_ name: String) -> AsyncThrowingStream<PullProgress, Error> {
        AsyncThrowingStream { continuation in
            let task = Task {
                do {
                    var request = URLRequest(url: baseURL.appendingPathComponent("api/pull"))
                    request.httpMethod = "POST"
                    request.setValue("application/json", forHTTPHeaderField: "Content-Type")
                    request.timeoutInterval = 600  // max silence between bytes, not total time
                    request.httpBody = try JSONSerialization.data(withJSONObject: ["model": name, "stream": true])

                    let (bytes, _) = try await URLSession.shared.bytes(for: request)
                    var layers: [String: (completed: Int64, total: Int64)] = [:]
                    var progress = PullProgress()
                    for try await line in bytes.lines {
                        guard let data = line.data(using: .utf8),
                              let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { continue }
                        if let error = obj["error"] as? String { throw EngineError(error) }
                        let status = obj["status"] as? String ?? ""
                        progress.status = statusText(status)
                        if let digest = obj["digest"] as? String, let total = (obj["total"] as? NSNumber)?.int64Value {
                            layers[digest] = ((obj["completed"] as? NSNumber)?.int64Value ?? 0, total)
                            progress.completed = layers.values.reduce(0) { $0 + $1.completed }
                            progress.total = layers.values.reduce(0) { $0 + $1.total }
                        }
                        continuation.yield(progress)
                        if status == "success" { break }
                    }
                    if progress.status != statusText("success") {
                        throw EngineError("받기가 끝나지 않았어요 (모델 이름을 확인하세요)")
                    }
                    continuation.finish()
                } catch {
                    continuation.finish(throwing: error)
                }
            }
            continuation.onTermination = { _ in task.cancel() }
        }
    }

    static func delete(_ name: String) async throws {
        var request = URLRequest(url: baseURL.appendingPathComponent("api/delete"))
        request.httpMethod = "DELETE"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.httpBody = try JSONSerialization.data(withJSONObject: ["model": name])
        let (data, response) = try await URLSession.shared.data(for: request)
        let status = (response as? HTTPURLResponse)?.statusCode ?? 0
        guard status == 200 else {
            let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any]
            throw EngineError(obj?["error"] as? String ?? "응답 오류 \(status)")
        }
    }

    private static func statusText(_ status: String) -> String {
        if status.hasPrefix("pulling manifest") { return "목록 확인 중" }
        if status.hasPrefix("pulling") || status.hasPrefix("downloading") { return "내려받는 중" }
        if status.hasPrefix("verifying") { return "확인 중" }
        if status.hasPrefix("writing") || status.hasPrefix("removing") { return "마무리 중" }
        if status == "success" { return "완료" }
        return status
    }
}

// MARK: - State for the model manager window

@MainActor
final class ModelManager: ObservableObject {
    @Published private(set) var installed: [OllamaModel] = []
    @Published private(set) var reachable = true
    @Published private(set) var pulls: [String: PullProgress] = [:]
    @Published private(set) var message: String?

    /// Called after a model is added or removed, so the translator can update its engine list.
    var onModelsChanged: (() -> Void)?
    private var pullTasks: [String: Task<Void, Never>] = [:]

    func refresh() async {
        do {
            installed = try await OllamaEngine.installedModelDetails()
            reachable = true
        } catch {
            reachable = false
        }
    }

    func isInstalled(_ name: String) -> Bool {
        installed.contains { $0.name == name || $0.name == name + ":latest" }
    }

    func pull(_ rawName: String) {
        let name = rawName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty, pulls[name] == nil else { return }
        pulls[name] = PullProgress()
        message = nil
        pullTasks[name] = Task {
            do {
                for try await progress in OllamaEngine.pull(name) {
                    pulls[name] = progress
                }
                message = "\(name) 받기 완료"
            } catch {
                let cancelled = Task.isCancelled || (error as? URLError)?.code == .cancelled
                message = cancelled ? "\(name) 받기를 취소했어요" : "\(name) 받기 실패: \(error.localizedDescription)"
            }
            pulls[name] = nil
            pullTasks[name] = nil
            await refresh()
            onModelsChanged?()
        }
    }

    func cancelPull(_ name: String) {
        pullTasks[name]?.cancel()
    }

    func delete(_ name: String) async {
        do {
            try await OllamaEngine.delete(name)
            message = "\(name)을(를) 삭제했어요"
        } catch {
            message = "\(name) 삭제 실패: \(error.localizedDescription)"
        }
        await refresh()
        onModelsChanged?()
    }
}
