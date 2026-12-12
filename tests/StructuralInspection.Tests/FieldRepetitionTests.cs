using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("inventory")]
public sealed partial record InventoryCatalog(IReadOnlyDictionary<string, int?> Prices)
{
    public IReadOnlyList<int> Positions => throw new InvalidOperationException();
    public IReadOnlySet<string> Names => throw new InvalidOperationException();
    public IReadOnlyList<InventoryItem> Items => throw new InvalidOperationException();
}

public sealed record InventoryItem([property: InspectionKey] Guid Id, string Name);

public sealed class FieldRepetitionTests
{
    private static FieldReference Field(string id) => new(new("inventory"), new("auto:m:" + id));
    private static FieldCatalog<InventoryCatalog> Create(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(new("inventory"))
        : InventoryCatalog.CreateFieldCatalog();
    private static InventoryCatalog Stock(string key, int? price)
        => new(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase) { [key] = price });
    private static ProjectionConfiguration Entries()
    {
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<InventoryCatalog>().Member(x => x.Prices).AsEntries();
        return builder.Build();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Repetition_exposes_only_static_contracts_without_reading_values(bool reflection)
    {
        var catalog = Create(reflection);
        void Check(string id, GroupKind kind, Type element, Type? key)
        {
            Assert.True(catalog.TryGetField(Field(id), out var field));
            Assert.Equal(FieldKind.Repeated, field.Kind);
            Assert.Null(field.ValueType);
            var definition = Assert.IsType<FieldRepetition>(field.Repetition);
            Assert.Equal(kind, definition.Kind);
            Assert.Equal(element, definition.ElementType);
            Assert.Equal(key, definition.KeyType);
        }
        Check("Prices", GroupKind.Map, typeof(int?), typeof(string));
        Check("Positions", GroupKind.Sequence, typeof(int), null);
        Check("Names", GroupKind.Set, typeof(string), typeof(string));
        Check("Items", GroupKind.KeyedSequence, typeof(InventoryItem), typeof(Guid));
        Assert.All(catalog.EnumerateFields().Where(f => f.Kind != FieldKind.Repeated), f => Assert.Null(f.Repetition));
        var view = CatalogOrder.CreateFieldCatalog().Extend(catalog, _ => throw new InvalidOperationException());
        Assert.True(view.TryGetField(Field("Prices"), out var mounted));
        Assert.Equal(typeof(string), mounted.Repetition!.KeyType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Configuration_sets_the_effective_key_type_without_changing_the_default(bool reflection)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<FilterRow>().Key(row => row.Id, StringComparer.Ordinal, "id");
        var options = builder.Build();
        var configured = reflection ? ReflectionInspection.CreateFieldCatalog<FilterReport>(new("report"), options)
            : FilterReport.CreateFieldCatalog(options);
        var rows = new FieldReference(configured.Id, new("auto:m:Rows"));
        Assert.True(configured.TryGetField(rows, out var field));
        Assert.Equal(GroupKind.KeyedSequence, field.Repetition!.Kind);
        Assert.Equal(typeof(string), field.Repetition.KeyType);
        Assert.True(FilterReport.CreateFieldCatalog().TryGetField(rows, out var original));
        Assert.Equal(GroupKind.Sequence, original.Repetition!.Kind);
        Assert.Null(original.Repetition.KeyType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Key_selection_compares_membership_and_combined_selection_counts_each_entry_once(bool reflection)
    {
        var catalog = Create(reflection);
        var all = ElementSelector.All(Field("Prices"));
        var keys = new FieldSelection(Field("Prices/k"), all);
        var prices = new FieldSelection(Field("Prices/e"), all);
        var before = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["A"] = 10, ["B"] = 20 });
        var after = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["a"] = 15, ["C"] = 30 });
        var membership = catalog.Prepare(keys).CompareStructure(before, after);
        var changes = membership.Changes.ToArray();
        Assert.Equal(2, changes.Length);
        Assert.Equal("C", Assert.IsType<InspectionNode.Scalar>(Assert.Single(changes.OfType<Change.Added>()).After).Value);
        Assert.Equal("B", Assert.IsType<InspectionNode.Scalar>(Assert.Single(changes.OfType<Change.Removed>()).Before).Value);
        Assert.False(catalog.Prepare(keys).CompareStructure(Stock("A", 10), Stock("a", 15)).HasChanges);
        var entry = Assert.Single(membership.Project(Entries()).After!.EnumerateRows(),
            row => row.Node.Role == ProjectionRole.MapEntry);
        Assert.Equal(ProjectionRole.MapKey, Assert.Single(entry.Node.Children).Role);
        foreach (var selection in new[] { catalog.Prepare(prices), catalog.Prepare(keys, prices) })
        {
            var comparison = selection.CompareStructure(before, after);
            Assert.Equal(3, comparison.Changes.Count());
            Assert.Single(comparison.Changes.OfType<Change.Modified>());
            Assert.Single(comparison.Changes.OfType<Change.Removed>());
            var added = Assert.Single(comparison.Changes.OfType<Change.Added>());
            Assert.Equal("C", Assert.IsType<PathSegment.Key>(added.Path.LastSegment).Value);
            Assert.Equal(30, Assert.IsType<InspectionNode.Scalar>(added.After).Value);
            var projected = comparison.Project(Entries());
            Assert.Equal(3, projected.Changes.Count);
            var rendered = projected.RenderMarkdown();
            Assert.Contains("C", rendered);
            Assert.Contains("30", rendered);
        }
    }

    [Fact]
    public void Map_key_search_uses_key_presentation_and_never_the_payload_formatter()
    {
        var catalog = Create(false);
        var configuration = PresentationConfiguration.CreateBuilder();
        var map = configuration.For<InventoryCatalog>().Member(x => x.Prices);
        map.Keys<string>().Formatter((key, _) => "Code-" + key);
        map.Elements<int?>().Formatter((_, _) => throw new InvalidOperationException());
        var match = ElementSelector.WhereDisplayValue(Field("Prices"), Field("Prices/k"),
            PresentationContext.Current, text => text == "Code-A", configuration.Build());
        var value = Assert.IsType<FieldValue.Present>(Assert.Single(catalog.Prepare(
            new FieldSelection(Field("Prices/e"), match)).Read(Stock("A", 9))));
        Assert.Equal(9, value.Scalar.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Key_and_value_share_a_path_and_keep_their_own_roles(bool reflection)
    {
        var catalog = Create(reflection);
        var match = ElementSelector.ByKey(Field("Prices"), "a");
        var key = new FieldSelection(Field("Prices/k"), match);
        var value = new FieldSelection(Field("Prices/e"), match);
        var input = Stock("A", null);
        var results = catalog.Prepare(key, value).Read(input).ToArray();
        var name = Assert.IsType<FieldValue.Present>(results[0]);
        var price = Assert.IsType<FieldValue.Present>(results[1]);
        Assert.True(name.IsMapKey);
        Assert.False(price.IsMapKey);
        Assert.Equal("A", name.Scalar.Value);
        Assert.Null(price.Scalar.Value);
        Assert.Equal(name.Path, price.Path);
        var comparison = catalog.Prepare(value).CompareStructure(input, Stock("a", 20));
        Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        var projected = comparison.Project(Entries());
        var rows = projected.After!.EnumerateRows().Select(r => r.Node).ToArray();
        var entry = Assert.Single(rows, n => n.Role == ProjectionRole.MapEntry);
        Assert.Equal(2, entry.ChildArray.Length);
        var projectedKey = Assert.Single(rows, n => n.Role == ProjectionRole.MapKey);
        Assert.Equal("a", projectedKey.Value);
        Assert.Single(projected.Changes);
    }
}
