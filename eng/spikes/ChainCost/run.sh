#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
work=$(mktemp -d)
for commit in e994810 598f3a2; do
    echo "$commit"
    mkdir "$work/$commit"
    git -C ../../.. archive "$commit" src Directory.Build.props skills | tar -x -C "$work/$commit"
    dotnet build -p:ProductRoot="$work/$commit" --artifacts-path "$work/out-$commit" -c Release -warnaserror "$@" >&2
    dotnet "$work/out-$commit/bin/ChainCost/release/ChainCost.dll"
done
