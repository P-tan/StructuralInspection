using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StructuralInspection;

// 検証用に、各入力の計算回数だけを記録する。
var calls = new Dictionary<Pump, int>(ReferenceEqualityComparer.Instance);
var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump =>
    {
        calls[pump] = calls.GetValueOrDefault(pump) + 1;
        return pump.Flow * pump.Minutes;
    }, _ => "送液量"));

var volume = new FieldReference(catalog.Id, new("volume"));
FieldSelectionSnapshot saved = catalog.Prepare(new FieldSelection(volume)).Export();
var selection = catalog.Restore(saved);

var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
var comparison = selection.CompareStructure(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 40 },
        After: InspectionNode.Scalar { Value: 42 }
    })
    throw new InvalidOperationException("送液量が 40 から 42 に変化していません。");
if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分から volume を特定できません。");

var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (row.GetDisplayName(context) != "送液量")
    throw new InvalidOperationException("投影行の表示名が一致しません。");
if (!catalog.TryGetField(row, out var displayed) || displayed.Reference != volume)
    throw new InvalidOperationException("投影行から volume を特定できません。");

if (calls.GetValueOrDefault(before) != 1 || calls.GetValueOrDefault(after) != 1)
    throw new InvalidOperationException("送液量の計算回数が左右各 1 回ではありません。");

var noiseOnly = selection.CompareStructure(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise だけの変更が検出されました。");

Console.WriteLine("送液量 40 → 42（1 件）。Noise だけの変更は 0 件。");

public sealed record Pump(int Flow, int Minutes, int Noise);
