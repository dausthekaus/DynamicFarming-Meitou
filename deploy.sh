#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/artifacts"
name=DynamicFarming-Meitou
mods="${1:-$HOME/.local/share/Steam/steamapps/common/Kenshi/mods}"
test -d "$mods"
sha256sum --check checksums
mkdir -p "$mods/$name"
for file in "$name.dll" "$name.mod" meitou.json; do
    install -m 644 "$name/$file" "$mods/$name/$file"
    cmp "$name/$file" "$mods/$name/$file"
done
