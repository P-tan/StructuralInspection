using System.Text.Json;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class FieldStringKeyCodecTests
{
    private static readonly FieldReference Prices = new(new("inventory"), new("auto:m:Prices"));
    private static readonly FieldReference Price = new(new("inventory"), new("auto:m:Prices/e"));
    private static FieldSelection Select(string key) => new(Price, ElementSelector.ByKey(Prices, key));

    [Fact]
    public void Runtime_catalog_ids_cannot_silently_change_during_serialization()
    {
        var catalog = ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(new("bad\uD800"));
        var scope = new FieldReference(catalog.Id, Prices.FieldId);
        var target = new FieldReference(catalog.Id, Price.FieldId);
        var selected = catalog.Prepare(new FieldSelection(target, ElementSelector.All(scope)));
        Assert.Throws<NotSupportedException>(() => selected.Export());
        var saved = new SavedFieldSelection(target, [new(scope, SavedRepeatKind.All)]);
        var error = Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(new(1, [saved])));
        Assert.Equal(target, Assert.Single(error.Errors).Reference);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Malformed_utf16_is_rejected_only_at_the_persistence_boundary(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(Prices.CatalogId)
            : InventoryCatalog.CreateFieldCatalog();
        foreach (string key in new[] { "\uD800", "\uDC00", "a\uD800b", "\uDC00\uD800" })
        {
            var selected = catalog.Prepare(Select(key));
            var stock = new InventoryCatalog(new Dictionary<string, int?> { [key] = 7, ["\uFFFD"] = 8 });
            Assert.Equal(7, Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(stock))).Scalar.Value);
            Assert.Throws<NotSupportedException>(() => selected.Export());

            var saved = new SavedFieldSelection(Price,
                [new(Prices, SavedRepeatKind.ByKey, Key: new("string", 1, key))]);
            var error = Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(new(1, [saved])));
            var problem = Assert.Single(error.Errors);
            Assert.Equal(0, problem.SelectionIndex);
            Assert.Equal(Price, problem.Reference);
        }
    }

    [Fact]
    public void Valid_pairs_and_literal_replacement_characters_round_trip_without_normalization()
    {
        const string key = "e\u0301\U0001F642\uFFFD\0";
        var catalog = InventoryCatalog.CreateFieldCatalog();
        var saved = catalog.Prepare(Select(key)).Export();
        var token = Assert.Single(Assert.Single(saved.Selections).ElementSelectors).Key;
        Assert.Equal(new CatalogKeyToken("string", 1, key), token);
        var restored = catalog.Restore(JsonSerializer.Deserialize<FieldSelectionSnapshot>(JsonSerializer.Serialize(saved))!);
        var stock = new InventoryCatalog(new Dictionary<string, int?> { [key] = 7, ["\u00E9\U0001F642\uFFFD\0"] = 8 });
        Assert.Equal(7, Assert.IsType<FieldValue.Present>(Assert.Single(restored.Read(stock))).Scalar.Value);
    }
}
