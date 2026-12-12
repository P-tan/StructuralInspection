using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StructuralInspection;

// 検証用の計測。計算結果には呼び出し回数を使わない。
var calls = new Dictionary<Pump, int>(ReferenceEqualityComparer.Instance);
var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump =>
    {
        calls[pump] = calls.GetValueOrDefault(pump) + 1;
        return pump.Flow * pump.Minutes;
    }, _ => "送液量"));

var volume = new FieldReference(catalog.Id, new("volume"));
FieldSelectionSnapshot saved = catalog.Prepare(new FieldSelection(volume)).Export();
var restored = catalog.Restore(saved);

var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
var comparison = restored.Compare(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 40 },
        After: InspectionNode.Scalar { Value: 42 }
    })
    throw new InvalidOperationException("送液量の変更が 40 → 42 ではありません。");

if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分ログから volume を取得できません。");

var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified).After!;
if (row.GetDisplayName(context) != "送液量" ||
    !catalog.TryGetField(row, out var displayed) || displayed.Reference != volume)
    throw new InvalidOperationException("投影した送液量の行から volume を取得できません。");

if (calls.GetValueOrDefault(before) != 1 || calls.GetValueOrDefault(after) != 1)
    throw new InvalidOperationException("送液量の計算回数が左右各 1 回ではありません。");

var noiseOnly = restored.Compare(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise だけの変更が差分に含まれています。");

Console.WriteLine("送液量 40 → 42、変更 1 件、両方の列 ID は volume、計算は左右各 1 回。Noise のみの変更は 0 件。");

public sealed record Pump(int Flow, int Minutes, int Noise);
