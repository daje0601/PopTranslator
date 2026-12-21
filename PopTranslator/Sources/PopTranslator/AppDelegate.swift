import AppKit
import ServiceManagement
import SwiftUI

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var statusItem: NSStatusItem!
    private let monitor = DoubleCopyMonitor()
    private let popup = PopupController()
    private let modelManager = ModelManager()
    private var modelWindow: NSWindow?
    private var trustTimer: Timer?

    func applicationDidFinishLaunching(_ notification: Notification) {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem.button?.image = NSImage(systemSymbolName: "translate", accessibilityDescription: "PopTranslator")
        let menu = NSMenu()
        menu.delegate = self
        statusItem.menu = menu

        monitor.onDoubleCopy = { [weak self] in self?.handleDoubleCopy() }
        monitor.onEscape = { [weak self] in self?.popup.handleGlobalEscape() }
        modelManager.onModelsChanged = { [weak self] in self?.popup.model.modelsDidChange() }
        let args = CommandLine.arguments
        let isDebugRun = args.contains("--show") || args.contains("--snapshot") || args.contains("--models")
        if monitor.isTrusted {
            monitor.start()
        } else {
            // Ask with the system dialog only on the very first launch. Every later launch just
            // waits; the menu has an item that opens System Settings.
            let promptedKey = "didAutoPromptAccessibility"
            if !isDebugRun && !UserDefaults.standard.bool(forKey: promptedKey) {
                UserDefaults.standard.set(true, forKey: promptedKey)
                monitor.requestPermission()
            }
            waitForPermission()
        }

        // Load the chosen Ollama model into memory now, so the first popup is fast.
        if case .ollama(let model) = EngineChoice.saved { OllamaEngine.warmUp(model) }
        Task { await popup.model.refreshModels() }

        // Debug: `--print-menu` prints the menu bar menu's items, then quits.
        if args.contains("--print-menu") {
            let menu = NSMenu()
            menuNeedsUpdate(menu)
            for item in menu.items {
                print(item.isSeparatorItem ? "────" : "\(item.state == .on ? "✓" : " ") \(String(repeating: "  ", count: item.indentationLevel))\(item.title)")
            }
            exit(0)
        }

        // Debug: `PopTranslator --show "text"` opens the popup right away.
        if let i = args.firstIndex(of: "--show") {
            popup.show(text: i + 1 < args.count ? args[i + 1] : "")
        }
        // Debug: `--models` opens the model manager window.
        if args.contains("--models") { showModelManager(bringToFront: false) }
        // Debug: `--snapshot path.png` saves the model manager (if open) or the popup as an image
        // after 5 seconds, then quits.
        if let i = args.firstIndex(of: "--snapshot"), i + 1 < args.count {
            let path = args[i + 1]
            DispatchQueue.main.asyncAfter(deadline: .now() + 5) { [weak self] in
                guard let self else { return }
                if let view = self.modelWindow?.contentView, self.modelWindow?.isVisible == true {
                    Self.savePNG(of: view, to: path)
                } else {
                    self.popup.snapshot(to: path)
                }
                NSApp.terminate(nil)
            }
        }
    }

    private static func savePNG(of view: NSView, to path: String) {
        guard let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return }
        view.cacheDisplay(in: view.bounds, to: rep)
        try? rep.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path))
    }

    private func showModelManager(bringToFront: Bool = true) {
        if modelWindow == nil {
            let window = NSWindow(
                contentRect: NSRect(x: 0, y: 0, width: 560, height: 640),
                styleMask: [.titled, .closable, .miniaturizable, .resizable],
                backing: .buffered,
                defer: false
            )
            window.title = "PopTranslator · 모델 관리"
            window.isReleasedWhenClosed = false
            window.contentView = NSHostingView(rootView: ModelManagerView(manager: modelManager, translator: popup.model))
            window.center()
            modelWindow = window
        }
        Task { await modelManager.refresh() }
        if bringToFront {
            NSApp.activate(ignoringOtherApps: true)
            modelWindow?.makeKeyAndOrderFront(nil)
        } else {
            modelWindow?.orderBack(nil)  // debug snapshots: don't cover what the user is doing
        }
    }

    private func handleDoubleCopy() {
        let text = NSPasteboard.general.string(forType: .string)?
            .trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        guard !text.isEmpty else { return }
        popup.show(text: text)
    }

    /// The permission can be granted while the app runs; start listening as soon as it is.
    private func waitForPermission() {
        trustTimer?.invalidate()
        trustTimer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] timer in
            MainActor.assumeIsolated {
                guard let self, self.monitor.isTrusted else { return }
                timer.invalidate()
                self.monitor.start()
            }
        }
    }

    // MARK: - Menu

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()

        let hint = NSMenuItem(title: "글자 선택 후 ⌘C 두 번 → 번역", action: nil, keyEquivalent: "")
        hint.isEnabled = false
        menu.addItem(hint)

        if !monitor.isTrusted {
            menu.addItem(ActionItem("⚠️ 손쉬운 사용 권한 허용하기…") { [weak self] in
                NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!)
                self?.waitForPermission()
            })
        }
        menu.addItem(ActionItem("번역 창 열기") { [weak self] in self?.popup.show(text: nil) })

        menu.addItem(.separator())
        let engineHeader = NSMenuItem(title: "번역 엔진", action: nil, keyEquivalent: "")
        engineHeader.isEnabled = false
        menu.addItem(engineHeader)

        let model = popup.model
        model.refreshModelsNow()  // so a model pulled a moment ago shows up right away
        for choice in model.engineChoices {
            let item = ActionItem(choice.title) { model.setEngine(choice, retranslate: false) }
            item.state = (choice == model.engine) ? .on : .off
            item.indentationLevel = 1
            menu.addItem(item)
        }
        if !model.ollamaReachable {
            let warn = NSMenuItem(title: "Ollama가 꺼져 있어요 (Apple 번역으로 대체)", action: nil, keyEquivalent: "")
            warn.isEnabled = false
            warn.indentationLevel = 1
            menu.addItem(warn)
        }
        let manage = ActionItem("모델 관리…") { [weak self] in self?.showModelManager() }
        manage.indentationLevel = 1
        menu.addItem(manage)
        menu.addItem(.separator())
        let toneHeader = NSMenuItem(title: model.engine.supportsFormality ? "말투" : "말투 (Apple 번역은 지원 안 함)",
                                    action: nil, keyEquivalent: "")
        toneHeader.isEnabled = false
        menu.addItem(toneHeader)
        let toneHelp: [Formality: String] = [.auto: "자동 (원문 말투 유지)", .formal: "격식 (존댓말)", .informal: "반말"]
        for tone in Formality.allCases {
            let item = ActionItem(toneHelp[tone] ?? tone.title) { model.setFormality(tone, retranslate: false) }
            item.state = (tone == model.formality) ? .on : .off
            item.indentationLevel = 1
            menu.addItem(item)
        }

        menu.addItem(.separator())
        let login = ActionItem("로그인 시 자동 실행") { Self.toggleLaunchAtLogin() }
        login.state = SMAppService.mainApp.status == .enabled ? .on : .off
        menu.addItem(login)
        menu.addItem(ActionItem("종료", key: "q") { NSApp.terminate(nil) })
    }

    private static func toggleLaunchAtLogin() {
        do {
            if SMAppService.mainApp.status == .enabled {
                try SMAppService.mainApp.unregister()
            } else {
                try SMAppService.mainApp.register()
            }
        } catch {
            let alert = NSAlert()
            alert.messageText = "로그인 시 자동 실행을 바꾸지 못했어요"
            alert.informativeText = error.localizedDescription
            alert.runModal()
        }
    }
}

/// NSMenuItem that runs a closure.
final class ActionItem: NSMenuItem {
    private let handler: () -> Void

    init(_ title: String, key: String = "", handler: @escaping () -> Void) {
        self.handler = handler
        super.init(title: title, action: #selector(run), keyEquivalent: key)
        target = self
    }

    required init(coder: NSCoder) { fatalError("init(coder:) is not supported") }

    @objc private func run() { handler() }
}
