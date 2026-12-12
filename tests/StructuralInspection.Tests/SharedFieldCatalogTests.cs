using Xunit;

namespace StructuralInspection.Tests;

public sealed record SharedPair<T>(T? Left, T Right) where T : class;
public sealed record SharedBlock<T>(SharedPair<T>? Left, SharedPair<T> Right) where T : class;
public sealed record SharedLeaf(IReadOnlyList<SharedReading> Rows);
public sealed record SharedReading([property: InspectionKey] int Id, int Value);

// Four blocks of two binary levels give 256 independent occurrences of Rows.
[GenerateFieldCatalog("shared")]
public sealed partial record SharedTree(SharedBlock<SharedBlock<SharedBlock<SharedBlock<SharedLeaf>>>> Root);

public sealed record SharedPinned([property: FieldId("fixed")] int Value);

[GenerateFieldCatalog("duplicate")]
public sealed partial record SharedDuplicate(SharedTree Tree, SharedPair<SharedPinned> Twins);

[GenerateFieldCatalog("collision")]
public sealed partial record SharedCollision(SharedTree Tree,
    [property: FieldId("auto:m:Tree/m:Root" + SharedFieldCatalogTests.LastRows + "/e/m:Value")] int Alias);

[GenerateFieldCatalog("maps")]
public sealed partial record SharedMaps(SharedTree Tree,
    [property: FieldId("prices")] IReadOnlyDictionary<string, int> Prices);

[GenerateFieldCatalog("bad-map")]
public sealed partial record SharedMapCollision(SharedTree Tree,
    IReadOnlyDictionary<string, int> Prices, [property: FieldId("auto:m:Prices/k")] int Total);

public sealed class SharedFieldCatalogTests
{
    private const string FourRights = "/m:Right/m:Right/m:Right/m:Right";
    internal const string LastRows = FourRights + FourRights + "/m:Rows";
    private static FieldReference Field(string id) => new(new("shared"), new(id));
    private static readonly FieldReference Rows = Field("auto:m:Root" + LastRows);
    private static readonly FieldReference Value = Field(Rows.FieldId.Value + "/e/m:Value");

    private static FieldCatalog<SharedTree> Catalog(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<SharedTree>(new("shared")) : SharedTree.CreateFieldCatalog();

    private static SharedTree Input(int value)
    {
        // Only the rightmost path exists in these inputs.
        static SharedBlock<T> Block<T>(T right) where T : class => new(null, new(null, right));
        return new(Block(Block(Block(Block(new SharedLeaf([new(1, 0), new(7, value)]))))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_occurrence_has_its_own_reference_parent_and_position(bool reflection)
    {
        var catalog = Catalog(reflection);
        Assert.False(catalog.IsRecursive);
        using var fields = catalog.GetDescendants().GetEnumerator();
        void Check(string path, FieldReference? parent, FieldKind kind)
        {
            Assert.True(fields.MoveNext());
            var field = fields.Current;
            Assert.Equal(Field(path), field.Reference);
            Assert.Equal(parent, field.Parent);
            Assert.Equal(kind, field.Kind);
            Assert.True(catalog.TryGetField(field.Reference, out var byId));
            Assert.Equal(parent, byId.Parent);
        }

        void Branch(string path, FieldReference? parent, int levels)
        {
            Check(path, parent, FieldKind.Group);
            if (levels > 0)
            {
                Branch(path + "/m:Left", Field(path), levels - 1);
                Branch(path + "/m:Right", Field(path), levels - 1);
                return;
            }
            var rows = path + "/m:Rows";
            Check(rows, Field(path), FieldKind.Repeated);
            Check(rows + "/e", Field(rows), FieldKind.Group);
            Check(rows + "/e/m:Id", Field(rows + "/e"), FieldKind.Scalar);
            Check(rows + "/e/m:Value", Field(rows + "/e"), FieldKind.Scalar);
        }

        Branch("auto:m:Root", null, 8);
        Assert.False(fields.MoveNext());
        Assert.Equal(1535, catalog.GetDescendants().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Last_field_round_trips_across_backends_and_resolves_from_changes_and_rows(bool reflection)
    {
        var source = Catalog(!reflection);
        var saved = source.Prepare(new FieldSelection(Value, ElementSelector.ByKey(Rows, 7))).Export();
        var catalog = Catalog(reflection);
        var branch = Assert.Single(catalog.GetChildren());
        for (int depth = 0; depth < 8; depth++)
            branch = catalog.GetChildren(branch.Reference).Last();
        Assert.Equal(Rows, Assert.Single(catalog.GetChildren(branch.Reference)).Reference);
        var element = Assert.Single(catalog.GetChildren(Rows));
        Assert.Equal(Value, catalog.GetChildren(element.Reference).Last().Reference);
        Assert.True(catalog.TryGetField(Value, out var definition));
        Assert.Equal(typeof(int), definition.ValueType);
        var sibling = Field(Rows.FieldId.Value.Replace("/m:Right/m:Rows", "/m:Left/m:Rows", StringComparison.Ordinal));
        Assert.True(catalog.TryGetField(sibling, out _));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(Value, ElementSelector.All(sibling))));
        var selected = catalog.Restore(saved);
        var present = Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(Input(10))));
        Assert.Equal(10, present.Scalar.Value);
        var comparison = selected.CompareStructure(Input(10), Input(12));
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(present.Path, change.Path);
        Assert.True(catalog.TryGetField(change, out var changed));
        Assert.Equal(Value, changed.Reference);
        Assert.False(source.TryGetField(change, out _));
        var row = Assert.Single(comparison.Project().EnumerateRows(), r => r.After?.DirectChange == change);
        Assert.True(catalog.TryGetField(row.After!, out var projected));
        Assert.Equal(Value, projected.Reference);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Extensions_and_formatted_filter_use_the_exact_repeat_occurrence(bool reflection)
    {
        var original = Catalog(reflection);
        var summary = FieldCatalog<SharedTree>.Define(new("summary"), f => f.Field(new("value"), _ => 1));
        var doubled = FieldCatalog<SharedReading>.Define(new("double"), f => f.Field(new("value"), x => x.Value * 2));
        var catalog = original.Extend(summary, tree => tree)
            .Extend(Rows, doubled, (SharedReading row) => row);
        var extra = new FieldReference(doubled.Id, new("value"));
        Assert.False(original.TryGetField(extra, out _));
        Assert.True(catalog.TryGetField(extra, out var definition));
        Assert.Equal(Field(Rows.FieldId.Value + "/e"), definition.Parent);
        Assert.Equal(new[] { Field("auto:m:Root"), new FieldReference(summary.Id, new("value")) },
            catalog.GetChildren().Select(f => f.Reference));
        Assert.Equal(new[] { Field(Rows.FieldId.Value + "/e/m:Id"), Value, extra },
            catalog.GetChildren(definition.Parent).Select(f => f.Reference));
        Assert.Empty(catalog.GetChildren(extra));
        Assert.Equal(new[] { Value, extra, new FieldReference(summary.Id, new("value")) },
            catalog.GetDescendants().TakeLast(3).Select(f => f.Reference));
        var display = catalog.CreatePresentation(FieldFormat.For<int>(Value, (x, _) => $"v{x}"));
        var match = ElementSelector.WhereDisplayValue(Rows, Value, PresentationContext.Current, s => s == "v10", display);
        var selected = catalog.Prepare(new FieldSelection(new(summary.Id, new("value"))), new FieldSelection(extra, match));
        Assert.Equal(new[] { 1, 20 }, selected.Read(Input(10)).Select(v =>
            Assert.IsType<int>(Assert.IsType<FieldValue.Present>(v).Scalar.Value)));
        var change = Assert.IsType<Change.Modified>(Assert.Single(selected.CompareStructure(Input(10), Input(12)).Changes));
        Assert.Equal(24, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        Assert.True(catalog.TryGetField(change, out var field));
        Assert.Equal(extra, field.Reference);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pinned_map_has_separate_key_and_value_and_no_alias(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<SharedMaps>(new("maps"))
            : SharedMaps.CreateFieldCatalog();
        var scope = new FieldReference(catalog.Id, new("prices"));
        Assert.False(catalog.TryGetField(new FieldReference(catalog.Id, new("auto:m:Prices")), out _));
        var key = new FieldReference(catalog.Id, new("auto:m:Prices/k"));
        var value = new FieldReference(catalog.Id, new("auto:m:Prices/e"));
        Assert.True(catalog.TryGetField(key, out var keyField));
        Assert.Equal(scope, keyField.Parent);
        Assert.True(catalog.TryGetField(value, out var valueField));
        Assert.Equal(scope, valueField.Parent);
        Assert.Equal(new[] { key, value }, catalog.GetChildren(scope).Select(f => f.Reference));
        var selector = ElementSelector.ByKey(scope, "A");
        var view = catalog.Prepare(new FieldSelection(key, selector), new FieldSelection(value, selector));
        var input = new SharedMaps(Input(1), new Dictionary<string, int> { ["A"] = 2 });
        var keys = catalog.Prepare(new FieldSelection(key, selector)).Inspect(input);
        var values = catalog.Prepare(new FieldSelection(value, selector)).Inspect(input);
        var change = keys.CompareStructure(values);
        Assert.False(catalog.TryGetField(Assert.Single(change.Changes), out _));
        var projection = change.Project();
        Assert.True(catalog.TryGetField(projection.Before!.EnumerateRows().Last().Node, out var left));
        Assert.True(catalog.TryGetField(projection.After!.EnumerateRows().Last().Node, out var right));
        Assert.Equal(key, left.Reference);
        Assert.Equal(value, right.Reference);
        Assert.Equal(new object[] { "A", 2 }, view.Read(input).Select(v =>
            Assert.IsType<FieldValue.Present>(v).Scalar.Value));
    }

    [Fact]
    public void Shared_template_keeps_origins_and_inputs_private_to_each_catalog()
    {
        var first = SharedTree.CreateFieldCatalog();
        var second = SharedTree.CreateFieldCatalog();
        Assert.True(first.SharesDefinitionsWith(second));
        var selection = new FieldSelection(Value, ElementSelector.ByKey(Rows, 7));
        var a = first.Prepare(selection);
        var b = second.Prepare(selection);
        var change = Assert.Single(a.CompareStructure(Input(2), Input(3)).Changes);
        Assert.True(first.TryGetField(change, out _));
        Assert.False(second.TryGetField(change, out _));
        var mixed = Assert.Single(a.Inspect(Input(1)).CompareStructure(b.Inspect(Input(2))).Changes);
        Assert.False(first.TryGetField(mixed, out _));
        Assert.False(second.TryGetField(mixed, out _));
    }

    [Fact]
    public void Variant_policy_is_shared_across_preparations_but_values_are_not()
    {
        var catalog = Catalog(false).WithVariant<int, long>(Value, x => (true, x))
            .WithVariantComparer(Value, EqualityComparer<long>.Default, EqualityComparer<int>.Default)
            .MapSource<int>(Input);
        var selection = new FieldSelection(Value, ElementSelector.ByKey(Rows, 7));
        var a = catalog.Prepare(selection);
        var b = catalog.Restore(a.Export());
        Assert.False(a.Inspect(1).CompareStructure(b.Inspect(1)).HasChanges);
        var change = Assert.Single(a.Inspect(1).CompareStructure(b.Inspect(2)).Changes);
        Assert.True(catalog.TryGetField(change, out var origin));
        Assert.Equal(Value, origin.Reference);
        Assert.Equal(typeof(long), catalog.GetChildren(Field(Rows.FieldId.Value + "/e")).Last().BasicType);
        Assert.Throws<ArgumentException>(() => catalog.WithComparer(Value, EqualityComparer<int>.Default));
        Assert.True(catalog.TryGetField(Value, out var field));
        Assert.Equal(typeof(long), field.BasicType);
    }

    [Fact]
    public void Reused_explicit_id_and_collision_with_deep_automatic_id_fail_during_creation()
    {
        Assert.Throws<ArgumentException>(() => SharedMapCollision.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => SharedDuplicate.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.CreateFieldCatalog<SharedDuplicate>(new("duplicate")));
        Assert.Throws<ArgumentException>(() => SharedCollision.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.CreateFieldCatalog<SharedCollision>(new("collision")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Children_follow_the_definition_tree_and_reject_stale_parents(bool large)
    {
        var catalog = large ? Catalog(false) : FieldCatalog<SharedTree>.Define(new("small"),
            f => f.Group(new("root"), t => t.Root,
                group => group.Field(new("value"), _ => 0)));
        Assert.False(catalog.IsRecursive);
        Assert.Empty(catalog.GetDescendants(maxDepth: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = catalog.GetDescendants(maxDepth: -1); });
        Assert.Equal(catalog.GetChildren().Select(f => f.Reference),
            catalog.GetDescendants(maxDepth: 1).Select(f => f.Reference));
        var fields = catalog.GetDescendants().ToArray();
        var all = fields.ToLookup(f => f.Parent);
        foreach (var siblings in all)
            Assert.Equal(siblings.Select(f => f.Reference), catalog.GetChildren(siblings.Key).Select(f => f.Reference));
        Assert.Empty(catalog.GetChildren(fields[^1].Reference));
        Assert.Throws<ArgumentException>(() => catalog.GetChildren(new(catalog.Id, new("unknown"))));
        Assert.Throws<ArgumentException>(() => catalog.GetChildren(new(new("foreign"), fields[0].Reference.FieldId)));
    }

    [Fact]
    public void Wide_dynamic_tree_preserves_ordinal_order_and_pinned_ids()
    {
        int reads = 0;
        var catalog = FieldCatalog<int>.Define(new("wide"), fields =>
        {
            for (int i = 63; i >= 0; i--)
            {
                int offset = i;
                fields.Field(new($"f{i:D2}"), input => { reads++; return input + offset; });
            }
        });
        var definitions = catalog.GetDescendants().ToArray();
        Assert.Equal(64, definitions.Length);
        for (int i = 0; i < 64; i++)
            Assert.Equal($"f{i:D2}", definitions[i].Reference.FieldId.Value);
        Assert.Equal(definitions.Select(f => f.Reference), catalog.GetChildren().Select(f => f.Reference));
        var selected = catalog.Prepare(new FieldSelection(definitions[53].Reference));
        Assert.Equal(0, reads);
        Assert.Equal(60, Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(7))).Scalar.Value);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Shared_subtrees_beyond_int32_are_navigable_without_expanding_reserved_member_names()
    {
        var node = new CatalogShape(typeof(int), CatalogKind.Scalar);
        for (int i = 0; i < 30; i++)
        {
            var previous = node;
            Func<CatalogShape> resolve = () => previous;
            node = new(typeof(object), CatalogKind.Object,
                [new(new("catalog:left"), resolve), new(new("catalog:right"), resolve)]);
        }
        // Each root member alone has 2^31 - 1 descendants including itself.
        var root = new CatalogShape(typeof(object), CatalogKind.Object,
            [new(new("Extra"), () => node), new(new("Root"), () => node)]);
        var graph = new SharedCatalogGraph(new("test"), root);
        Assert.False(graph.IsRecursive);
        var path = "auto:m:Root" + string.Concat(Enumerable.Repeat("/m:catalog%3Aright", 30));
        var last = Assert.IsType<FieldDefinition>(graph.Find(new(new("test"), new(path))));
        Assert.Equal(path, last.Reference.FieldId.Value);
        Assert.Equal(typeof(int), last.ValueType);
        var current = graph.Children(null).Last();
        for (int depth = 0; depth < 30; depth++)
        {
            var children = graph.Children(current.Reference).ToArray();
            Assert.Equal(2, children.Length);
            current = children[1];
        }
        Assert.Equal(last.Reference, current.Reference);
        Assert.Empty(graph.Children(current.Reference));
        var subset = graph.Select([last.Reference]);
        var plan = new CatalogPlan<object>(subset, _ => throw new InvalidOperationException(), finiteDefinition: true);
        Assert.Single(plan.Fields);
        Assert.Equal(31, plan.Groups.Count);
    }
}
