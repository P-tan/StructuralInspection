using System.Text.Json;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class FieldSelectionSnapshotTests
{
    private static FieldReference Study(string id) => new(new("study"), new(id));
    private static readonly FieldReference Groups = Study("auto:m:Groups");
    private static readonly FieldReference Inner = Study("auto:m:Groups/e");
    private static readonly FieldReference Area = Study("auto:m:Groups/e/e/m:Area");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Restored_selection_preserves_order_and_uses_each_inputs_key_comparer(bool reflection)
    {
        var catalog = SelectionInput.CreateFieldCatalog();
        var selected = catalog.Prepare(
            new FieldSelection(Area, ElementSelector.ByKey(Groups, "a"), ElementSelector.ByIndex(Inner, 1)),
            new FieldSelection(Study("auto:m:Rows/e/m:Area"), ElementSelector.All(Study("auto:m:Rows"))));
        var snapshot = selected.Export();
        Assert.Equal(1, snapshot.Version);
        var key = snapshot.Selections[0].ElementSelectors[0];
        Assert.Equal(new SavedElementSelector(Groups, SavedRepeatKind.ByKey, Key: new("string", 1, "a")), key);
        Assert.Equal(new SavedElementSelector(Inner, SavedRepeatKind.ByIndex, 1), snapshot.Selections[0].ElementSelectors[1]);
        var json = JsonSerializer.Serialize(snapshot);
        var reader = reflection ? ReflectionInspection.CreateFieldCatalog<SelectionInput>(catalog.Id) : catalog;
        var restored = reader.Restore(JsonSerializer.Deserialize<FieldSelectionSnapshot>(json)!);
        Assert.Equal(json, JsonSerializer.Serialize(restored.Export()));
        static SelectionInput Input(StringComparer comparer, double n) => new([new(null)],
            new Dictionary<string, IReadOnlyList<SelectionRow>>(comparer) { ["A"] = [new(0), new(n)] });
        var before = Input(StringComparer.OrdinalIgnoreCase, 10);
        var after = Input(StringComparer.OrdinalIgnoreCase, 20);
        Assert.Collection(restored.Read(before),
            v => Assert.Equal(10d, Assert.IsType<FieldValue.Present>(v).Scalar.Value),
            v => Assert.Null(Assert.IsType<FieldValue.Present>(v).Scalar.Value));
        Assert.IsType<FieldValue.Missing>(restored.Read(Input(StringComparer.Ordinal, 20)).First());
        Assert.IsType<Change.Modified>(Assert.Single(restored.CompareStructure(before, after).Changes));
    }

    [Fact]
    public void Restoring_does_not_run_a_mapper_and_keeps_the_extensions_namespace()
    {
        var orders = CatalogOrder.CreateFieldCatalog();
        var taxes = TaxReport.CreateFieldCatalog();
        var tax = new FieldReference(taxes.Id, new("amount"));
        int calls = 0;
        var combined = orders.Extend(taxes, order => { calls++; return new TaxReport(order); });
        var saved = combined.Prepare(new FieldSelection(tax)).Export();
        Assert.Equal(tax, saved.Selections.Single().Reference);
        Assert.Throws<FieldSelectionRestoreException>(() => orders.Restore(saved));
        var restored = combined.Restore(saved);
        Assert.Equal(0, calls);
        Assert.Equal(12, Assert.IsType<FieldValue.Present>(restored.Read(new(120)).Single()).Scalar.Value);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Incompatible_entries_and_overlaps_are_reported_together_in_saved_order()
    {
        var catalog = SelectionInput.CreateFieldCatalog();
        var outer = new SavedElementSelector(Groups, SavedRepeatKind.ByKey, Key: new("string", 1, "x"));
        var inner = new SavedElementSelector(Inner, SavedRepeatKind.ByIndex, 0);
        SavedFieldSelection Row(SavedElementSelector first, SavedElementSelector second) => new(Area, [first, second]);
        var invalid = new FieldSelectionSnapshot(1, [
            new(Study("gone"), []), Row(outer, inner), Row(inner, outer),
            Row(outer, inner with { Index = -1 }), Row(outer, inner),
            Row(outer with { Key = new("string", 2, "x") }, inner),
            Row(outer with { Kind = (SavedRepeatKind)42 }, inner),
            Row(outer with { Key = new("int32", 1, "1") }, inner),
            Row(outer, inner with { Kind = SavedRepeatKind.All }),
            Row(outer, inner with { Scope = new(new("unknown"), Inner.FieldId) }),
            new(Area, [outer]), new(Groups, [])
        ]);
        var errors = Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(invalid)).Errors;
        Assert.Equal(new int?[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, errors.Select(e => e.SelectionIndex));
        Assert.All(errors, error => Assert.Equal(invalid.Selections[error.SelectionIndex!.Value].Reference, error.Reference));
        Assert.Null(Assert.Single(Assert.Throws<FieldSelectionRestoreException>(() =>
            catalog.Restore(new(2, invalid.Selections))).Errors).SelectionIndex);
        Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(new(1, [])));
    }

    [Fact]
    public void Export_never_silently_drops_runtime_conditions()
    {
        var rows = Study("auto:m:Rows");
        var area = Study("auto:m:Rows/e/m:Area");
        var catalog = SelectionInput.CreateFieldCatalog();
        foreach (var filter in new[] { ElementSelector.Where<double?>(rows, area, _ => true),
            ElementSelector.WhereDisplayValue(rows, area, PresentationContext.Current, _ => true) })
        {
            var prepared = catalog.Prepare(new FieldSelection(area, filter));
            Assert.Throws<NotSupportedException>(() => prepared.Export());
        }
    }

    [Fact]
    public void Restoring_a_saved_row_view_keeps_its_external_scope_and_key_across_implementations()
    {
        var generated = InventoryCatalog.CreateFieldCatalog();
        var items = new FieldReference(generated.Id, new("auto:m:Items"));
        var tax = TaxReport.CreateFieldCatalog();
        var amount = new FieldReference(tax.Id, new("amount"));
        var key = Guid.Parse("28055c49-a45e-47e5-8b17-7181709d031e");
        var saved = generated.ExtendElement(items, tax, (InventoryItem _) => throw new InvalidOperationException())
            .Prepare(new FieldSelection(amount, ElementSelector.ByKey(items, key))).Export();
        var selection = Assert.Single(saved.Selections);
        Assert.Equal(amount, selection.Reference);
        var binding = Assert.Single(selection.ElementSelectors);
        Assert.Equal(items, binding.Scope);
        Assert.Equal(new CatalogKeyToken("guid", 1, key.ToString("D")), binding.Key);

        var target = ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(generated.Id)
            .ExtendElement(items, tax, (InventoryItem _) => throw new InvalidOperationException());
        var restored = target.Restore(saved);
        Assert.Equal(binding, restored.Export().Selections.Single().ElementSelectors.Single());
        var malformed = new SavedFieldSelection(amount,
            [binding with { Key = binding.Key! with { Payload = "not-a-guid" } }]);
        var problem = Assert.Single(Assert.Throws<FieldSelectionRestoreException>(() =>
            target.Restore(new(1, [malformed]))).Errors);
        Assert.Equal(0, problem.SelectionIndex);
        Assert.Equal(amount, problem.Reference);
    }

    [Fact]
    public void Snapshot_copies_lists_and_never_treats_missing_key_data_as_all()
    {
        var catalog = SelectionInput.CreateFieldCatalog();
        SavedElementSelector[] bindings = [new(Groups, SavedRepeatKind.ByKey, Key: new("string", 1, "x")),
            new(Inner, SavedRepeatKind.All)];
        SavedFieldSelection[] entries = [new(Area, bindings)];
        var snapshot = new FieldSelectionSnapshot(1, entries);
        bindings[0] = new(Groups, SavedRepeatKind.ByKey);
        entries[0] = new(Area, bindings);
        var restored = catalog.Restore(snapshot).Export();
        Assert.Equal("x", restored.Selections.Single().ElementSelectors[0].Key!.Payload);
        Assert.Throws<FieldSelectionRestoreException>(() => catalog.Restore(new(1, entries)));
    }

    [Fact]
    public void A_runtime_null_set_key_cannot_be_exported_as_an_empty_string()
    {
        var catalog = InventoryCatalog.CreateFieldCatalog();
        var names = new FieldReference(catalog.Id, new("auto:m:Names"));
        var name = new FieldReference(catalog.Id, new("auto:m:Names/e"));
        var selected = catalog.Prepare(new FieldSelection(name, ElementSelector.ByKey<string?>(names, null)));
        Assert.Throws<NotSupportedException>(() => selected.Export());
        var empty = catalog.Prepare(new FieldSelection(name, ElementSelector.ByKey(names, "")));
        Assert.Equal("", empty.Export().Selections.Single().ElementSelectors.Single().Key!.Payload);
    }
}
