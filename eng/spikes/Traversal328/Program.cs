using StructuralInspection;

static void Check(bool ok)
{
    if (!ok) throw new InvalidOperationException("Unexpected result");
}
static void Reject<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(typeof(TException).Name);
}
static IEnumerable<FieldReference> Ids(IEnumerable<FieldDefinition> fields) => fields.Select(f => f.Reference);
static FieldSelection AllValues<T>(FieldCatalog<T> catalog, FieldDefinition field)
{
    var rows = catalog.GetAncestors(field.Reference).Reverse()
        .Where(f => f.Kind == FieldKind.Repeated).Select(f => ElementSelector.All(f.Reference));
    return new FieldSelection(field.Reference, rows.ToArray());
}

foreach (bool reflection in new[] { false, true })
{
    var catalog = reflection
        ? ReflectionInspection.CreateFieldCatalog<Run>(new("run")) : Run.CreateFieldCatalog();
    FieldReference Ref(string id) => new(catalog.Id, new(id));
    var measurements = Ref("measurements");
    var area = Ref("area");
    var roots = catalog.GetChildren();
    Check(Ids(roots).SequenceEqual([measurements]));
    var details = catalog.GetChildren(measurements).Single();
    Check(details.Parent == measurements);
    Check(catalog.TryGetField(details.Parent!, out var parent) && parent.Reference == measurements);
    var ancestors = catalog.GetAncestors(area).ToArray();
    Check(Ids(ancestors).SequenceEqual([details.Reference, measurements]));
    Check(!catalog.GetAncestors(measurements).Any());
    Check(catalog.TryGetField(area, out var leaf));
    var breadcrumb = string.Join(" / ", ancestors.Reverse().Append(leaf!)
        .Select(f => f.GetDisplayName(PresentationContext.Current)));
    Console.WriteLine(breadcrumb);

    Check(!catalog.IsRecursive);
    Check(Ids(catalog.GetDescendants()).SequenceEqual(Ids(catalog.EnumerateFields())));
    Check(Ids(catalog.GetDescendants(measurements, 1)).SequenceEqual(Ids(catalog.GetChildren(measurements))));
    Check(!catalog.GetDescendants(measurements, 0).Any());
    Check(!catalog.GetDescendants(area).Any());
    var columns = catalog.GetDescendants(measurements).Where(f => f.Kind == FieldKind.Scalar).ToArray();
    Check(Ids(columns).SequenceEqual([area, Ref("height")]));
    var prepared = catalog.Prepare(columns.Select(f => AllValues(catalog, f)).ToArray());
    var before = new Run([new(42, 11)]);
    var after = new Run([new(43, 11)]);
    Check(prepared.Read(before).Cast<FieldValue.Present>().Select(v => v.Scalar.Value)
        .SequenceEqual(new object[] { 42, 11 }));
    Check(prepared.CompareStructure(before, after).Changes.Single() is Change.Modified
        { Before: InspectionNode.Scalar { Value: 42 }, After: InspectionNode.Scalar { Value: 43 } });

    var stale = Ref("unknown");
    Reject<ArgumentException>(() => catalog.GetAncestors(stale));
    Reject<ArgumentException>(() => catalog.GetDescendants(stale, 0));
    Reject<ArgumentOutOfRangeException>(() => catalog.GetDescendants(measurements, -1));

    var mixed = reflection
        ? ReflectionInspection.CreateFieldCatalog<Batch>(new("batch")) : Batch.CreateFieldCatalog();
    var sample = new FieldReference(mixed.Id, new("sample"));
    var folder = new FieldReference(mixed.Id, new("folder"));
    Check(mixed.IsRecursive);
    Reject<InvalidOperationException>(() => mixed.GetDescendants());
    Reject<InvalidOperationException>(() => mixed.GetDescendants(folder));
    Reject<InvalidOperationException>(() => mixed.GetDescendants(sample));
    Check(mixed.GetDescendants(sample, 3).Count() == 4);
    var branch = mixed.GetDescendants(folder, 2).ToArray();
    Check(branch.Length == 3);
    Check(Ids(branch).SequenceEqual(Ids(mixed.EnumerateFields(3)
        .Where(f => mixed.GetAncestors(f.Reference).Any(a => a.Reference == folder)))));
    Check(mixed.GetAncestors(branch.Single(f => f.Kind == FieldKind.Group).Reference).Count() == 2);
    Console.WriteLine($"{(reflection ? "Reflection" : "Generated")} OK");
}

[GenerateFieldCatalog("run")]
public sealed partial record Run([property: FieldId("measurements")] IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: FieldId("area")] int Area, [property: FieldId("height")] int Height);

[GenerateFieldCatalog("batch")]
public sealed partial record Batch([property: FieldId("sample")] Run Sample, [property: FieldId("folder")] Folder Files);
public sealed record Folder(string Name, IReadOnlyList<Folder> Children);
