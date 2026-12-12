#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=$(git -C "$here" rev-parse --show-toplevel)
mkdir -- "$1"
out=$(cd "$1" && pwd)
for v in base candidate; do
  case "$v" in
    base) sha=${BASELINE_COMMIT:-34bc22d69eca4c59ba0e029b490e5a95c1e54e3b} ;;
    candidate) sha=${CANDIDATE_COMMIT:-2763c7ce768e0e9f361e0287ae0ab8e8f81094b1} ;;
  esac
  target="$out/consumer-$v"
  source="$out/source-$v"
  mkdir "$target" "$source"
  git -C "$root" archive "$sha" | tar -x -C "$source"
  cp "$here/Consumer.csproj" "$target/"
  cp "$source/benchmarks/V4PairedComparison/Release.cs" "$target/"
  patch -s "$target/Release.cs" < "$here/report.patch"
  dotnet build "$target/Consumer.csproj" -p:InspectionSource="$source" -c Release -warnaserror
done
