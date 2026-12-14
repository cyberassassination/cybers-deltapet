#!/bin/zsh
set -euo pipefail
cd "${0:A:h}"
mkdir -p build
tmp=$(mktemp -d "$PWD/build/pack.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
app="$tmp/Desktop Party.app"
mkdir -p "$tmp/Party.iconset" "$app/Contents/MacOS"
cp Info.plist "$app/Contents/"
python3 packaging/resources.py "$app/Contents/Resources"
cp packaging/Tray.png "$app/Contents/Resources/"
swift Icon.swift "$tmp/Party.iconset"
iconutil -c icns "$tmp/Party.iconset" -o "$app/Contents/Resources/Party.icns"
for arch in arm64 x86_64; do
    swiftc -O -target "$arch-apple-macosx13.0" Sources/*.swift -o "$tmp/$arch"
done
lipo -create "$tmp/arm64" "$tmp/x86_64" -output "$app/Contents/MacOS/DesktopParty"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
if [[ -d "build/Desktop Party.app" ]]; then
    mv "build/Desktop Party.app" "$tmp/previous.app"
fi
mv "$app" build/
codesign --verify --deep --strict "build/Desktop Party.app"
