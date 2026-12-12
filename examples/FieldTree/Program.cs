using StructuralInspection;

// 1. 入力がなくても定義のツリーをたどれる。繰り返すのは要素の値で、定義は一つ。
var catalog = Document.CreateFieldCatalog();
var children = catalog.Fields.ToLookup(field => field.Parent);
PrintDefinitions(null, "");

void PrintDefinitions(FieldReference? parent, string indent)
{
    foreach (var field in children[parent])
    {
        Console.WriteLine($"{indent}{field.Kind} {field.Reference.FieldId.Value}");
        PrintDefinitions(field.Reference, indent + "  ");
    }
}

var peaks = Document.Fields.Peaks;
var repetition = children[null].Single();
var element = children[repetition.Reference].Single();
if (repetition.Reference != peaks.Reference || repetition.Kind != FieldKind.Repeated ||
    element.Kind != FieldKind.Group || !children[element.Reference].Any(f =>
        f.Kind == FieldKind.Scalar && f.Reference == peaks.Area.Reference))
    throw new InvalidOperationException("面積の親子関係が想定と異なります。");

// 2. 全ピークの面積を選ぶ。同じ定義から、キーごとに別の値が得られる。
var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
FieldSelection target = peaks.Area.Select(peaks.All());
var allAreas = catalog.Prepare(target);
var tree = allAreas.Inspect(before);

// 3. このツリーを「1 ピーク 1 行」として表示する。ID は照合キーから取得する。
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

// 4. 定義を変えず、対象を ID 1 に限定する。型付き指定と汎用指定を比較する。
var first = catalog.Prepare(peaks.Area.Select(peaks.ByKey(1)));
var same = catalog.Prepare(new FieldSelection(peaks.Area.Reference, RepeatBinding.ByKey(peaks.Reference, 1)));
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
    RepeatBinding.ByIndex(Field("documents"), 1),
    RepeatBinding.ByKey(Field("peaks"), 1)));
if (secondMeasurement.Read(new Series([before, after])).Single()
    is not FieldValue.Present { Scalar.Value: 135d })
    throw new InvalidOperationException("2 番目の測定で ID 1 の面積を取得できません。");

[GenerateFieldCatalog("document", TypedFields = true)]
public sealed partial record Document([property: FieldId("peaks")] IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, [property: FieldId("area")] double Area);

[GenerateFieldCatalog("series")]
public sealed partial record Series([property: FieldId("documents")] IReadOnlyList<Document> Documents);
