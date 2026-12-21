#!/bin/bash
# Builds PopTranslator.app.
#   ./build.sh            → build/PopTranslator.app
#   ./build.sh --install  → also copies it to ~/Applications and launches it
#   ./build.sh --release  → signs ad-hoc even when a personal certificate exists (for public downloads; see ../release.sh)
set -euo pipefail
cd "$(dirname "$0")"

APP_NAME=PopTranslator
APP="build/$APP_NAME.app"

# Compile with swiftc rather than `swift build`: SwiftPM stamps the binary with SDK version 26.0,
# and for such binaries Apple's Translation framework reports installed language packs as missing.
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
xcrun swiftc -O -swift-version 5 -target arm64-apple-macos26.0 \
    Sources/$APP_NAME/*.swift -o "$APP/Contents/MacOS/$APP_NAME"
cp Resources/Info.plist "$APP/Contents/Info.plist"

# Sign with an Apple Development certificate when there is one: macOS then keeps the
# Accessibility permission across rebuilds. Ad-hoc signing works but needs re-granting after each build.
# A release is always ad-hoc: a development certificate embeds its owner's name in the app and
# does not get past Gatekeeper on other Macs anyway (only Developer ID + notarization does).
IDENTITY=""
if [[ "${1:-}" != "--release" ]]; then
    IDENTITY=$(security find-identity -v -p codesigning | awk '/Apple Development/ {print $2; exit}')
fi
# --options runtime (hardened runtime): macOS refuses injected code such as DYLD_INSERT_LIBRARIES, so other
# software cannot run inside this app and borrow its Accessibility permission to watch the keyboard.
codesign --force --options runtime --sign "${IDENTITY:--}" "$APP"
echo "✅ $APP (서명: $([ -n "$IDENTITY" ] && echo 'Apple Development 인증서' || echo 'ad-hoc'))"

if [[ "${1:-}" == "--install" ]]; then
    pkill -x "$APP_NAME" 2>/dev/null || true
    # Wait for the old instance to exit, or `open` can fail with LaunchServices error -600.
    for _ in $(seq 50); do pgrep -x "$APP_NAME" >/dev/null || break; sleep 0.1; done
    mkdir -p "$HOME/Applications"
    rm -rf "$HOME/Applications/$APP_NAME.app"
    cp -R "$APP" "$HOME/Applications/"
    open "$HOME/Applications/$APP_NAME.app"
    echo "✅ ~/Applications/$APP_NAME.app 설치 후 실행"
fi
