using StructuralInspection;
using System.Text.Json;

var catalog = Document.CreateFieldCatalog();
var peaks = Document.Fields.Peaks;
var single = catalog.Prepare(peaks.ByKey(1).Area);
var current = catalog.Prepare(peaks.Area.Select(peaks.ByKey(1)));
if (!JsonSerializer.SerializeToUtf8Bytes(single.Export()).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(current.Export())))
    throw new InvalidOperationException("保存形式が変わりました。");
var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(2, 201), new Peak(1, 135)]);
var change = single.Compare(before, after).Changes.Single();
if (change is not Change.Modified { Before: InspectionNode.Scalar {Value: 120d}, After: InspectionNode.Scalar {Value: 135d} } ||
    single.Read(new Document([])).Single() is not FieldValue.Missing ||
    catalog.Prepare(peaks.All().Area).Read(before).Count() != 2 ||
    catalog.Prepare(peaks.Where(peaks.Id, id => id == 1).Area).Read(before).Single() is not FieldValue.Present {Scalar.Value: 120d})
    throw new InvalidOperationException("選択結果が異なります。");
Console.WriteLine("ID 1: 120 -> 135, Missing, All, Where, Export v1 OK");

[GenerateFieldCatalog("document", TypedFields = true)]
public sealed partial record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
