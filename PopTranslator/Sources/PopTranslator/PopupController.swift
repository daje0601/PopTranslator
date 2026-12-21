import AppKit
import SwiftUI

/// A floating panel that can take keyboard focus without activating the app,
/// so the app you copied from stays frontmost and gets focus back when the panel closes.
final class TranslatorPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

@MainActor
final class PopupController: NSObject, NSWindowDelegate {
    let model = TranslatorModel()
    private var panel: TranslatorPanel?
    private var keyMonitor: Any?
    private var outsideClickMonitor: Any?

    var isVisible: Bool { panel?.isVisible ?? false }

    /// Shows the popup near the mouse. With `text`, translates it; without, keeps what was there.
    func show(text: String?) {
        let panel = self.panel ?? makePanel()
        self.panel = panel
        if !(panel.isVisible && model.pinned) { position(panel) }
        if let text { model.start(with: text) }
        panel.makeKeyAndOrderFront(nil)

        // A click in any other app closes the popup (unless pinned), even if the panel never became key.
        if outsideClickMonitor == nil {
            outsideClickMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] _ in
                MainActor.assumeIsolated {
                    guard let self, !self.model.pinned else { return }
                    self.hide()
                }
            }
        }
    }

    func hide() {
        model.cancel()
        panel?.orderOut(nil)
        if let outsideClickMonitor { NSEvent.removeMonitor(outsideClickMonitor) }
        outsideClickMonitor = nil
    }

    /// Esc pressed in another app while the popup is showing (the panel may not have keyboard focus).
    func handleGlobalEscape() {
        if isVisible && !model.pinned { hide() }
    }

    /// Debug: saves the popup's current contents as a PNG (no screen-recording permission needed).
    func snapshot(to path: String) {
        guard let view = panel?.contentView,
              let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return }
        view.cacheDisplay(in: view.bounds, to: rep)
        try? rep.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path))
    }

    func windowDidResignKey(_ notification: Notification) {
        if !model.pinned { hide() }
    }

    private func makePanel() -> TranslatorPanel {
        let panel = TranslatorPanel(
            contentRect: NSRect(x: 0, y: 0, width: 500, height: 340),
            styleMask: [.titled, .closable, .resizable, .fullSizeContentView, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        panel.titleVisibility = .hidden
        panel.titlebarAppearsTransparent = true
        for button in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton] {
            panel.standardWindowButton(button)?.isHidden = true
        }
        panel.isMovableByWindowBackground = true
        panel.level = .floating
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.delegate = self

        // The header row sits where the (hidden) title bar would be.
        let root = TranslatorView(model: model) { [weak self] in self?.hide() }
            .padding(.top, 2)
            .background(.regularMaterial)
            .ignoresSafeArea()
        panel.contentView = NSHostingView(rootView: root)
        panel.setContentSize(NSSize(width: 500, height: 340))
        panel.contentMinSize = NSSize(width: 480, height: 280)

        // Esc closes the popup.
        keyMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self, event.keyCode == 53, self.panel?.isKeyWindow == true else { return event }
            self.hide()
            return nil
        }
        return panel
    }

    /// Places the panel just below-right of the mouse, kept inside the visible screen area.
    private func position(_ panel: NSPanel) {
        let mouse = NSEvent.mouseLocation
        let screen = NSScreen.screens.first { NSMouseInRect(mouse, $0.frame, false) } ?? NSScreen.main
        guard let visible = screen?.visibleFrame else { return }
        let size = panel.frame.size
        var origin = NSPoint(x: mouse.x + 12, y: mouse.y - size.height - 12)
        origin.x = min(max(origin.x, visible.minX + 8), visible.maxX - size.width - 8)
        origin.y = min(max(origin.y, visible.minY + 8), visible.maxY - size.height - 8)
        panel.setFrameOrigin(origin)
    }
}
