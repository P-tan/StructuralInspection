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
    public void Key_and_value_share_a_path_and_keep_their_own_roles(bool reflection)
    {
        var catalog = Create(reflection);
        var match = RepeatBinding.ByKey(Field("Prices"), "a");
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
        var comparison = catalog.Prepare(value).Compare(input, Stock("a", 20));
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
