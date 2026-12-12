using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("offsets")]
public sealed partial record OffsetReadings(IReadOnlyDictionary<DateTimeOffset, int> Values);

public sealed class FieldKeyOverlapTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_input_comparer_decides_if_equal_instants_select_the_same_value(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<OffsetReadings>(new("offsets"))
            : OffsetReadings.CreateFieldCatalog();
        var scope = new FieldReference(catalog.Id, new("auto:m:Values"));
        var value = new FieldReference(catalog.Id, new("auto:m:Values/e"));
        FieldSelection Select(DateTimeOffset key) => new(value, ElementSelector.ByKey(scope, key));
        var utc = DateTimeOffset.UnixEpoch;
        var local = utc.ToOffset(TimeSpan.FromHours(1));
        var selected = catalog.Prepare(Select(local), Select(utc));

        var exact = EqualityComparer<DateTimeOffset>.Create(
            (x, y) => x.EqualsExact(y), x => HashCode.Combine(x.UtcTicks, x.Offset));
        OffsetReadings Input(int amount) => new(new Dictionary<DateTimeOffset, int>(exact)
            { [utc] = 1, [local] = amount });
        var before = Input(2);
        var values = selected.Read(before).ToArray();
        Assert.Equal(new object?[] { 2, 1 }, values.Select(v => Assert.IsType<FieldValue.Present>(v).Scalar.Value));
        Assert.NotEqual(values[0].Path, values[1].Path);
        var tree = selected.Inspect(before);
        foreach (var item in values)
        {
            Assert.True(tree.TryGetNode(item.Path, out var node));
            Assert.Equal(Assert.IsType<FieldValue.Present>(item).Scalar, node);
        }
        var change = Assert.IsType<Change.Modified>(Assert.Single(selected.CompareStructure(before, Input(3)).Changes));
        Assert.Equal(values[0].Path, change.Path);
        Assert.Equal(3, Assert.IsType<InspectionNode.Scalar>(change.After).Value);

        var merged = new OffsetReadings(new Dictionary<DateTimeOffset, int> { [utc] = 1 });
        Assert.Throws<ArgumentException>(() => selected.Read(merged).ToArray());
        Assert.Throws<ArgumentException>(() => selected.Inspect(merged).EnumerateScalars().ToArray());
        Assert.Throws<ArgumentException>(() => selected.CompareStructure(merged, merged).Changes.ToArray());
    }

    [Fact]
    public void Identical_string_tokens_are_rejected_regardless_of_interning()
    {
        var catalog = InventoryCatalog.CreateFieldCatalog();
        var prices = new FieldReference(catalog.Id, new("auto:m:Prices"));
        var price = new FieldReference(catalog.Id, new("auto:m:Prices/e"));
        FieldSelection Select(string key) => new(price, ElementSelector.ByKey(prices, key));
        var first = new string('x', 1);
        var second = new string('x', 1);
        Assert.Throws<ArgumentException>(() => catalog.Prepare(Select(first), Select(first)));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(Select(first), Select(second)));
    }

    [Fact]
    public void Identical_guid_keys_are_rejected_before_reading_input()
    {
        var catalog = InventoryCatalog.CreateFieldCatalog();
        var items = new FieldReference(catalog.Id, new("auto:m:Items"));
        var name = new FieldReference(catalog.Id, new("auto:m:Items/e/m:Name"));
        FieldSelection Select() => new(name, ElementSelector.ByKey(items, Guid.Empty));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(Select(), Select()));
    }
}
