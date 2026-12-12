using System;
using System.Globalization;
using System.Linq;
using StructuralInspection;

const string volumeId = "volume";
var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
int beforeCalls = 0, afterCalls = 0;

var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new(volumeId), pump =>
    {
        // 最初の比較に使う左右の入力について、計算回数だけを計測する。
        if (ReferenceEquals(pump, before)) beforeCalls++;
        if (ReferenceEquals(pump, after)) afterCalls++;
        return pump.Flow * pump.Minutes;
    }, _ => "送液量"));

var volume = new FieldReference(catalog.Id, new(volumeId));
FieldSelectionSnapshot saved = catalog.Prepare(new FieldSelection(volume)).Export();
var restored = catalog.Restore(saved);

var comparison = restored.CompareStructure(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 40 },
        After: InspectionNode.Scalar { Value: 42 }
    })
    throw new InvalidOperationException("送液量が 40 から 42 に変更されていません。");
if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分から volume を特定できません。");

var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (row.GetDisplayName(context) != "送液量" ||
    !catalog.TryGetField(row, out var projected) || projected.Reference != volume)
    throw new InvalidOperationException("送液量の表示行から volume を特定できません。");
if (beforeCalls != 1 || afterCalls != 1)
    throw new InvalidOperationException($"計算回数が不正です。変更前 {beforeCalls} 回、変更後 {afterCalls} 回。");

var noiseOnly = restored.CompareStructure(new Pump(2, 20, 0), new Pump(2, 20, 1));
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise だけの変更を検出しました。");

Console.WriteLine("送液量（volume）40 → 42。変更 1 件、左右各 1 回計算。Noise のみの変更は 0 件。");

public sealed record Pump(int Flow, int Minutes, int Noise);
