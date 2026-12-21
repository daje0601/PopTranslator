import SwiftUI

struct TranslatorView: View {
    @ObservedObject var model: TranslatorModel
    let onClose: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            header
            sourceEditor
            result
            if let note = model.note {
                Text(note)
                    .font(.caption)
                    .foregroundStyle(.orange)
                    .fixedSize(horizontal: false, vertical: true)
            }
            footer
        }
        .padding(.horizontal, 14)
        .padding(.bottom, 12)
        .padding(.top, 10)
        .frame(minWidth: 480, maxWidth: .infinity, minHeight: 280, maxHeight: .infinity)
        .task { await model.refreshModels() }
    }

    private var header: some View {
        HStack(spacing: 6) {
            languagePicker(Binding(get: { model.source }, set: { model.source = $0; model.translate() }))
            Button(action: model.swapLanguages) {
                Image(systemName: "arrow.left.arrow.right")
            }
            .buttonStyle(.borderless)
            .help("언어 바꾸기")
            languagePicker(Binding(get: { model.target }, set: { model.target = $0; model.translate() }))

            Spacer(minLength: 8)

            // Fixed width: a long model name must not push the row wider than the window.
            Picker("", selection: Binding(get: { model.engine }, set: { model.setEngine($0, retranslate: true) })) {
                ForEach(model.engineChoices, id: \.self) { choice in
                    Text(choice.title).tag(choice)
                }
            }
            .labelsHidden()
            .frame(width: 172)
            .help("번역 엔진: \(model.engine.title)")

            Button { model.pinned.toggle() } label: {
                Image(systemName: model.pinned ? "pin.fill" : "pin")
            }
            .buttonStyle(.borderless)
            .help(model.pinned ? "고정 풀기" : "고정하면 다른 곳을 눌러도 창이 닫히지 않아요")

            Button(action: onClose) {
                Image(systemName: "xmark.circle.fill").foregroundStyle(.secondary)
            }
            .buttonStyle(.borderless)
            .help("닫기 (Esc)")
        }
    }

    private func languagePicker(_ selection: Binding<String>) -> some View {
        Picker("", selection: selection) {
            ForEach(model.languageChoices, id: \.self) { code in
                Text(Languages.koreanName(code)).tag(code)
            }
        }
        .labelsHidden()
        .frame(width: 96)
    }

    private var sourceEditor: some View {
        TextEditor(text: $model.sourceText)
            .font(.system(size: 13))
            .foregroundStyle(.secondary)
            .scrollContentBackground(.hidden)
            .padding(6)
            .background(RoundedRectangle(cornerRadius: 8).fill(Color.primary.opacity(0.05)))
            .frame(minHeight: 54, maxHeight: 110)
    }

    private var result: some View {
        ZStack(alignment: .topLeading) {
            ScrollView {
                Text(model.translation)
                    .font(.system(size: 15))
                    .lineSpacing(3)
                    .textSelection(.enabled)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.horizontal, 6)
            }
            if model.isWorking && model.translation.isEmpty {
                ProgressView().controlSize(.small).padding(6)
            }
        }
        .frame(minHeight: 70, maxHeight: .infinity)
    }

    private var footer: some View {
        HStack {
            Picker("말투", selection: Binding(get: { model.formality },
                                            set: { model.setFormality($0, retranslate: true) })) {
                ForEach(Formality.allCases) { Text($0.title).tag($0) }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .frame(width: 138)
            .disabled(!model.engine.supportsFormality)
            .help(model.engine.supportsFormality
                  ? "말투: 자동은 원문 말투를 따라가요"
                  : "Apple 내장 번역은 말투 선택을 지원하지 않아요")

            Text(model.status)
                .font(.caption)
                .foregroundStyle(.secondary)
                .lineLimit(1)
            Spacer()
            Button("다시 번역", action: model.translate)
                .keyboardShortcut(.return, modifiers: .command)
                .help("원문을 고친 뒤 ⌘↩")
            Button("번역문 복사", action: model.copyResult)
                .keyboardShortcut("c", modifiers: [.command, .shift])
                .disabled(model.translation.isEmpty)
                .help("⌘⇧C")
        }
        .controlSize(.small)
    }
}
