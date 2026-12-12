using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StructuralInspection;

var calls = new Dictionary<Pump, int>();

int Volume(Pump pump)
{
    // 検証用に、入力ごとの計算回数だけを記録する。
    calls[pump] = calls.GetValueOrDefault(pump) + 1;
    return pump.Flow * pump.Minutes;
}

var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump => Volume(pump), _ => "送液量"));
var volume = new FieldReference(catalog.Id, new("volume"));
var saved = catalog.Prepare(new FieldSelection(volume)).Export();
var restored = catalog.Restore(saved);

var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
var comparison = restored.CompareStructure(before, after);

var change = comparison.Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 40 },
        After: InspectionNode.Scalar { Value: 42 }
    })
    throw new InvalidOperationException("送液量が 40 から 42 に変わっていません。");

if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("変更から volume を特定できません。");

var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
if (row.GetDisplayName(context) != "送液量" ||
    !catalog.TryGetField(row, out var displayed) || displayed.Reference != volume)
    throw new InvalidOperationException("送液量の表示行から volume を特定できません。");

if (calls.Count != 2 || calls.GetValueOrDefault(before) != 1 || calls.GetValueOrDefault(after) != 1)
    throw new InvalidOperationException("送液量の計算回数が左右各1回ではありません。");

var noiseOnly = restored.CompareStructure(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise のみの変更が差分に含まれました。");

Console.WriteLine("送液量の変更は1件、Noise のみの変更は0件です。");

public record Pump(int Flow, int Minutes, int Noise);
