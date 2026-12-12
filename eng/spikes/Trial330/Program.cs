using System;
using System.Collections.Generic;
using System.Linq;
using StructuralInspection;

var catalog = Part.CreateFieldCatalog();
if (!catalog.IsRecursive)
    throw new InvalidOperationException("部品の項目定義が再帰していません。");

// 入力を作る前に、型から得た定義を上から 3 段だけ表示する。
var children = catalog.GetChildren().Single(f => f.Repetition?.ElementType == typeof(Part));
var child = catalog.GetChildren(children.Reference).Single();
var quantity = catalog.GetChildren(child.Reference).Single(f => f.ValueType == typeof(int));

foreach (var field in catalog.GetDescendants(maxDepth: 3))
{
    var depth = catalog.GetAncestors(field.Reference).Count() + 1;
    if (depth > 3)
        throw new InvalidOperationException("表示候補が 3 段を超えています。");

    var label = field.Repetition is not null ? "子の一覧"
        : field.ValueType == typeof(int) ? "数量" : "子の要素";
    Console.WriteLine(new string(' ', 2 * (depth - 1)) + label);
}

if (catalog.GetParent(quantity.Reference)?.Reference != child.Reference)
    throw new InvalidOperationException("数量の親が子の要素と一致しません。");

var breadcrumbs = catalog.GetAncestors(quantity.Reference)
    .Reverse().Append(quantity).Select(f => f.Reference);
if (!breadcrumbs.SequenceEqual([children.Reference, child.Reference, quantity.Reference]))
    throw new InvalidOperationException("数量のパンくずの順序が正しくありません。");
if (catalog.GetDescendants(quantity.Reference).Any())
    throw new InvalidOperationException("数量の下に項目があります。");

var selection = new FieldSelection(quantity.Reference, ElementSelector.ByIndex(children.Reference, 0));
var saved = catalog.Prepare(selection).Export();
var restored = catalog.Restore(saved);

// 2 番目の子も変え、先頭だけを選択できていることを確かめる。
var before = new Part(1, [new Part(2, [new Part(3, [])]), new Part(7, [])]);
var after = new Part(10, [new Part(4, [new Part(30, [])]), new Part(8, [])]);
var change = restored.CompareStructure(before, after).Changes.Single();
if (change is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 2 },
        After: InspectionNode.Scalar { Value: 4 }
    } ||
    !catalog.TryGetField(change, out var changed) || changed.Reference != quantity.Reference)
    throw new InvalidOperationException("先頭の子の数量の変更を確認できません。");

Console.WriteLine("先頭の子の数量 2 → 4（差分 1 件）");

[GenerateInspection, GenerateFieldCatalog("parts")]
public sealed partial record Part(int Quantity, IReadOnlyList<Part> Children);
