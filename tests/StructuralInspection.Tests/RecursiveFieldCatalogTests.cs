using System.Text.Json;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("shipment")]
public sealed partial record RecursiveShipment(
    [property: FieldId("batch")] string Label, ShipmentInfo Details, RecursiveTreeItem Root);

public sealed record ShipmentInfo(string City);

[GenerateFieldCatalog("quote")]
public sealed partial record RecursiveQuote(int Price, QuoteLink? Next);

public sealed record QuoteLink(RecursiveQuote? Target);

[GenerateFieldCatalog("folders")]
public sealed partial record RecursiveFolder(int Size, IReadOnlyDictionary<string, RecursiveFolder> Folders);

[GenerateFieldCatalog("links")]
public sealed partial record RecursiveLink(int Value, RecursiveLink? Next);

[GenerateFieldCatalog("pinned")]
public sealed partial record ReusedAbsoluteId([property: FieldId("total")] int Total, ReusedAbsoluteId? Next);

[GenerateFieldCatalog("collision")]
public sealed partial record RecursiveIdCollision(
    [property: FieldId("auto:m:Root/m:Children/e/m:Children/e/m:Value")] int Alias, RecursiveTreeItem Root);

public sealed class RecursiveFieldCatalogTests
{
    private static FieldCatalog<RecursiveTreeItem> Tree(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<RecursiveTreeItem>(new("tree"))
        : RecursiveTreeItem.CreateFieldCatalog();

    private static FieldReference Item(string id) => new(new("tree"), new(id));

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, 40)]
    [InlineData(true, 40)]
    public void User_can_expand_one_branch_and_restore_a_keyed_selection_on_the_other_engine(bool reflection, int depth)
    {
        var catalog = Tree(reflection);
        FieldReference? parent = null;
        var scopes = new List<ElementSelector>();
        string path = "auto:";
        for (int level = 1; level <= depth; level++)
        {
            var children = Assert.Single(catalog.GetChildren(parent), f => f.Kind == FieldKind.Repeated);
            Assert.Equal(Item(path + "m:Children"), children.Reference);
            Assert.Equal(parent, children.Parent);
            Assert.Equal(typeof(int), children.Repetition!.KeyType);
            scopes.Add(ElementSelector.ByKey(children.Reference, level));
            var row = Assert.Single(catalog.GetChildren(children.Reference));
            Assert.Equal(children.Reference, row.Parent);
            Assert.Equal(FieldKind.Group, row.Kind);
            path += "m:Children/e/";
            parent = row.Reference;
        }
        var amount = Item(path + "m:Value");
        Assert.True(catalog.TryGetField(amount, out var value));
        Assert.Equal(parent, value.Parent);
        Assert.Empty(catalog.GetChildren(amount));
        var unknown = Item(path + "m:Missing");
        Assert.False(catalog.TryGetField(unknown, out _));
        Assert.Throws<ArgumentException>(() => catalog.GetChildren(unknown).ToArray());
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(amount, scopes.AsEnumerable().Reverse().ToArray())));

        var plan = catalog.Prepare(new FieldSelection(amount, scopes.ToArray()));
        var json = JsonSerializer.Serialize(plan.Export());
        var other = Tree(!reflection);
        var restored = other.Restore(JsonSerializer.Deserialize<FieldSelectionSnapshot>(json)!);
        Assert.Equal(json, JsonSerializer.Serialize(restored.Export()));

        RecursiveTreeItem Chain(int quantity)
        {
            var node = new RecursiveTreeItem(depth, quantity, []);
            for (int id = depth - 1; id >= 0; id--)
                node = new(id, 0, [new(-1, 99, []), node]);
            return node;
        }

        var before = Chain(40);
        var after = Chain(42);
        Assert.Equal(40, Assert.IsType<FieldValue.Present>(Assert.Single(plan.Read(before))).Scalar.Value);
        Assert.IsType<FieldValue.Missing>(Assert.Single(restored.Read(new(0, 0, []))));
        var change = Assert.IsType<Change.Modified>(Assert.Single(restored.CompareStructure(before, after).Changes));
        Assert.Equal(42, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        Assert.Equal(Enumerable.Range(1, depth), change.Path.OfType<PathSegment.Key>().Select(k => (int)k.Value!));
        Assert.True(other.TryGetField(change, out var definition));
        Assert.Equal(amount, definition.Reference);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_cycle_fails_when_reached_and_does_not_prevent_selecting_a_sibling(bool reflection)
    {
        var catalog = Tree(reflection);
        PreparedFieldSelection<RecursiveTreeItem> Child(int id) => catalog.Prepare(new FieldSelection(
            Item("auto:m:Children/e/m:Value"), ElementSelector.ByKey(Item("auto:m:Children"), id)));
        var children = new List<RecursiveTreeItem>();
        var input = new RecursiveTreeItem(1, 0, children);
        children.Add(input);
        children.Add(new(2, 42, []));
        Assert.Equal(42, Assert.IsType<FieldValue.Present>(Assert.Single(Child(2).Read(input))).Scalar.Value);
        var error = Assert.Throws<InvalidOperationException>(() => Child(1).Read(input).ToArray());
        Assert.Equal("Cycle in inspection input.", error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mutual_recursion_preserves_null_and_the_sibling_object_keeps_its_own_fields(bool reflection)
    {
        var quote = reflection ? ReflectionInspection.CreateFieldCatalog<RecursiveQuote>(new("quote"))
            : RecursiveQuote.CreateFieldCatalog();
        var price = new FieldReference(quote.Id, new("auto:m:Next/m:Target/m:Next/m:Target/m:Price"));
        var selection = quote.Prepare(new FieldSelection(price));
        Assert.IsType<FieldValue.NullAncestor>(Assert.Single(selection.Read(new(0, new(null)))));
        var input = new RecursiveQuote(0, new(new(1, new(new(42, null)))));
        Assert.Equal(42, Assert.IsType<FieldValue.Present>(Assert.Single(selection.Read(input))).Scalar.Value);

        var shipment = reflection ? ReflectionInspection.CreateFieldCatalog<RecursiveShipment>(new("shipment"))
            : RecursiveShipment.CreateFieldCatalog();
        var label = new FieldReference(shipment.Id, new("batch"));
        var city = new FieldReference(shipment.Id, new("auto:m:Details/m:City"));
        Assert.True(shipment.TryGetField(label, out _));
        Assert.False(shipment.TryGetField(new(shipment.Id, new("auto:m:Label")), out _));
        Assert.Equal(city, Assert.Single(shipment.GetChildren(new(shipment.Id, new("auto:m:Details")))).Reference);
        var info = shipment.Prepare(new FieldSelection(label), new FieldSelection(city));
        Assert.Equal(new[] { "lot-1", "Tokyo" }, info.Read(new("lot-1", new("Tokyo"), new(1, 0, [])))
            .Select(item => Assert.IsType<string>(Assert.IsType<FieldValue.Present>(item).Scalar.Value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Recursive_map_key_and_value_paths_are_distinct(bool reflection)
    {
        var folders = reflection ? ReflectionInspection.CreateFieldCatalog<RecursiveFolder>(new("folders"))
            : RecursiveFolder.CreateFieldCatalog();
        FieldReference Field(string path) => new(folders.Id, new("auto:" + path));
        var outer = Field("m:Folders");
        var inner = Field("m:Folders/e/m:Folders");
        var key = Field("m:Folders/e/m:Folders/k");
        var size = Field("m:Folders/e/m:Folders/e/m:Size");
        var children = folders.GetChildren(inner).ToArray();
        Assert.Equal(key, children[0].Reference);
        Assert.Equal(typeof(string), children[0].ValueType);
        Assert.Equal(FieldKind.Group, children[1].Kind);
        Assert.False(folders.TryGetField(Field("m:Folders/k/m:Size"), out _));

        var selectors = new[] { ElementSelector.ByKey(outer, "a"), ElementSelector.ByKey(inner, "b") };
        var selection = folders.Prepare(new FieldSelection(key, selectors), new FieldSelection(size, selectors));
        var leaf = new RecursiveFolder(42, new Dictionary<string, RecursiveFolder>());
        var middle = new RecursiveFolder(0, new Dictionary<string, RecursiveFolder> { ["b"] = leaf });
        var root = new RecursiveFolder(0, new Dictionary<string, RecursiveFolder> { ["a"] = middle });
        Assert.Collection(selection.Read(root),
            item => Assert.Equal("b", Assert.IsType<FieldValue.Present>(item).Scalar.Value),
            item => Assert.Equal(42, Assert.IsType<FieldValue.Present>(item).Scalar.Value));
    }

    private sealed class NestedMap : Dictionary<string, NestedMap> { }

    [Fact]
    public void Recursive_map_can_select_keys_without_expanding_an_unrequested_value()
    {
        var catalog = ReflectionInspection.CreateFieldCatalog<NestedMap>(new("nested"));
        FieldReference Field(string path) => new(catalog.Id, new("auto:" + path));
        Assert.True(catalog.IsRecursive);
        var selection = catalog.Prepare(new FieldSelection(Field("e/k"),
            ElementSelector.ByKey(Field(""), "outer"), ElementSelector.All(Field("e"))));
        var input = new NestedMap { ["outer"] = new() { ["inner"] = new() } };
        Assert.Equal("inner", Assert.IsType<FieldValue.Present>(Assert.Single(selection.Read(input))).Scalar.Value);
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(Field("unknown"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Enumeration_is_lazy_has_no_schema_depth_limit_and_propagates_through_composition(bool reflection)
    {
        var catalog = Tree(reflection);
        Assert.Throws<InvalidOperationException>(() => catalog.GetDescendants());
        Assert.Throws<ArgumentOutOfRangeException>(() => catalog.GetDescendants(maxDepth: -1));
        Assert.Empty(catalog.GetDescendants(maxDepth: 0));
        Assert.Equal(catalog.GetChildren().Select(f => f.Reference),
            catalog.GetDescendants(maxDepth: 1).Select(f => f.Reference));
        Assert.Equal(4, catalog.GetDescendants(maxDepth: 2).Count());
        var stream = catalog.GetDescendants(maxDepth: int.MaxValue);
        Assert.Equal(3, stream.Take(3).Count());
        var deep = Item("auto:" + string.Concat(Enumerable.Repeat("m:Children/e/", 300)) + "m:Value");
        Assert.True(catalog.TryGetField(deep, out _));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(deep)));
        var tooDeep = Item("auto:" + string.Concat(Enumerable.Repeat("m:Children/e/", 127)) + "m:Children");
        Assert.True(catalog.TryGetField(tooDeep, out _));
        Assert.Throws<ArgumentException>(() => catalog.Extend(tooDeep, CatalogOrder.CreateFieldCatalog(),
            (RecursiveTreeItem row) => new CatalogOrder(row.Value)));
        var mapped = catalog.MapSource<RecursiveShipment>(s => s.Root);
        Assert.True(mapped.IsRecursive);
        var joined = CatalogOrder.CreateFieldCatalog().Extend(catalog, order => new RecursiveTreeItem(0, order.Amount, []));
        Assert.True(joined.IsRecursive);
        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants());
        Assert.Equal(7, joined.GetDescendants(maxDepth: 2).Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Metadata_can_extend_beyond_the_input_limit_but_an_unusable_selection_cannot_be_restored(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<RecursiveLink>(new("links"))
            : RecursiveLink.CreateFieldCatalog();
        FieldReference ValueAt(int level) => new(catalog.Id,
            new("auto:" + string.Concat(Enumerable.Repeat("m:Next/", level - 1)) + "m:Value"));
        var last = ValueAt(256);
        var beyond = ValueAt(257);
        Assert.True(catalog.TryGetField(beyond, out _));
        var input = new RecursiveLink(42, null);
        for (int i = 1; i < 256; i++) input = new(0, input);
        var selection = catalog.Prepare(new FieldSelection(last));
        Assert.Equal(42, Assert.IsType<FieldValue.Present>(Assert.Single(selection.Read(input))).Scalar.Value);
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(beyond)));
        var invalid = new FieldSelectionSnapshot(selection.Export().Version,
            [new(last, []), new(beyond, []), new(ValueAt(512), [])]);
        var error = Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(invalid));
        Assert.Equal(new int?[] { 1, 2 }, error.Errors.Select(e => e.SelectionIndex));
    }

    [Fact]
    public void Absolute_id_cannot_shadow_an_automatic_path_several_steps_inside_a_cycle()
    {
        Assert.Throws<ArgumentException>(() => RecursiveIdCollision.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.CreateFieldCatalog<RecursiveIdCollision>(new("collision")));
    }

    [Fact]
    public void Absolute_ids_that_would_repeat_in_a_cycle_are_rejected_at_definition_time()
    {
        Assert.Throws<ArgumentException>(() => ReusedAbsoluteId.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.CreateFieldCatalog<ReusedAbsoluteId>(new("pinned")));
    }
}
