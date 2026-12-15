#!/bin/zsh
set -euo pipefail
cd "${0:A:h:h}"
./build.sh "$@"
if [[ "${1:-}" == --intel ]]; then
    disk_options=(-fs HFS+)
    app=build/intel/DeltaPet.app
    image=build/DeltaPet-Intel-Mac.dmg
else
    disk_options=()
    app=build/DeltaPet.app
    image=build/DeltaPet-Mac.dmg
fi
tmp=$(mktemp -d "$PWD/build/disk.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
ditto "$app" "$tmp/DeltaPet.app"
ln -s /Applications "$tmp/Applications"
hdiutil create -ov -volname "DeltaPet" -srcfolder "$tmp" "${disk_options[@]}" -format UDZO "$image"
hdiutil verify "$image"
