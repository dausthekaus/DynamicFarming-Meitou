#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/artifacts"
name=DynamicTasks-Meitou
mods="${1:-$HOME/.local/share/Steam/steamapps/common/Kenshi/mods}"
test -d "$mods"
sha256sum --check checksums
mkdir -p "$mods/$name"
for file in "$name.dll" "$name.mod" meitou.json; do
    install -m 644 "$name/$file" "$mods/$name/$file"
    cmp "$name/$file" "$mods/$name/$file"
done
# Preserve the existing enabled/disabled state and load order during the rename.
python3 - "$mods" <<'PY'
from datetime import datetime
from pathlib import Path
import json, shutil, sys
mods = Path(sys.argv[1]).resolve()
old = mods / "DynamicFarming-Meitou"
cfg = mods.parent / "data/mods.cfg"
if old.is_dir() and cfg.is_file():
    if json.loads((old / "meitou.json").read_text())["id"] != "dynamic-farming-meitou":
        raise SystemExit("Unexpected legacy mod ID. Check the old folder.")
    original = cfg.read_bytes()
    lines = original.splitlines(keepends=True)
    legacy, current = b"DynamicFarming-Meitou.mod", b"DynamicTasks-Meitou.mod"
    enabled = any(line.strip() == current for line in lines)
    updated = []
    for line in lines:
        if line.strip() != legacy:
            updated.append(line)
        elif not enabled:
            updated.append(line.replace(legacy, current))
            enabled = True
    backup = mods.parent / "mod-backups" / datetime.now().strftime("DynamicTasks-%Y%m%d-%H%M%S-%f")
    backup.mkdir(parents=True)
    shutil.copy2(cfg, backup / cfg.name)
    old.rename(backup / old.name)
    try:
        if original != b"".join(updated):
            cfg.write_bytes(b"".join(updated))
        assert cfg.read_bytes() == b"".join(updated)
    except BaseException:
        (backup / old.name).rename(old)
        shutil.copy2(backup / cfg.name, cfg)
        raise
    print("Legacy backup", backup)
PY
