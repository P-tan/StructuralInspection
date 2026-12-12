#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=$(git -C "$here" rev-parse --show-toplevel)
mkdir -- "$1"
out=$(cd "$1" && pwd)
for version in base candidate; do
    case "$version" in
        base) sha=d5d7a586904be749d18095d0323ac3f8adf465eb ;;
        candidate) sha=b5c6b9b9bb3d182f8dab737e748cda7123b9736e ;;
    esac
    src="$out/source-$version"
    target="$out/consumer-$version"
    mkdir "$src" "$target"
    git -C "$root" archive "$sha" | tar -x -C "$src"
    cp "$here/../Performance305/All/Consumer.csproj" "$here/Program.cs" "$target/"
    dotnet build "$target/Consumer.csproj" -c Release -warnaserror -p:InspectionSource="$src" >&2
done
for version in base candidate candidate base candidate base base candidate; do
    echo "$version"
    DOTNET_TieredCompilation=0 dotnet "$out/consumer-$version/bin/Release/net10.0/Consumer.dll" >"$out/current"
    head -2 "$out/current" >"$out/hashes"
    if [[ ! -f "$out/expected" ]]; then cp "$out/hashes" "$out/expected"; fi
    diff -u "$out/expected" "$out/hashes"
    cat "$out/current"
done
