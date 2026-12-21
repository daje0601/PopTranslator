#!/bin/bash
# Builds every download of a GitHub release into release/ (run on a Mac with Xcode and the .NET 10 SDK):
#   PopTranslator-mac-arm64.zip   Mac app, ad-hoc signed (no personal certificate inside)
#   PopTranslator-win-x64.zip     Windows exe for Intel / AMD PCs
#   PopTranslator-win-arm64.zip   Windows exe for ARM PCs and Windows VMs on Apple Silicon
#   SHA256SUMS.txt
# Then publish with: gh release create v<version> release/* --title v<version> --notes-file <notes>
set -euo pipefail
cd "$(dirname "$0")"

rm -rf release
mkdir release

PopTranslator/build.sh --release
# ditto keeps the code signature and permissions intact; plain zip can break the signature.
# --norsrc --noextattr --noacl: no ._ files in the zip. Other unzip tools would put them inside the app
# as real files, which breaks its signature ("damaged"). The app needs no extended attributes.
ditto -c -k --norsrc --noextattr --noacl --keepParent PopTranslator/build/PopTranslator.app release/PopTranslator-mac-arm64.zip

PopTranslator.Windows/build.sh
cp PopTranslator.Windows/dist/PopTranslator-win-x64.zip PopTranslator.Windows/dist/PopTranslator-win-arm64.zip release/

(cd release && shasum -a 256 *.zip > SHA256SUMS.txt)
echo
ls -lh release
echo "Mac 앱 버전: $(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' PopTranslator/Resources/Info.plist)," \
     "Windows 앱 버전: $(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' PopTranslator.Windows/App/PopTranslator.csproj)"
