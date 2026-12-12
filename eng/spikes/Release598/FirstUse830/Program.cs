using System;
using System.Globalization;
using System.Linq;
using StructuralInspection;

var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
int beforeCalls = 0, afterCalls = 0;

int Volume(Pump pump)
{
    // 最初の比較で、各入力が評価された回数を個別に記録する。
    if (ReferenceEquals(pump, before)) beforeCalls++;
    if (ReferenceEquals(pump, after)) afterCalls++;
    return pump.Flow * pump.Minutes;
}

var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump => Volume(pump), _ => "送液量"));
var volume = new FieldReference(catalog.Id, new("volume"));
FieldSelectionSnapshot saved = catalog.Prepare(new FieldSelection(volume)).Export();
var selection = catalog.Restore(saved);

var comparison = selection.CompareStructure(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 40 },
        After: InspectionNode.Scalar { Value: 42 }
    })
    throw new InvalidOperationException("送液量が 40 から 42 に変わっていません。");
if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分から volume を特定できません。");

var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (row.GetDisplayName(context) != "送液量")
    throw new InvalidOperationException("送液量の表示名が異なります。");
if (!catalog.TryGetField(row, out var displayed) || displayed.Reference != volume)
    throw new InvalidOperationException("表示行から volume を特定できません。");
if (beforeCalls != 1 || afterCalls != 1)
    throw new InvalidOperationException($"送液量の計算回数は変更前 {beforeCalls} 回、変更後 {afterCalls} 回です。");

var noiseOnly = selection.CompareStructure(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise だけの変更が差分に含まれました。");

Console.WriteLine("送液量 40 → 42 の変更が 1 件、Noise のみの変更は 0 件です。");

public sealed record Pump(int Flow, int Minutes, int Noise);
