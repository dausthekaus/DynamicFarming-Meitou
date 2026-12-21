#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
name=DynamicFarming-Meitou
dotnet build checks/Checks.csproj -c Release
dotnet checks/bin/Release/net11.0/Checks.dll
mkdir -p "artifacts/$name"
for file in "$name.dll" "$name.mod" meitou.json; do
    install -m 644 "bin/Release/net11.0/$file" "artifacts/$name/$file"
done
cd artifacts
sha256sum "$name/$name.dll" "$name/$name.mod" "$name/meitou.json" > checksums
python3 -m zipfile -c "$name.zip" "$name"
