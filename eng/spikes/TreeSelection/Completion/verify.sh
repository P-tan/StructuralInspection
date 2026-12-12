#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet restore Completion -warnaserror "$@"
dotnet restore Usage/Consumer -warnaserror "$@"
dotnet build Completion -c Release --no-restore -warnaserror
for mode in Current SI_TREE_STRUCT SI_TREE_EXTENSION; do
    dotnet build Usage/Consumer -c Release --no-restore -warnaserror -p:SelectionMode="$mode"
    echo "Testing $mode"
    dotnet Completion/bin/Release/net11.0/Completion.dll Usage/Consumer/bin/Release/net11.0
done
