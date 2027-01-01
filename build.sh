#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
name=DynamicTasks-Meitou
dotnet build checks/Checks.csproj -c Release --no-incremental
checks=checks/bin/Release/net11.0
dotnet "$checks/Checks.dll"

# Run the same compiled mod and simulations against any extra client directories.
for client in "$@"; do
    echo "Checking compatibility with $client"
    python3 - "$checks" "$client" "$name" <<'PYTEST'
from pathlib import Path
from tempfile import TemporaryDirectory
import shutil, subprocess, sys

checks, client, name = sys.argv[1:]
with TemporaryDirectory() as folder:
    for file in ("Checks.dll", "Checks.deps.json", "Checks.runtimeconfig.json", name + ".dll"):
        shutil.copyfile(Path(checks) / file, Path(folder) / file)
    for dll in Path(client).resolve(strict=True).glob("*.dll"):
        (Path(folder) / dll.name).symlink_to(dll)
    subprocess.run(["dotnet", Path(folder) / "Checks.dll"], check=True)
PYTEST
done

mkdir -p "artifacts/$name"
for file in "$name.dll" "$name.mod" meitou.json; do
    install -m 644 "bin/Release/net11.0/$file" "artifacts/$name/$file"
done
cd artifacts
sha256sum "$name/$name.dll" "$name/$name.mod" "$name/meitou.json" > checksums
python3 -m zipfile -c "$name.zip" "$name"
