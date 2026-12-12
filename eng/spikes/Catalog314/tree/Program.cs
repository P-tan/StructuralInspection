using System;
using System.Collections.Generic;
using System.Linq;
using StructuralInspection;

// 入力を開く前に、画面で展開した段の直下だけを取得する。
var catalog = Document.CreateFieldCatalog();
var peaks = catalog.GetChildren()
    .Single(field => field.Reference == Document.Fields.Peaks.Reference);
if (peaks.Repetition is not { Kind: GroupKind.KeyedSequence, KeyType: var keyType }
    || keyType != typeof(int))
    throw new InvalidOperationException("Peaks の照合キーが int ではありません。");

var element = catalog.GetChildren(peaks.Reference).Single();
var area = catalog.GetChildren(element.Reference)
    .Single(field => field.Reference == Document.Fields.Peaks.Area.Reference);
const int peakId = 7;
var selected = catalog.Prepare(new FieldSelection(
    area.Reference, ElementSelector.ByKey(peaks.Reference, peakId)));

var before = new Document([new Peak(7, 100), new Peak(8, 200)]);
var after = new Document([new Peak(8, 250), new Peak(7, 105)]);
if (selected.Read(before).Single() is not FieldValue.Present { Scalar.Value: 100d } ||
    selected.Read(after).Single() is not FieldValue.Present { Scalar.Value: 105d })
    throw new InvalidOperationException("ID 7 の面積を正しく取得できませんでした。");

var comparison = selected.CompareStructure(before, after);
if (comparison.Changes.Single() is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 100d },
        After: InspectionNode.Scalar { Value: 105d }
    } change ||
    change.Path.Parent?.LastSegment is not PathSegment.Key { Value: peakId } ||
    !catalog.TryGetField(change, out var changedField) ||
    changedField.Reference != area.Reference)
    throw new InvalidOperationException("ID 7 の面積変更を確認できませんでした。");

Console.WriteLine("ID 7 の面積変更 1 件を確認しました。100 → 105");

[GenerateFieldCatalog("document", TypedFields = true)]
public sealed partial record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
