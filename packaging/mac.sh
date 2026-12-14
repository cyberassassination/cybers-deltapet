#!/bin/zsh
set -euo pipefail
cd "${0:A:h:h}"
./build.sh
tmp=$(mktemp -d "$PWD/build/disk.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
ditto "build/Desktop Party.app" "$tmp/Desktop Party.app"
ln -s /Applications "$tmp/Applications"
hdiutil create -ov -volname "Desktop Party" -srcfolder "$tmp" -format UDZO build/Desktop-Party-Mac.dmg
hdiutil verify build/Desktop-Party-Mac.dmg
