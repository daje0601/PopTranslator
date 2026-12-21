#!/bin/bash
# Builds the Windows app (works on macOS, Linux or Windows with the .NET 10 SDK).
#   ./build.sh          → dist/win-x64/PopTranslator.exe and dist/win-arm64/PopTranslator.exe, plus a .zip of each
#   ./build.sh check    → also runs the Core checks against the local Ollama (CoreCheck)
#   ./build.sh tools    → also builds dist/tools/<rid>/CoreCheck.exe and copies vm-test.ps1, for testing on a Windows PC or VM
# Each exe is self-contained: one file, no .NET install needed on the Windows PC.
set -euo pipefail
cd "$(dirname "$0")"

DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

if [[ "${1:-}" == "check" ]]; then
    "$DOTNET" run --project CoreCheck
fi

for rid in win-x64 win-arm64; do
    # Not compressed on purpose: a compressed single file unpacks into private memory at startup
    # (measured on Windows 11 ARM: 111 MB vs 19 MB private, 242 MB vs 82 MB working set). Zip it to distribute.
    "$DOTNET" publish App/PopTranslator.csproj -c Release -r "$rid" --self-contained \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=false -p:DebugType=none \
        -o "dist/$rid" -v quiet -nologo
    echo "✅ dist/$rid/PopTranslator.exe ($(du -h "dist/$rid/PopTranslator.exe" | cut -f1))"
    if command -v zip >/dev/null; then
        rm -f "dist/PopTranslator-$rid.zip"
        (cd "dist/$rid" && zip -q -9 "../PopTranslator-$rid.zip" PopTranslator.exe)
        echo "   → dist/PopTranslator-$rid.zip ($(du -h "dist/PopTranslator-$rid.zip" | cut -f1), 배포용)"
    fi
done

if [[ "${1:-}" == "tools" ]]; then
    for rid in win-x64 win-arm64; do
        "$DOTNET" publish CoreCheck/CoreCheck.csproj -c Release -r "$rid" --self-contained \
            -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none \
            -o "dist/tools/$rid" -v quiet -nologo
        echo "✅ dist/tools/$rid/CoreCheck.exe ($(du -h "dist/tools/$rid/CoreCheck.exe" | cut -f1))"
    done
    cp vm-test.ps1 dist/
    echo "✅ dist/vm-test.ps1"
fi
