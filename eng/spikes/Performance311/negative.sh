#!/usr/bin/env bash
set -euo pipefail
source_commit=6fea50e64179fbc6ba033e47dd5951328b13278e
root=$(git rev-parse --show-toplevel)
mkdir -- "$1"
out=$(cd "$1" && pwd)
for sha in 830d3913e2ad13db112bfc127b85d25947da5d5a d5d7a586904be749d18095d0323ac3f8adf465eb "$source_commit"; do
    folder="$out/${sha:0:7}"
    mkdir "$folder"
    git -C "$root" archive "$sha" | tar -x -C "$folder"
    label=${sha:0:7}
    if [[ "$sha" == "$source_commit" ]]; then
        # Two independent faults in a throwaway copy of the CALLER, never the product.
        label=injected
        file="$folder/benchmarks/V4ApiCosts/Program.cs"
        sed -i -e 's/() => catalog.TryGetField(value, out _) ? 1 : 0/() => { GC.KeepAlive(new byte[256]); return catalog.TryGetField(value, out _) ? 1 : 0; }/' \
               -e 's/() => comparison.HasChanges ? 1 : 0/() => { Thread.SpinWait(2048); return comparison.HasChanges ? 1 : 0; }/' "$file"
    else
        git -C "$root" archive "$source_commit" benchmarks/V4ApiCosts | tar -x -C "$folder"
    fi
    project="$folder/benchmarks/V4ApiCosts"
    dotnet build "$project" -c Release -warnaserror >&2
    for tfm in net10.0 net11.0; do
        output="$out/$label-$tfm.md"
        status=0
        dotnet "$project/bin/Release/$tfm/V4ApiCosts.dll" --strict > "$output" || status=$?
        test "$status" = 1
        tail -1 "$output"
        if [[ "$label" == injected ]]; then
            grep -E '^\| TryGetField.reference .*\| bytes \|$' "$output"
            grep -E '^\| HasChanges.cached .*\| time \|$' "$output"
        else
            grep -E '^\| Report \| 512 .*bytes \|$' "$output"
        fi
    done
done
