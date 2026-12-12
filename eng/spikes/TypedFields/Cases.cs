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
#if !SI_SCOPED_ROWS
Reject(() => catalog.Prepare(rows.Area.Select()));
#endif
Reject(() => catalog.Prepare(new FieldSelection(oldArea, RepeatBinding.ByKey(oldScope, "7"))));
Reject(() => catalog.Prepare(new FieldSelection(oldArea, RepeatBinding.All(Experiment.Fields.Others.Reference))));

// A replacement catalog with the same IDs can change the scalar type.
// Only the scoped prototype retains the expected type until Prepare.
var replaced = FieldCatalog<Experiment>.Define(catalog.Id,
    fields =>
    {
        fields.Field(new("auto:m:Name"), x => x.Name.Length);
        fields.Field(new("other"), x => x.Name);
    });
#if SI_SCOPED_ROWS
Reject(() => replaced.Prepare(Experiment.Fields.Name.Select()));
var other = new FieldSelection(new(catalog.Id, new("other")));
var untyped = new FieldSelection(Experiment.Fields.Name.Reference);
Check(replaced.Prepare(other, untyped).Read(before).Count() == 2);
Reject(() => replaced.Prepare(other, Experiment.Fields.Name.Select()));
Reject(() => replaced.Prepare(Experiment.Fields.Name.Select(), other));
Check(replaced.Prepare(new FieldSelection(Experiment.Fields.Name.Reference)).Read(before).Single()
    is FieldValue.Present { Scalar.Value: 1 });
var original = catalog.Prepare(Experiment.Fields.Name.Select());
Check(original.Read(before).Single() is FieldValue.Present { Scalar.Value: "x" });
Check(catalog.Restore(original.Export()).Read(before).Single() is FieldValue.Present { Scalar.Value: "x" });
// The original persisted data does not carry the expected value type.
Check(replaced.Restore(original.Export()).Read(before).Single() is FieldValue.Present { Scalar.Value: 1 });
// A rename can retain the old reference while the old source-level name stops compiling.
var renamed = Renamed.CreateFieldCatalog();
var pinned = Renamed.Fields.NewName;
Check(pinned.Reference == Experiment.Fields.Name.Reference);
Check(renamed.Restore(original.Export()).Read(new Renamed("ok")).Single() is FieldValue.Present { Scalar.Value: "ok" });
// An unrelated model is still allowed to have its own Fields property.
Check(Legacy.CreateFieldCatalog().Fields.Count == 1 && new Legacy(7).Fields == 7);
var references = new object[64];
Parallel.For(0, references.Length, i => references[i] = Sibling.Fields.Rows.Area);
Check(references.All(x => ReferenceEquals(x, references[0])));
#else
Check(replaced.Prepare(Experiment.Fields.Name.Select()).Read(before).Single()
    is FieldValue.Present { Scalar.Value: 1 });
#endif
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

#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
#endif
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

#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
[GenerateFieldCatalog("sibling")]
public sealed partial record Sibling(IReadOnlyList<Reading> Rows);

[TypedSpike.GenerateTypedFields, GenerateFieldCatalog("exp")]
public sealed partial record Renamed([property: FieldId("auto:m:Name")] string NewName);

[GenerateFieldCatalog("legacy")]
public sealed partial record Legacy(int Fields);
#endif
