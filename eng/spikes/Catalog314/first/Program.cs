using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StructuralInspection;

// 評価回数の検証用。計算結果は入力だけで決まる。
var calls = new Dictionary<Pump, int>(ReferenceEqualityComparer.Instance);
var catalog = FieldCatalog<Pump>.Define(new("pump"), fields =>
    fields.Field(new("volume"), pump =>
    {
        calls[pump] = calls.GetValueOrDefault(pump) + 1;
        return pump.Flow * pump.Minutes;
    }, _ => "送液量"));

var volume = new FieldReference(catalog.Id, new("volume"));
var saved = catalog.Prepare(new FieldSelection(volume)).Export();
var selected = catalog.Restore(saved);

var before = new Pump(2, 20, 0);
var after = new Pump(2, 21, 1);
var comparison = selected.CompareStructure(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified ||
    !catalog.TryGetField(change, out var logged) || logged.Reference != volume)
    throw new InvalidOperationException("差分ログから送液量の列を特定できません。");

var row = comparison.Project().EnumerateRows()
    .Single(r => r.After?.DirectChange is Change.Modified);
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (row.Before?.Origin.Node is not InspectionNode.Scalar { Value: 40 } ||
    row.After is not { } node ||
    node.Origin.Node is not InspectionNode.Scalar { Value: 42 } ||
    node.GetDisplayName(context) != "送液量" ||
    !catalog.TryGetField(node, out var visible) || visible.Reference != volume)
    throw new InvalidOperationException("送液量の投影行の値、表示名、または列 ID が一致しません。");

if (calls.GetValueOrDefault(before) != 1 || calls.GetValueOrDefault(after) != 1)
    throw new InvalidOperationException("送液量の計算回数が左右各 1 回ではありません。");

var noiseOnly = selected.CompareStructure(before, before with { Noise = 1 });
if (noiseOnly.Changes.Any())
    throw new InvalidOperationException("Noise だけの変更が検出されました。");

Console.WriteLine("送液量 40 → 42 の変更 1 件、左右各 1 回の計算、Noise のみの変更 0 件を確認しました。");

public sealed record Pump(int Flow, int Minutes, int Noise);
