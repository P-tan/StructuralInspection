#!/usr/bin/env bash
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
cd "$src"
repo=$(git rev-parse --show-toplevel)
tmp=$(mktemp -d)
echo "Output: $tmp"
mkdir "$tmp"/{base,head,steady}
git -C "$repo" archive ce669fade25c87e9ca08e39f7a2eb011d8601113 | tar -x -C "$tmp/base"
git -C "$repo" archive bc4ba3b095e9556e3cf7b357571facd3fd6943e2 | tar -x -C "$tmp/head"
cp Extra.txt "$tmp/"
cd "$tmp"
{
    echo 'using StructuralInspection;'
    echo '[GenerateFieldCatalog("wide"), GenerateInspection]'
    echo 'public sealed partial class Wide {'
    for i in {1..499}; do echo "public int P$i => throw new InvalidOperationException();"; done
    echo 'public int Amount { get; init; } }'
    echo '[GenerateInspection] public sealed record Scalars(int[] Values);'
    echo '[GenerateInspection] public sealed record Nested(Nested? Next, IReadOnlyList<Row> Values);'
} > Wide.cs
for ref in base head; do bash "$src/prepare.sh" "$ref"; done
for mode in . steady; do
    if [[ $mode == steady ]]; then export DOTNET_TieredCompilation=0; else unset DOTNET_TieredCompilation; fi
    for spec in base-1 head-1 head-2 base-2; do
        dotnet --fx-version 10.0.16 "${spec%-*}/consumer/bin/Release/net10.0/Consumer.dll" > "$mode/$spec.txt"
    done
    (cd "$mode"; python3 "$src/stats.py")
done
