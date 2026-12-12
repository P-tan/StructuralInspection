using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StructuralInspection;

// 計算回数の検査用。値のキャッシュは比較結果に任せる。
var calls = new Dictionary<Pump, int>();
int Volume(Pump pump)
{
    calls[pump] = calls.GetValueOrDefault(pump) + 1;
    return pump.Flow * pump.Minutes;
}

var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump => Volume(pump), _ => "送液量"));
var volume = new FieldReference(catalog.Id, new("volume"));
FieldSelectionSnapshot saved = catalog.Prepare(new FieldSelection(volume)).Export();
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
    throw new InvalidOperationException("送液量の変更は 40 → 42 のはずです。");

if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分ログから volume を取得できません。");

var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (row.GetDisplayName(context) != "送液量" ||
    !catalog.TryGetField(row, out var displayed) || displayed.Reference != volume)
    throw new InvalidOperationException("送液量の表示行から volume を取得できません。");

if (calls.GetValueOrDefault(before) != 1 || calls.GetValueOrDefault(after) != 1)
    throw new InvalidOperationException("送液量の計算回数が左右各 1 回ではありません。");

var noiseOnly = restored.CompareStructure(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise のみの変更が差分に含まれました。");

Console.WriteLine("送液量 40 → 42（変更 1 件）。Noise のみの変更は 0 件。");

public sealed record Pump(int Flow, int Minutes, int Noise);
