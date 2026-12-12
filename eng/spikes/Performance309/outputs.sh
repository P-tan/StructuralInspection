#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=$(cd "$1" && pwd)
for version in base candidate; do
    src="$out/source-$version"
    target="$out/outputs-$version"
    mkdir "$target"
    cp "$here/../Performance305/All/Consumer.csproj" "$here/Outputs.cs" "$target/"
    dotnet build "$target/Consumer.csproj" -c Release -warnaserror -p:InspectionSource="$src" >&2
    dotnet "$target/bin/Release/net10.0/Consumer.dll" >"$target/results"
    test "$(wc -l < "$target/results")" -eq 720
done
cd "$out"
diff -u outputs-base/results outputs-candidate/results
sha256sum outputs-{base,candidate}/results
