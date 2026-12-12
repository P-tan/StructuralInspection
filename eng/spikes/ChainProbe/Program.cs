using System.Text.Json;
using StructuralInspection;

var catalogId = new CatalogId("chain");
var runs = Model.Fields.Runs;
var peaks = runs.ByKey(3).Peaks;
FieldSelection first = peaks.ByIndex(0).Area;
FieldSelection all = runs.All().Peaks.All().Area;
var generated = Model.CreateFieldCatalog();
var reflected = ReflectionInspection.CreateFieldCatalog<Model>(catalogId);

const string path = "auto:m:R%2F%C2%B5/e/m:Peaks";
Require(first.Reference == Ref(path + "/e/m:Area") && all.Reference == first.Reference, "area identity");
var serialized = JsonSerializer.SerializeToUtf8Bytes(generated.Prepare(first).Export());
var json = System.Text.Encoding.UTF8.GetString(serialized);
var old = json.Replace("\"ElementSelectors\"", "\"Bindings\"");
Require(old != json, "default wire name changed");
try
{
    _ = JsonSerializer.Deserialize<FieldSelectionSnapshot>(old);
    throw new InvalidOperationException("Expected missing ElementSelectors");
}
catch (ArgumentNullException e) when (e.ParamName == "elementSelectors") { }
var resolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver();
resolver.Modifiers.Add(info =>
{
    if (info.Type == typeof(SavedFieldSelection))
        info.Properties.Single(p => p.Name == "ElementSelectors").Name = "Bindings";
});
var legacy = new JsonSerializerOptions { TypeInfoResolver = resolver };
var previous = JsonSerializer.Deserialize<FieldSelectionSnapshot>(old, legacy)!;
Require(JsonSerializer.Serialize(generated.Restore(previous).Export(), legacy) == old, "v1 JSON mapping");
Console.WriteLine("Previous v1 JSON: rejected without mapping, restored with mapping");
var v1 = JsonSerializer.Deserialize<FieldSelectionSnapshot>(serialized)!;
Require(v1.Version == 1 && v1.Selections.Single().ElementSelectors is
    [{ Kind: SavedRepeatKind.ByKey, Key.Payload: "3" } outer,
     { Kind: SavedRepeatKind.ByIndex, Index: 0 } inner] &&
    outer.Scope == Ref("runs") && inner.Scope == Ref(path), "saved scopes");

foreach (var catalog in new[] { generated, reflected })
{
    var before = Input(20);
    var after = Input(25);
    var sample = before.Runs[1].Peaks![0];
    var picked = catalog.Prepare(Model.Fields.Name, Model.Fields.Pump.Name, Model.Fields.Detector.Name,
        first, peaks.ByIndex(0).Binding);
    var restored = catalog.Restore(v1);
    Require(JsonSerializer.SerializeToUtf8Bytes(restored.Export()).SequenceEqual(serialized), "v1 re-export");
    Require(sample.Reads == 0, "metadata, selection and restore must be lazy");

    var comparison = restored.Compare(before, after);
    Require(sample.Reads == 0, "lazy comparison");
    Require(comparison.HasChanges && comparison.Changes.Single() is Change.Modified
        { Before: InspectionNode.Scalar { Value: 20 }, After: InspectionNode.Scalar { Value: 25 } } change &&
        catalog.TryGetField(change, out var field) && field.Reference == first.Reference, "modified area");
    _ = comparison.Project().EnumerateRows().ToArray();
    Require(sample.Reads == 1 && after.Runs[1].Peaks![0].Reads == 1 &&
        before.Runs[0].Peaks![0].Reads == 0 && before.Runs[1].Peaks![1].Reads == 0, "shared, sparse reads");
    Require(Values(picked, before) is ["run", "pump", "detector", 20, "sample"], "same-name fields");
    Require(Model.Fields.Pump.Name.Reference == Ref("auto:m:Pump/m:Name") &&
        Model.Fields.Detector.Name.Reference == Ref("auto:m:Detector/m:Name") &&
        peaks.ByIndex(0).Binding.Reference == Ref("pinned"), "group and pinned identities");
    Require(Values(catalog.Prepare(all), before) is [10, 20, 30], "all runs, all peaks");
    Require(Values(catalog.Prepare(peaks.All().Area), before) is [20, 30], "one run, all peaks");
    Require(Values(catalog.Prepare(runs.All().Peaks.ByIndex(0).Area), before) is [10, 20],
        "all runs, first peak");
    var names = catalog.Prepare(runs.ByKey(3).Info.Name);
    Require(Values(names, before) is ["sample run"], "group under keyed run");
    Require(Values(catalog.Prepare(runs.All().Info.Name), before) is ["blank run", "sample run"], "all grouped names");
    var display = catalog.CreatePresentation(Model.Fields.Runs.Info.Name.Format((n, _) => n?.ToUpperInvariant()));
    var matches = runs.WhereDisplayValue(runs.Info.Name, PresentationContext.Current, n => n == "SAMPLE RUN", display);
    Require(Values(catalog.Prepare(matches.Peaks.All().Area), before) is [20, 30], "group filter and nested peaks");
    var large = peaks.Where(peaks.Area, n => n >= 25);
    var filtered = catalog.Prepare(large.Binding);
    Require(Values(filtered, before) is ["standard"] && Values(filtered, after) is ["sample", "standard"],
        "typed nested predicate");
    Require(restored.Read(before with { Runs = [] }).Single() is FieldValue.Missing, "missing outer key");
    Require(restored.Read(before with { Runs = [new(3, [])] }).Single() is FieldValue.Missing, "missing index");
    Require(restored.Read(before with { Runs = [new(3, null)] }).Single() is FieldValue.NullAncestor,
        "null list");
    Require(catalog.Prepare(Model.Fields.Detector.Name).Read(before with { Detector = null }).Single()
        is FieldValue.NullAncestor, "null group");
    Require(catalog.Prepare(Model.Fields.Detector.Name).Read(before with { Detector = new(null) }).Single()
        is FieldValue.Present { Scalar.Value: null }, "null member");
    Console.WriteLine($"{(catalog == generated ? "Generated" : "Reflection")} passed");
}

FieldReference Ref(string id) => new(catalogId, new(id));
static object?[] Values(PreparedFieldSelection<Model> report, Model input) =>
    report.Read(input).Select(value => ((FieldValue.Present)value).Scalar.Value).ToArray();
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static Model Input(int area) => new("run", new("pump"), new("detector"),
    [new(4, [new(10, "blank")]), new(3, [new(area, "sample"), new(30, "standard")])]);

[GenerateFieldCatalog("chain", TypedFields = true)]
public sealed partial record Model(string Name, Device Pump, Device? Detector,
    [property: InspectionId("R/µ"), FieldId("runs")] IReadOnlyList<Run> Runs);
public sealed record Device(string? Name);
public sealed record Run([property: InspectionKey] int Id, IReadOnlyList<Peak>? Peaks)
{
    public Device Info => new(Id == 3 ? "sample run" : "blank run");
}
public sealed class Peak(int area, string binding)
{
    [InspectionIgnore] public int Reads { get; private set; }
    public int Area { get { Reads++; return area; } }
    [FieldId("pinned")] public string Binding { get; } = binding;
}
