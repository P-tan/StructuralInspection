#!/usr/bin/env bash
# Pass the temporary directory printed by run.sh.
set -euo pipefail
cd "$1"
mkdir -p isolated
for ref in base head; do
    (
        cd "$ref"
        sed -e '/^    int result = action();/i\    if(name != Environment.GetEnvironmentVariable("SI_CASE")) return;\n    long warm = Stopwatch.GetTimestamp();\n    do { _ = action(); } while(Stopwatch.GetElapsedTime(warm).TotalMilliseconds < 600);' \
            -e '/^    ("All",/i\    ("WhereAll", RepeatBinding.Where<int>(rows, id, key => key >= 0), n),\n    ("WhereNone", RepeatBinding.Where<int>(rows, id, key => key < 0), 0),' \
            -e 's/TotalMilliseconds >= 20/TotalMilliseconds >= 120/' \
            benchmarks/V4PairedComparison/Release.cs > consumer/Release.cs
        dotnet build consumer -c Release --no-restore -warnaserror
    )
done
unset DOTNET_TieredCompilation
for spec in base-1 head-1 head-2 base-2; do
    for name in All keyed-all Where WhereAll WhereNone; do
        SI_CASE="$name" dotnet --fx-version 10.0.16 "${spec%-*}/consumer/bin/Release/net10.0/Consumer.dll"
    done > "isolated/$spec.txt"
done
