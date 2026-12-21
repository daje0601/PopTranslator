// Headless test of Apple's on-device Translation framework (macOS 26+).
// Build: swiftc -O apple_translate.swift -o apple_translate
// Usage: ./apple_translate <src> <tgt> "text"   e.g. ./apple_translate en ko "Hello"
import Foundation
import Translation

let args = CommandLine.arguments
let src = Locale.Language(identifier: args.count > 1 ? args[1] : "en")
let tgt = Locale.Language(identifier: args.count > 2 ? args[2] : "ko")
let text = args.count > 3 ? args[3] : "Hello, world."

let availability = LanguageAvailability()
let status = await availability.status(from: src, to: tgt)
print("status(\(src.minimalIdentifier)→\(tgt.minimalIdentifier)):", status)

guard status == .installed else {
    print("Language pack not installed. System Settings → General → Language & Region → Translation Languages")
    exit(1)
}

let session = TranslationSession(installedSource: src, target: tgt)
let t0 = Date()
do {
    let r = try await session.translate(text)
    print(String(format: "[%.2fs] %@", Date().timeIntervalSince(t0), r.targetText))
} catch {
    print("error:", error)
    exit(2)
}
