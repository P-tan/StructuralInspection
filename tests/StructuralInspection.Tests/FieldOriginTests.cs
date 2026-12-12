using Xunit;

namespace StructuralInspection.Tests;

public sealed class FieldOriginTests
{
    [Fact]
    public void Changing_from_map_key_to_value_has_two_fields_but_no_single_origin()
    {
        var catalog = InventoryCatalog.CreateFieldCatalog();
        var all = ElementSelector.All(new(catalog.Id, new("auto:m:Prices")));
        var key = new FieldReference(catalog.Id, new("auto:m:Prices/k"));
        var value = new FieldReference(catalog.Id, new("auto:m:Prices/e"));
        var input = new InventoryCatalog(new Dictionary<string, int?> { ["A"] = 1 });
        var keys = catalog.Prepare(new FieldSelection(key, all)).Inspect(input);
        var values = catalog.Prepare(new FieldSelection(value, all)).Inspect(input);
        var comparison = keys.CompareStructure(values);
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Null(Resolve(catalog, change));
        Assert.Null(Resolve(catalog, Assert.Single(values.CompareStructure(keys).Changes)));
        var projection = comparison.Project();
        Assert.Equal(key, Resolve(catalog, projection.Before!.EnumerateRows().Last().Node));
        Assert.Equal(value, Resolve(catalog, projection.After!.EnumerateRows().Last().Node));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resolve_both_roles_at_one_map_path_and_actual_paths_on_each_side(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(new("inventory"))
            : InventoryCatalog.CreateFieldCatalog();
        FieldReference Field(string id) => new(catalog.Id, new("auto:m:Prices" + id));
        var scope = Field("");
        var key = Field("/k");
        var price = Field("/e");
        var keys = new FieldSelection(key, ElementSelector.All(scope));
        var values = new FieldSelection(price, ElementSelector.All(scope));
        var report = catalog.Prepare(keys, values);
        var before = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["A"] = 1, ["B"] = 2 });
        var after = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["a"] = 3, ["C"] = 4 });
        var membership = catalog.Prepare(keys).CompareStructure(before, after);
        Assert.Equal(2, membership.Changes.Count());
        Assert.All(membership.Changes, change => Assert.Equal(key, Resolve(catalog, change)));
        var comparison = report.CompareStructure(before, after);
        Assert.Equal(3, comparison.Changes.Count());
        Assert.All(comparison.Changes, change => Assert.Equal(price, Resolve(catalog, change)));
        Assert.Equal("B", Assert.IsType<PathSegment.Key>(comparison.Changes.OfType<Change.Removed>().Single().Path.LastSegment).Value);
        Assert.Equal("C", Assert.IsType<PathSegment.Key>(comparison.Changes.OfType<Change.Added>().Single().Path.LastSegment).Value);

        var options = ProjectionConfiguration.CreateBuilder();
        options.For<InventoryCatalog>().Member(x => x.Prices).AsEntries();
        var projection = comparison.Project(null, options.Build());
        var left = projection.Before!.EnumerateRows().Select(row => row.Node).ToArray();
        var right = projection.After!.EnumerateRows().Select(row => row.Node).ToArray();
        var oldValue = Assert.Single(left, row => row.DirectChange is Change.Modified);
        var newValue = Assert.Single(right, row => row.DirectChange is Change.Modified);
        Assert.Equal("A", Assert.IsType<PathSegment.Key>(oldValue.Origin.Path.LastSegment).Value);
        Assert.Equal("a", Assert.IsType<PathSegment.Key>(newValue.Origin.Path.LastSegment).Value);
        Assert.Equal(price, Resolve(catalog, oldValue));
        Assert.Equal(price, Resolve(catalog, newValue));
        var entry = Assert.Single(right, row => row.Role == ProjectionRole.MapEntry && row.Origin.Path == newValue.Origin.Path);
        Assert.Null(Resolve(catalog, entry));
        Assert.Equal(key, Resolve(catalog, Assert.Single(entry.Children, child => child.Role == ProjectionRole.MapKey)));
        Assert.Null(Resolve(catalog, Assert.IsType<ProjectedNode>(projection.After)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_sparse_positions_resolve_without_running_unselected_getters(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<SelectionInput>(new("study"))
            : SelectionInput.CreateFieldCatalog();
        FieldReference Field(string id) => new(catalog.Id, new("auto:m:Groups" + id));
        var area = Field("/e/e/m:Area");
        var selected = catalog.Prepare(new FieldSelection(area,
            ElementSelector.ByKey(Field(""), "x"), ElementSelector.ByIndex(Field("/e"), 2)));
        var skipped = new SelectionRow(77);
        var accessed = new SelectionRow(123);
        var input = new SelectionInput(null, new Dictionary<string, IReadOnlyList<SelectionRow>>
            { ["x"] = [skipped, skipped, accessed] });
        var tree = selected.Inspect(input);
        Assert.Equal(0, accessed.Reads);
        var nodes = tree.Project()!.EnumerateRows().Select(item => item.Node).ToArray();
        Assert.Equal(new FieldReference?[] { null, Field(""), Field("/e"), Field("/e/e"), area },
            nodes.Select(row => Resolve(catalog, row)));
        Assert.Equal(2, Assert.IsType<PathSegment.Index>(nodes[^1].Origin.Path.Parent!.LastSegment).Position);
        Assert.Equal(0, skipped.Reads);
        Assert.Equal(1, accessed.Reads);
    }

    [Fact]
    public void Explicit_ids_survive_namespace_mounts_flatten_and_parallel_resolution()
    {
        var orders = CatalogOrder.CreateFieldCatalog();
        var taxes = TaxReport.CreateFieldCatalog();
        var calls = 0;
        var combined = orders.Extend(taxes, order => { calls++; return new TaxReport(order); });
        var amount = new FieldReference(orders.Id, new("amount"));
        var tax = new FieldReference(taxes.Id, new("amount"));
        var report = combined.Prepare(new FieldSelection(amount), new FieldSelection(tax));
        var result = report.CompareStructure(new(10), new(20));
        var changes = result.Changes.ToArray();
        Assert.Equal(2, changes.Length);
        var taxChange = Assert.Single(changes, change => change.Path.Count == 2);
        var baseChange = Assert.Single(changes, change => change.Path.Count == 1);
        Assert.Equal(2, calls);
        Parallel.For(0, 16, _ =>
        {
            Assert.Equal(amount, Resolve(combined, baseChange));
            Assert.Equal(tax, Resolve(combined, taxChange));
        });
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.At(taxChange.Path.Parent!).Flatten(true);
        var projected = result.Project(builder.Build());
        var flattened = Assert.Single(projected.After!.Children, row => row.Origin.Path.Count == 2);
        Assert.Equal(tax, Resolve(combined, flattened));
        Assert.Null(Resolve(orders, flattened));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Element_extension_maps_member_and_reorder_to_distinct_references()
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<FilterRow>().Key(row => row.Id, StringComparer.OrdinalIgnoreCase, "id");
        var rows = new FieldReference(new("report"), new("auto:m:Rows"));
        var tax = new FieldReference(new("tax"), new("amount"));
        var catalog = FilterReport.CreateFieldCatalog(builder.Build())
            .ExtendElement(rows, TaxReport.CreateFieldCatalog(), (FilterRow row) => new TaxReport(new(row.Cost)));
        var report = catalog.Prepare(new FieldSelection(tax, ElementSelector.All(rows)));
        var comparison = report.CompareStructure(new([new("x", 10, "A"), new("y", 20, "B")]),
            new([new("y", 20, "B"), new("x", 30, "a")]));
        Assert.Equal(rows, Resolve(catalog, Assert.Single(comparison.Changes.OfType<Change.Reordered>())));
        Assert.Equal(tax, Resolve(catalog, Assert.Single(comparison.Changes.OfType<Change.Modified>())));
    }

    [Fact]
    public void Same_paths_and_ids_require_the_producing_catalog_but_do_not_affect_equality()
    {
        var first = DynamicRun.CreateFieldCatalog();
        var second = DynamicRun.CreateFieldCatalog();
        var scope = new FieldReference(first.Id, new("Rows"));
        var area = new FieldReference(first.Id, new("Area"));
        var selection = new FieldSelection(area, ElementSelector.All(scope));
        var before = new DynamicRun([new(7, 1)]);
        var after = new DynamicRun([new(7, 2)]);
        var a = first.Prepare(selection);
        var b = second.Prepare(selection);
        var tree = a.Inspect(before);
        var other = b.Inspect(before);
        Assert.Equal(tree, other);
        Assert.Equal(tree.GetHashCode(), other.GetHashCode());
        var comparison = a.CompareStructure(before, after);
        var change = Assert.Single(comparison.Changes);
        var foreign = Assert.Single(b.CompareStructure(before, after).Changes);
        Assert.Equal(change.Path, foreign.Path);
        Assert.Equal(change.Path.GetHashCode(), foreign.Path.GetHashCode());
        Assert.Equal(area, Resolve(first, change));
        Assert.Null(Resolve(first, foreign));
        var row = Assert.Single(tree.Project()!.EnumerateRows(), entry => entry.Node.Origin.Node is InspectionNode.Scalar).Node;
        Assert.Equal(area, Resolve(first, row));
        Assert.Null(Resolve(second, row));

        var mixed = tree.CompareStructure(b.Inspect(after));
        var mixedChange = Assert.Single(mixed.Changes);
        Assert.Null(Resolve(first, mixedChange));
        Assert.Null(Resolve(second, mixedChange));
        var ordinary = ReflectionInspection.CompareStructure(before, after);
        var domainChange = Assert.Single(ordinary.Changes);
        Assert.Equal(change.Path, domainChange.Path);
        Assert.Null(Resolve(first, domainChange));
    }

    [Fact]
    public void Dynamic_volume_resolves_without_recomputing_or_reading_an_unselected_field()
    {
        int calculations = 0;
        var catalog = FieldCatalog<DynamicRow>.Define(new("method"), root =>
            root.Group(new("pump"), x => x, group =>
            {
                group.Field(new("volume"), x => { calculations++; return x.Area * 2; });
                group.Field<int>(new("unused"), _ => throw new InvalidOperationException());
            }));
        var volume = new FieldReference(catalog.Id, new("volume"));
        var selected = catalog.Prepare(new FieldSelection(volume));
        var comparison = selected.CompareStructure(new(7, 5), new(7, 6));
        var change = Assert.Single(comparison.Changes);
        var row = Assert.Single(comparison.Project().EnumerateRows(), r => r.After?.DirectChange is Change.Modified);
        Assert.Equal(volume, Resolve(catalog, row.After!));
        Assert.Equal(volume, Resolve(catalog, change));
        Assert.Equal(2, calculations);
    }

    private static FieldReference? Resolve<T>(FieldCatalog<T> catalog, ProjectedNode row)
        => catalog.TryGetField(row, out var field) ? field.Reference : null;

    private static FieldReference? Resolve<T>(FieldCatalog<T> catalog, Change change)
        => catalog.TryGetField(change, out var field) ? field.Reference : null;
}
