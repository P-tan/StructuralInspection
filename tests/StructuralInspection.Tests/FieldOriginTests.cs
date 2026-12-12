using Xunit;

namespace StructuralInspection.Tests;

public sealed class FieldOriginTests
{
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
        var keys = new FieldSelection(key, RepeatBinding.All(scope));
        var values = new FieldSelection(price, RepeatBinding.All(scope));
        var report = catalog.Prepare(keys, values);
        var before = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["A"] = 1, ["B"] = 2 });
        var after = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["a"] = 3, ["C"] = 4 });
        var read = report.Read(before).Cast<FieldValue.Present>().ToArray();
        Assert.Equal(read[0].Path, read[2].Path);
        Assert.Equal(key, catalog.FindField(read[0].Path, read[0].Scalar));
        Assert.Equal(price, catalog.FindField(read[2].Path, read[2].Scalar));

        var membership = catalog.Prepare(keys).Compare(before, after);
        Assert.Equal(2, membership.Changes.Count());
        Assert.All(membership.Changes, change => Assert.Equal(key, catalog.FindField(change)));
        var comparison = report.Compare(before, after);
        Assert.Equal(3, comparison.Changes.Count());
        Assert.All(comparison.Changes, change => Assert.Equal(price, catalog.FindField(change)));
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
        Assert.Equal(price, catalog.FindField(oldValue));
        Assert.Equal(price, catalog.FindField(newValue));
        var entry = Assert.Single(right, row => row.Role == ProjectionRole.MapEntry && row.Origin.Path == newValue.Origin.Path);
        Assert.Null(catalog.FindField(entry));
        Assert.Equal(key, catalog.FindField(Assert.Single(entry.Children, child => child.Role == ProjectionRole.MapKey)));
        Assert.Null(catalog.FindField(Assert.IsType<ProjectedNode>(projection.After)));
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
            RepeatBinding.ByKey(Field(""), "x"), RepeatBinding.ByIndex(Field("/e"), 2)));
        var skipped = new SelectionRow(77);
        var accessed = new SelectionRow(123);
        var input = new SelectionInput(null, new Dictionary<string, IReadOnlyList<SelectionRow>>
            { ["x"] = [skipped, skipped, accessed] });
        var tree = selected.Compare(input, input).Before;
        Assert.Null(catalog.FindField(InspectionPath.Root, tree));
        Assert.Equal(0, accessed.Reads);
        var (path, leaf) = Assert.Single(tree.EnumerateScalars());
        Assert.Equal(2, Assert.IsType<PathSegment.Index>(path.Parent!.LastSegment).Position);
        Assert.Equal(area, catalog.FindField(path, leaf));
        var nodes = tree.EnumerateNodes().ToArray();
        Assert.Equal(new FieldReference?[] { null, Field(""), Field("/e"), Field("/e/e"), area },
            nodes.Select(item => catalog.FindField(item.Path, item.Node)));
        Assert.Equal(0, skipped.Reads);
        Assert.Equal(1, accessed.Reads);
        Assert.Null(catalog.FindField(path.Append(new PathSegment.Member("unknown")), leaf));
        Assert.Null(catalog.FindField(InspectionPath.Root.Append(new PathSegment.Member("Groups"))
            .Append(PathSegment.Key.Create(1)), leaf));
        Assert.Null(catalog.FindField(InspectionPath.Root.Append(new PathSegment.Member("Groups"))
            .Append(new PathSegment.Index(0)), leaf));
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
        var result = report.Compare(new(10), new(20));
        var changes = result.Changes.ToArray();
        Assert.Equal(2, changes.Length);
        var taxChange = Assert.Single(changes, change => change.Path.Count == 2);
        var baseChange = Assert.Single(changes, change => change.Path.Count == 1);
        Assert.Equal(2, calls);
        Parallel.For(0, 16, _ =>
        {
            Assert.Equal(amount, combined.FindField(baseChange));
            Assert.Equal(tax, combined.FindField(taxChange));
        });
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.At(taxChange.Path.Parent!).Flatten(true);
        var projected = result.Project(builder.Build());
        var flattened = Assert.Single(projected.After!.Children, row => row.Origin.Path.Count == 2);
        Assert.Equal(tax, combined.FindField(flattened));
        Assert.Null(orders.FindField(flattened));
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
        var report = catalog.Prepare(new FieldSelection(tax, RepeatBinding.All(rows)));
        var comparison = report.Compare(new([new("x", 10, "A"), new("y", 20, "B")]),
            new([new("y", 20, "B"), new("x", 30, "a")]));
        Assert.Equal(rows, catalog.FindField(Assert.Single(comparison.Changes.OfType<Change.Reordered>())));
        Assert.Equal(tax, catalog.FindField(Assert.Single(comparison.Changes.OfType<Change.Modified>())));
    }
}
