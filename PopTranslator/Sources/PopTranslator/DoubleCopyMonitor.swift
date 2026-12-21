import AppKit
import ApplicationServices

/// Detects ⌘C pressed twice in quick succession in any app (holding ⌘ and tapping C twice works too).
/// Watching other apps' key presses needs the Accessibility permission.
@MainActor
final class DoubleCopyMonitor {
    var onDoubleCopy: (() -> Void)?
    /// Esc pressed in another app (used to close the popup when it doesn't have keyboard focus).
    var onEscape: (() -> Void)?
    /// Maximum gap between the two ⌘C presses.
    var interval: TimeInterval = 0.5

    private var monitor: Any?
    private var lastCopy = Date.distantPast

    var isTrusted: Bool { AXIsProcessTrusted() }

    /// Shows the system prompt that leads to System Settings › Privacy & Security › Accessibility.
    func requestPermission() {
        _ = AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
    }

    func start() {
        stop()
        monitor = NSEvent.addGlobalMonitorForEvents(matching: .keyDown) { [weak self] event in
            MainActor.assumeIsolated { self?.handle(event) }
        }
    }

    func stop() {
        if let monitor { NSEvent.removeMonitor(monitor) }
        monitor = nil
    }

    private func handle(_ event: NSEvent) {
        let modifiers = event.modifierFlags.intersection([.command, .shift, .option, .control])
        if event.keyCode == 53, modifiers.isEmpty {
            onEscape?()
            return
        }
        // keyCode 8 is the physical C key, so this also works while typing in Korean.
        let isC = event.keyCode == 8 || event.charactersIgnoringModifiers?.lowercased() == "c"
        guard modifiers == .command, isC, !event.isARepeat else { return }

        let now = Date()
        if now.timeIntervalSince(lastCopy) <= interval {
            lastCopy = .distantPast
            // Give the frontmost app a moment to finish writing to the clipboard.
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) { [weak self] in
                self?.onDoubleCopy?()
            }
        } else {
            lastCopy = now
        }
    }
}
