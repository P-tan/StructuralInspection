using StructuralInspection;

// 1. 入力を開く前に、選択画面で展開した項目の直下だけを取得する。
var catalog = Document.CreateFieldCatalog();
var peaks = catalog.GetChildren().Single();
var element = catalog.GetChildren(peaks.Reference).Single();
var members = catalog.GetChildren(element.Reference).ToArray();
Console.WriteLine($"{peaks.Kind} {peaks.Reference.FieldId.Value}");
Console.WriteLine($"  {element.Kind} {element.Reference.FieldId.Value}");
foreach (var member in members)
    Console.WriteLine($"    {member.Kind} {member.Reference.FieldId.Value}");

// 2. 画面で Area を選び、すべてのピークを対象にする。
var area = members.Single(f => f.Reference == Document.Fields.Peaks.Area.Reference);
if (peaks.Kind != FieldKind.Repeated || element.Kind != FieldKind.Group ||
    area.Kind != FieldKind.Scalar || area.Parent != element.Reference || catalog.GetChildren(area.Reference).Any())
    throw new InvalidOperationException("面積の親子関係が想定と異なります。");
// 親に戻る操作と、最上位から選択項目までのパンくずを作る操作。
var parent = catalog.GetParent(area.Reference);
var trail = catalog.GetAncestors(area.Reference).Reverse().Append(area).ToArray();
if (parent?.Reference != element.Reference || catalog.GetParent(peaks.Reference) is not null ||
    !trail.Select(f => f.Reference).SequenceEqual([peaks.Reference, element.Reference, area.Reference]))
    throw new InvalidOperationException("選択した面積までの経路が一致しません。");
Console.WriteLine(string.Join(" / ", trail.Select(f => f.GetDisplayName(PresentationContext.Current))));

var target = new FieldSelection(area.Reference, ElementSelector.All(peaks.Reference));
var allAreas = catalog.Prepare(target);

// 3. 入力を開き、面積と照合キーを「1 ピーク 1 行」で表示する。
var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var tree = allAreas.Inspect(before);
Console.WriteLine("ID | 面積");
var rows = tree.EnumerateScalars().Select(item =>
{
    var key = (PathSegment.Key)item.Path.Parent!.LastSegment!;
    return (Id: (int)key.Value!, Area: (double)item.Scalar.Value!);
}).ToArray();
if (!rows.SequenceEqual([(1, 120d), (2, 200d)]))
    throw new InvalidOperationException("ピークのキーと面積が一致しません。");
foreach (var row in rows)
    Console.WriteLine($"{row.Id} | {row.Area}");

// 4. 同じ選択で比較し、次に対象を ID 1 に限定する。
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var changes = allAreas.CompareStructure(before, after).Changes.ToArray();
if (changes.Length != 3 || !changes.Any(c => c is Change.Modified) ||
    !changes.Any(c => c is Change.Removed) || !changes.Any(c => c is Change.Added))
    throw new InvalidOperationException("面積の変更、削除、追加が各 1 件のはずです。");
foreach (var change in changes)
    Console.WriteLine(change.GetType().Name);

var first = catalog.Prepare(Document.Fields.Peaks.ByKey(1).Area);
var same = catalog.Prepare(new FieldSelection(area.Reference, ElementSelector.ByKey(peaks.Reference, 1)));
foreach (var view in new[] { first, same })
{
    if (view.CompareStructure(before, after).Changes.Single() is not Change.Modified
        { Before: InspectionNode.Scalar { Value: 120d }, After: InspectionNode.Scalar { Value: 135d } })
        throw new InvalidOperationException("ID 1 の面積だけが変わるはずです。");
}

// 5. 測定をまとめた場合は、外側の測定と内側のピークを個別に指定する。
var series = Series.CreateFieldCatalog();
FieldReference Field(string id) => new(series.Id, new FieldId(id));
var secondMeasurement = series.Prepare(new FieldSelection(
    Field("area"),
    ElementSelector.ByIndex(Field("documents"), 1),
    ElementSelector.ByKey(Field("peaks"), 1)));
if (secondMeasurement.Read(new Series([before, after])).Single()
    is not FieldValue.Present { Scalar.Value: 135d })
    throw new InvalidOperationException("2 番目の測定で ID 1 の面積を取得できません。");

// 6. 再帰する部品表の定義を子の重さまで表示し、その項目だけを読む。
var parts = Part.CreateFieldCatalog();
if (!parts.IsRecursive)
    throw new InvalidOperationException("部品は子部品を持ちます。");
var preview = parts.GetDescendants(maxDepth: 3).ToArray();
var children = parts.GetChildren().Single(f => f.Kind == FieldKind.Repeated);
var child = parts.GetChildren(children.Reference).Single();
var weight = parts.GetChildren(child.Reference).Single(f => f.Kind == FieldKind.Scalar);
var weights = parts.Prepare(new FieldSelection(weight.Reference, ElementSelector.All(children.Reference)));
var assembly = new Part(10, [new Part(7, [new Part(4, [])])]);
if (!preview.Any(f => f.Reference == weight.Reference) ||
    weights.Read(assembly).Single() is not FieldValue.Present { Scalar.Value: 7 })
    throw new InvalidOperationException("子部品の重さだけを取得できません。");

// 7. 同じカタログ内でも、再帰に到達しない枝だけなら全件を取得できる。
var report = AssemblyReport.CreateFieldCatalog();
var measurements = new FieldReference(report.Id, new("measurements"));
var columns = report.GetDescendants(measurements).Where(f => f.Kind == FieldKind.Scalar).ToArray();
if (!report.IsRecursive || columns.Length != 2 || columns[0].Reference.FieldId.Value != "area" ||
    columns[1].ValueType != typeof(int))
    throw new InvalidOperationException("測定の枝には面積と ID が必要です。");

[GenerateFieldCatalog("assembly")]
public sealed partial record AssemblyReport([property: FieldId("measurements")] Document Measurements, Part Assembly);

[GenerateFieldCatalog("parts")]
public sealed partial record Part(int Weight, IReadOnlyList<Part> Children);

[GenerateFieldCatalog("document", TypedFields = true)]
public sealed partial record Document([property: FieldId("peaks")] IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, [property: FieldId("area")] double Area);

[GenerateFieldCatalog("series")]
public sealed partial record Series([property: FieldId("documents")] IReadOnlyList<Document> Documents);
