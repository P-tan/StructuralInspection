using System.Text.Json;
using StructuralInspection;
using TypedSpike;

var catalog = Experiment.CreateFieldCatalog();
var rows = Experiment.Fields.Rows;
var oldScope = new FieldReference(catalog.Id, new("old"));
var oldArea = new FieldReference(catalog.Id, new("auto:m:a%2F%C2%B5/e/m:Area"));
Check(rows.Reference == oldScope && rows.Area.Reference == oldArea);
Check(rows.Note.Reference.FieldId.Value == "pinned");
Check(Experiment.Fields.Name.Reference.FieldId.Value == "auto:m:Name");
var generated = catalog.Prepare(new FieldSelection(oldArea, RepeatBinding.ByKey(oldScope, 7)));
#if SI_BOUND_ROWS
var area = rows.ByKey(7).Area;
var filtered = rows.Where(rows.Area, value => value > 100m).Area;
var note = rows.ByKey(7).Note;
var positional = Experiment.Fields.Others.ByIndex(0).Count;
#else
var area = rows.Area.Select(rows.ByKey(7));
var filtered = rows.Area.Select(rows.Where(rows.Area, value => value > 100m));
var note = rows.Note.Select(rows.ByKey(7));
var positional = Experiment.Fields.Others.Count.Select(Experiment.Fields.Others.ByIndex(0));
#endif
var typed = catalog.Prepare(area);
var reflection = ReflectionInspection.CreateFieldCatalog<Experiment>(catalog.Id);
Check(JsonSerializer.Serialize(generated.Export()) == JsonSerializer.Serialize(typed.Export()));
var before = new Experiment([new(7, 90m, null)], [new(1)], "x");
var after = new Experiment([new(7, 120m, "ok")], [new(1)], "x");
foreach (var source in new[] { catalog, reflection })
{
    var roundTrip = source.Restore(generated.Export());
    Check(source.Restore(typed.Export()).Compare(before, after).Changes.Single() is Change.Modified);
    Check(roundTrip.Read(after).Single() is FieldValue.Present { Scalar.Value: 120m });
    Check(source.Prepare(filtered).Compare(before, after).Changes.Single() is Change.Modified);
    Check(source.Prepare(positional).Read(before).Single() is FieldValue.Present { Scalar.Value: 1 });
    Check(source.Prepare(note).Read(before).Single() is FieldValue.Present { Scalar.Value: null });
    _ = source.CreatePresentation(rows.Area.Format((number, context) => number.ToString("F2", context.Culture)));
    var equal = rows.Area.WithComparer(source, new SameBucket());
    Check(!equal.Prepare(area).Compare(before, after).HasChanges);
    Check(source.Prepare(area).Compare(before, after).HasChanges);
}

// A field token cannot prove membership in the effective schema.
var config = InspectionConfiguration.CreateBuilder();
config.For<Experiment>().Member(m => m.Rows).Ignore();
Reject(() => Experiment.CreateFieldCatalog(config.Build()).Prepare(area));
Reject(() => catalog.Prepare(rows.Area.Select()));
Reject(() => catalog.Prepare(new FieldSelection(oldArea, RepeatBinding.ByKey(oldScope, "7"))));
Reject(() => catalog.Prepare(new FieldSelection(oldArea, RepeatBinding.All(Experiment.Fields.Others.Reference))));

// A replacement catalog with the same IDs can change the scalar type.
// Select returns an ordinary FieldSelection; it does not preserve TValue.
var replaced = FieldCatalog<Experiment>.Define(catalog.Id,
    fields => fields.Field(new("auto:m:Name"), x => x.Name.Length));
Check(replaced.Prepare(Experiment.Fields.Name.Select()).Read(before).Single()
    is FieldValue.Present { Scalar.Value: 1 });
Console.WriteLine("IDs, snapshots, filters, comparer, null, index, runtime limits: OK");

static void Check(bool condition)
{
    if (!condition) throw new InvalidOperationException("Contract mismatch");
}
static void Reject(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new InvalidOperationException("Expected validation failure");
}

[GenerateFieldCatalog("exp")]
public sealed partial record Experiment(
    [property: InspectionId("a/µ"), FieldId("old")] IReadOnlyList<Reading>? Rows,
    IReadOnlyList<Counter> Others, string Name);
public sealed record Reading([property: InspectionKey, InspectionIgnore] int Id, decimal Area,
    [property: FieldId("pinned")] string? Note);
public sealed record Counter(int Count);
internal sealed class SameBucket : IEqualityComparer<decimal>
{
    public bool Equals(decimal x, decimal y) => GetHashCode(x) == GetHashCode(y);
    public int GetHashCode(decimal value) => (int)(value / 200m);
}
