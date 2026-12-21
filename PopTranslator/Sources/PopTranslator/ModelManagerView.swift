import SwiftUI

struct ModelManagerView: View {
    @ObservedObject var manager: ModelManager
    @ObservedObject var translator: TranslatorModel
    @State private var customName = ""
    @State private var pendingDelete: OllamaModel?

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            if !manager.reachable {
                Label("Ollama에 연결할 수 없어요. Ollama 앱이 켜져 있는지 확인하세요.", systemImage: "exclamationmark.triangle")
                    .foregroundStyle(.orange)
            }

            Text("설치된 모델").font(.headline)
            Text("체크를 끄면 번역 엔진 목록에서만 숨겨요. 🗑는 Ollama에서 모델을 완전히 지워요.")
                .font(.caption)
                .foregroundStyle(.secondary)
            List(manager.installed) { installedRow($0) }
                .listStyle(.bordered(alternatesRowBackgrounds: true))
                .frame(minHeight: 170)

            Divider().padding(.vertical, 4)

            Text("모델 받기").font(.headline)
            ForEach(RecommendedModel.all) { recommendedRow($0) }
            ForEach(otherPulls, id: \.self) { name in
                HStack {
                    Text(name)
                    Spacer()
                    pullStatus(name)
                }
            }
            HStack {
                TextField("모델 이름 직접 입력 (예: qwen3:8b)", text: $customName)
                    .textFieldStyle(.roundedBorder)
                    .onSubmit(pullCustom)
                Button("받기", action: pullCustom)
                    .disabled(customName.trimmingCharacters(in: .whitespaces).isEmpty || !manager.reachable)
            }
            HStack {
                Link("Ollama에서 모델 찾아보기 ↗", destination: URL(string: "https://ollama.com/search")!)
                Spacer()
                if let message = manager.message {
                    Text(message).foregroundStyle(.secondary).lineLimit(1)
                }
            }
            .font(.caption)
        }
        .padding(16)
        .frame(minWidth: 520, minHeight: 600)
        .background(Color(nsColor: .windowBackgroundColor))
        .task { await manager.refresh() }
        .alert("모델을 삭제할까요?",
               isPresented: Binding(get: { pendingDelete != nil }, set: { if !$0 { pendingDelete = nil } }),
               presenting: pendingDelete) { model in
            Button("삭제", role: .destructive) { Task { await manager.delete(model.name) } }
            Button("취소", role: .cancel) {}
        } message: { model in
            Text("\(model.name) (\(model.sizeText))을(를) Ollama에서 지워요. Raycast처럼 이 모델을 쓰는 다른 앱에서도 사라지고, 다시 쓰려면 새로 받아야 해요.")
        }
    }

    private func installedRow(_ model: OllamaModel) -> some View {
        HStack(spacing: 8) {
            Toggle("", isOn: Binding(get: { !translator.hiddenModels.contains(model.name) },
                                     set: { translator.setModel(model.name, visible: $0) }))
                .labelsHidden()
                .toggleStyle(.checkbox)
                .help("번역 엔진 목록에 표시")
            Text(EngineChoice.ollama(model.name).title)
                .help(model.name)
            if translator.engine == .ollama(model.name) {
                Text("사용 중")
                    .font(.caption2)
                    .padding(.horizontal, 6)
                    .padding(.vertical, 1)
                    .background(Capsule().fill(Color.accentColor.opacity(0.25)))
            }
            Spacer()
            Text(model.sizeText)
                .foregroundStyle(.secondary)
                .monospacedDigit()
            Button { pendingDelete = model } label: { Image(systemName: "trash") }
                .buttonStyle(.borderless)
                .help("Ollama에서 삭제")
        }
    }

    private func recommendedRow(_ item: RecommendedModel) -> some View {
        HStack {
            VStack(alignment: .leading, spacing: 1) {
                Text(item.name)
                Text(item.note).font(.caption).foregroundStyle(.secondary)
            }
            Spacer()
            if manager.isInstalled(item.name) {
                Label("설치됨", systemImage: "checkmark.circle.fill")
                    .labelStyle(.titleAndIcon)
                    .foregroundStyle(.secondary)
            } else if manager.pulls[item.name] != nil {
                pullStatus(item.name)
            } else {
                Button("받기") { manager.pull(item.name) }
                    .disabled(!manager.reachable)
            }
        }
    }

    @ViewBuilder
    private func pullStatus(_ name: String) -> some View {
        if let progress = manager.pulls[name] {
            VStack(alignment: .trailing, spacing: 2) {
                if let fraction = progress.fraction {
                    ProgressView(value: fraction).frame(width: 170)
                } else {
                    ProgressView().controlSize(.small)
                }
                Text(progress.text).font(.caption2).foregroundStyle(.secondary).monospacedDigit()
            }
            Button("취소") { manager.cancelPull(name) }
                .controlSize(.small)
        }
    }

    /// Downloads in progress that aren't in the recommended list (typed by hand).
    private var otherPulls: [String] {
        manager.pulls.keys.filter { name in !RecommendedModel.all.contains { $0.name == name } }.sorted()
    }

    private func pullCustom() {
        let name = customName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty else { return }
        manager.pull(name)
        customName = ""
    }
}
