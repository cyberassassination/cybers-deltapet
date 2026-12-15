#!/bin/zsh
set -euo pipefail
cd "${0:A:h}"
case "${1:-}" in
    "") output=build ;;
    --intel) output=build/intel ;;
    *) echo "Usage: ./build.sh [--intel]" >&2; exit 2 ;;
esac
mkdir -p "$output"
tmp=$(mktemp -d "$PWD/build/pack.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
app="$tmp/DeltaPet.app"
mkdir -p "$tmp/Party.iconset" "$app/Contents/MacOS"
cp Info.plist "$app/Contents/"
python3 packaging/resources.py "$app/Contents/Resources"
cp packaging/Tray.png "$app/Contents/Resources/"
swift Icon.swift "$tmp/Party.iconset"
iconutil -c icns "$tmp/Party.iconset" -o "$app/Contents/Resources/Party.icns"
exe="$app/Contents/MacOS/DeltaPet"
if [[ "${1:-}" == --intel ]]; then
    minimum=10.15
    plutil -replace LSMinimumSystemVersion -string "$minimum" "$app/Contents/Info.plist"
    swiftc -O -target "x86_64-apple-macosx$minimum" Sources/*.swift -o "$exe"
    [[ "$(lipo -archs "$exe")" == x86_64 ]]
    [[ "$(xcrun vtool -show-build "$exe" | awk '/minos/ {print $2}')" == "$minimum" ]]
else
    for arch in arm64 x86_64; do
        swiftc -O -target "$arch-apple-macosx13.0" Sources/*.swift -o "$tmp/$arch"
    done
    lipo -create "$tmp/arm64" "$tmp/x86_64" -output "$exe"
fi
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
if [[ -d "$output/DeltaPet.app" ]]; then
    mv "$output/DeltaPet.app" "$tmp/previous.app"
fi
mv "$app" "$output/"
codesign --verify --deep --strict "$output/DeltaPet.app"
