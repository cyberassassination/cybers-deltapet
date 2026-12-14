#!/bin/zsh
set -euo pipefail
cd "${0:A:h:h}"
./build.sh
tmp=$(mktemp -d "$PWD/build/disk.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
ditto "build/DeltaPet.app" "$tmp/DeltaPet.app"
ln -s /Applications "$tmp/Applications"
hdiutil create -ov -volname "DeltaPet" -srcfolder "$tmp" -format UDZO build/DeltaPet-Mac.dmg
hdiutil verify build/DeltaPet-Mac.dmg
