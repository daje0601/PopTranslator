// swift-tools-version: 6.0
// For editor support only. Build the app with ./build.sh (see the note there about `swift build`).
import PackageDescription

let package = Package(
    name: "PopTranslator",
    platforms: [.macOS("26.0")],
    targets: [
        .executableTarget(
            name: "PopTranslator",
            path: "Sources/PopTranslator",
            swiftSettings: [.swiftLanguageMode(.v5)]
        )
    ]
)
