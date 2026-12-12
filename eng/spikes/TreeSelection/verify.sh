#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
for project in Usage/Consumer Checks Cost; do
    dotnet restore "$project" -warnaserror "$@"
done
for mode in Current SI_TREE_STRUCT SI_TREE_EXTENSION; do
    echo "Testing $mode"
    dotnet build Usage/Consumer -c Release --no-restore -warnaserror -p:SelectionMode="$mode"
    for tfm in net10.0 net11.0; do
        dotnet "Usage/Consumer/bin/Release/$tfm/Consumer.dll"
    done
done
for project in Checks Cost; do
    dotnet build "$project" -c Release --no-restore -warnaserror
    DOTNET_TieredCompilation=0 dotnet "$project/bin/Release/net11.0/$project.dll"
done
