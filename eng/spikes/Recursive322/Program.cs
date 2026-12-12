using System.Text.Json;
using StructuralInspection;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
static FieldReference Item(string id) => new(new("parts"), new(id));
static Part Tree(int amount, int hidden = 100) =>
    new(1, 0, [new(2, 0, [new(7, amount, [new(8, hidden, [])])])]);

var assembly = Item("auto:m:Children");
var group = Item("auto:m:Children/e");
var components = Item("auto:m:Children/e/m:Children");
var quantity = Item("auto:m:Children/e/m:Children/e/m:Quantity");
var deeper = Item("auto:m:Children/e/m:Children/e/m:Children");
var request = new FieldSelection(quantity, ElementSelector.ByKey(assembly, 2), ElementSelector.ByKey(components, 7));

Reject<NotSupportedException>(() => Part.CreateFieldCatalog());
Reject<NotSupportedException>(() => ReflectionInspection.CreateFieldCatalog<Part>(new("parts")));
Check(Tree(40).CompareStructure(Tree(40, 200)).HasChanges, "direct comparison must include deeper levels");
Console.WriteLine($".NET {Environment.Version} default rejects recursive catalog, direct comparison sees deeper changes");

foreach (var reflection in new[] { false, true })
{
    FieldCatalog<Part> Catalog(int levels) => FiniteCatalog.Create<Part, Part>("parts", levels, reflection);
    var catalog = Catalog(3);
    Check(catalog.Fields.Count == 10 && catalog.GetChildren().Count() == 3, "field count");
    Check(catalog.GetChildren(assembly).Single().Reference == group, "group");
    Check(catalog.GetChildren(group).Any(child => child.Reference == components), "parent");
    Check(!catalog.TryGetField(deeper, out _), "beyond cap");
    Reject<ArgumentException>(() => catalog.GetChildren(deeper));
    Check(catalog.TryGetField(quantity, out var definition) && definition.ValueType == typeof(int), "leaf type");
    var selection = catalog.Prepare(request);
    var before = Tree(40);
    var after = Tree(42);
    Check(selection.Read(before).Single() is FieldValue.Present { Scalar.Value: 40 }, "quantity");
    Check(selection.Read(new Part(1, 0, [])).Single() is FieldValue.Missing, "missing");
    Check(!selection.CompareStructure(before, Tree(40, 200)).HasChanges, "hidden depth");
    var saved = JsonSerializer.Serialize(selection.Export());
    var snapshot = JsonSerializer.Deserialize<FieldSelectionSnapshot>(saved)!;
    Reject<FieldSelectionRestoreException>(() => Catalog(2).Restore(snapshot));
    var alternate = FiniteCatalog.Create<Part, Part>("parts", 12, !reflection);
    Check(alternate.Fields.Count == 46, "sparse count");
    Check(alternate.Fields.Select(f => f.Reference).Distinct().Count() == 46, "sparse ids");
    var restored = alternate.Restore(snapshot);
    Check(JsonSerializer.Serialize(restored.Export()) == saved, "stable snapshot");
    var change = restored.CompareStructure(before, after).Changes.Single();
    Check(change is Change.Modified { Before: InspectionNode.Scalar { Value: 40 }, After: InspectionNode.Scalar { Value: 42 } }
        && alternate.TryGetField(change, out var field) && field.Reference == quantity, "change");
    var circle = new List<Part>();
    var root = new Part(1, 0, circle);
    circle.Add(new(2, 40, [new(7, 10, [])]));
    circle.Add(root);
    Check(selection.Read(root).Single() is FieldValue.Present { Scalar.Value: 10 }, "unselected cycle");
    Reject<InvalidOperationException>(() => catalog.Prepare(new FieldSelection(Item("auto:m:Children/e/m:Quantity"),
        ElementSelector.ByKey(assembly, 1))).Read(root).ToArray());
    Reject<ArgumentOutOfRangeException>(() => Catalog(0));
    Check(Catalog(128).Fields.Count == 510, "128 levels");
    Reject<NotSupportedException>(() => Catalog(129));
    Check(FiniteCatalog.Create<Pinned, Pinned>("pin", 1, reflection).Fields.Single().Reference.FieldId.Value == "quantity",
        "absolute id");
    Reject<ArgumentException>(() => FiniteCatalog.Create<Pinned, Pinned>("pin", 2, reflection));
    Reject<NotSupportedException>(() => FiniteCatalog.Create<Part, Pinned>("parts", 3, reflection));

    var delivery = FiniteCatalog.Create<Delivery, Part>("delivery", 1, reflection);
    Check(delivery.TryGetField(new(new("delivery"), new("batch")), out _), "pinned sibling");
    Check(delivery.TryGetField(new(new("delivery"), new("auto:m:Context/m:Address/m:City")), out _), "deep sibling");
    Check(!delivery.TryGetField(new(new("delivery"), new("auto:m:Unit/m:Children")), out _), "only Part limited");

    FieldCatalog<Branch> Branches(int levels) => FiniteCatalog.Create<Branch, Branch>("branch", levels, reflection);
    _ = Branches(12);
    foreach (int level in new[] { 10, 15, 21, 26 })
    {
        long start = GC.GetAllocatedBytesForCurrentThread();
        var bounded = Branches(level);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Check(bounded.Fields.Count == (1 << (level + 1)) - 3, "closed form count");
        Console.WriteLine($"levels={level} fields={bounded.Fields.Count} allocated_B={allocated}");
    }
    var binary = Branches(21);
    Check(binary.Fields.Count == 4194301 && binary.GetChildren().Count() == 3, "binary shape");
    var path = new FieldReference(new("branch"), new("auto:" + string.Concat(Enumerable.Repeat("m:Left/", 20)) + "m:Value"));
    Check(binary.Fields[20].Reference == path, "binary index");
    var leaf = binary.Prepare(new FieldSelection(path));
    var branch = new Branch(42, null, null);
    for (int i = 0; i < 20; i++) branch = new(0, branch, null);
    Check(leaf.Read(branch).Single() is FieldValue.Present { Scalar.Value: 42 }, "binary value");
    Check(leaf.Read(new(0, null, null)).Single() is FieldValue.NullAncestor, "null path");
    Reject<NotSupportedException>(() => Branches(31));
    Console.WriteLine($"{(reflection ? "Reflection" : "Generated")} parts 3→12 levels 40→42, binary 21 levels {binary.Fields.Count} fields, OK");
}

[GenerateInspection, GenerateFieldCatalog("parts")]
public sealed partial record Part([property: InspectionKey] int Id, int Quantity, IReadOnlyList<Part> Children);
[GenerateFieldCatalog("pin")]
public sealed partial record Pinned([property: FieldId("quantity")] int Count, Pinned? Parent);
[GenerateFieldCatalog("branch")]
public sealed partial record Branch(int Value, Branch? Left, Branch? Right);
[GenerateFieldCatalog("delivery")]
public sealed partial record Delivery([property: FieldId("batch")] string Label, Part Unit, DeliveryContext Context);
public sealed record DeliveryContext(Address Address);
public sealed record Address(string City);
