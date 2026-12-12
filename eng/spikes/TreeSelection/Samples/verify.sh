#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
dotnet restore -warnaserror "$@"
for sample in FieldTree PeakReport MeasurementReport DynamicReport; do
    for mode in Current SI_TREE_STRUCT SI_TREE_EXTENSION; do
        echo "$sample $mode"
        source_file="../../../../examples/$sample/Program.cs"
        if [[ "$mode" == Current ]]; then
            cp "$source_file" obj/Example.cs
        else
            sed -e 's/peaks.Area.Select(peaks.All())/peaks.All().Area/' \
                -e 's/peaks.Area.Select(peaks.ByKey(1))/peaks.ByKey(1).Area/' \
                -e 's/peaks.Area.Select(row)/row.Area/' \
                -e 's/area.Select(rows.All())/rows.All().Area/' \
                -e 's/area.Select(filter)/filter.Area/' "$source_file" > obj/Example.cs
        fi
        dotnet build --no-restore -c Release -warnaserror -p:SelectionMode="$mode"
        dotnet bin/Release/net10.0/Samples.dll > "obj/$sample-$mode.txt"
        diff -u "obj/$sample-Current.txt" "obj/$sample-$mode.txt"
    done
done
