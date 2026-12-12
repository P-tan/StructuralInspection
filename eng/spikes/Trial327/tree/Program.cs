using System;
using System.Collections.Generic;
using System.Linq;
using StructuralInspection;

var catalog = Part.CreateFieldCatalog();
if (!catalog.IsRecursive)
    throw new InvalidOperationException("部品の項目定義が再帰していません。");

foreach (var field in catalog.EnumerateFields(maxDepth: 3))
    Console.WriteLine($"{field.Reference} ({field.ValueType})");

// Children の直下には、部品一つ分の定義を表すグループがある。
var children = catalog.GetChildren().Single(f => f.Repetition?.ElementType == typeof(Part));
var element = catalog.GetChildren(children.Reference).Single();
var quantity = catalog.GetChildren(element.Reference).Single(f => f.ValueType == typeof(int));
var selection = new FieldSelection(quantity.Reference, ElementSelector.ByIndex(children.Reference, 0));
var saved = catalog.Prepare(selection).Export();
var restored = catalog.Restore(saved);

// 親・孫・2番目の子だけを変更しても、対象の数量は変わらない。
var before = new Part(10, [new Part(2, [new Part(5, [])]), new Part(7, [])]);
var otherChanges = new Part(11, [new Part(2, [new Part(6, [])]), new Part(8, [])]);
if (restored.CompareStructure(before, otherChanges).HasChanges)
    throw new InvalidOperationException("選択範囲外の変更を検出しました。");

var after = new Part(11, [new Part(4, [new Part(6, [])]), new Part(8, [])]);
var change = restored.CompareStructure(before, after).Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 2 },
        After: InspectionNode.Scalar { Value: 4 }
    } ||
    !catalog.TryGetField(change, out var changedField) ||
    changedField.Reference != quantity.Reference)
    throw new InvalidOperationException("先頭の子部品の数量変更（2 → 4）と一致しません。");

[GenerateInspection, GenerateFieldCatalog("parts")]
public sealed partial record Part(int Quantity, IReadOnlyList<Part> Children);
