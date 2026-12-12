using Xunit;

namespace StructuralInspection.Tests;

public sealed class FieldElementViewTests
{
    private static readonly FieldReference Rows = new(new("report"), new("auto:m:Rows"));
    private static readonly FieldReference Amount = new(new("tax"), new("amount"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Row_view_uses_original_keys_and_maps_once_for_selected_fields(bool reflection)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<FilterRow>().Key(row => row.Id, StringComparer.OrdinalIgnoreCase, "id");
        var options = builder.Build();
        var report = reflection ? ReflectionInspection.CreateFieldCatalog<FilterReport>(Rows.CatalogId, options)
            : FilterReport.CreateFieldCatalog(options);
        var taxes = reflection ? ReflectionInspection.CreateFieldCatalog<TaxReport>(Amount.CatalogId)
            : TaxReport.CreateFieldCatalog();
        int maps = 0;
        var extended = report.Extend(Rows, taxes, (FilterRow row) =>
        {
            Interlocked.Increment(ref maps);
            return new TaxReport(new CatalogOrder(row.Cost));
        });
        Assert.True(extended.TryGetField(Amount, out var amount));
        Assert.Equal(new FieldReference(report.Id, new("auto:m:Rows/e")), amount.Parent);
        Assert.True(taxes.TryGetField(Amount, out var original));
        Assert.Null(original.Parent);
        Assert.False(report.TryGetField(Amount, out _));
        var key = ElementSelector.ByKey(Rows, "a");
        var entries = new FieldReference(taxes.Id, new("auto:m:Entries"));
        var selected = extended.Prepare(new FieldSelection(Amount, key),
            new FieldSelection(new(taxes.Id, new("auto:m:Entries/e")), key, ElementSelector.ByIndex(entries, 1)));
        var skipped = new FilterRow("skip", 500, "b");
        var before = new FilterReport([skipped, new("row", 100, "A")]);
        var after = new FilterReport([new("row", 120, "a"), skipped]);
        var values = selected.Read(before);
        Assert.Equal(0, maps);
        Parallel.For(0, 8, _ => Assert.Equal(new[] { 10, 110 },
            values.Select(v => (int)Assert.IsType<FieldValue.Present>(v).Scalar.Value!)));
        Assert.Equal(1, maps);
        var comparison = selected.CompareStructure(before, after);
        Assert.Equal(1, maps);
        Assert.Collection(comparison.Changes, c => Assert.IsType<Change.Modified>(c), c => Assert.IsType<Change.Modified>(c));
        Assert.Equal(2, comparison.Project().Changes.Count());
        Assert.Equal(3, maps);
        Assert.Equal(0, skipped.CostReads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Root_and_element_overloads_restore_both_scopes_in_one_selection(bool reflection)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<FilterRow>().Key(row => row.Id);
        var options = builder.Build();
        var report = reflection ? ReflectionInspection.CreateFieldCatalog<FilterReport>(Rows.CatalogId, options)
            : FilterReport.CreateFieldCatalog(options);
        var counts = CatalogOrder.CreateFieldCatalog();
        var combined = report
            .Extend(counts, input => new CatalogOrder(input.Rows.Count))
            .Extend(Rows, TaxReport.CreateFieldCatalog(), (FilterRow row) => new TaxReport(new(row.Cost)));
        var snapshot = combined.Prepare(
            new FieldSelection(new(counts.Id, new("amount"))),
            new FieldSelection(Amount, ElementSelector.ByKey(Rows, "a"))).Export();

        var restored = combined.Restore(snapshot);
        var before = new FilterReport([new("first", 100, "a")]);
        var skipped = new FilterRow("other", 500, "b");
        var after = new FilterReport([skipped, new("first", 120, "a")]);
        Assert.Equal(new[] { 2, 12 }, restored.Read(after)
            .Select(v => Assert.IsType<int>(Assert.IsType<FieldValue.Present>(v).Scalar.Value)));
        var changes = restored.CompareStructure(before, after).Changes.ToArray();
        Assert.Equal(2, changes.Length);
        Assert.All(changes, change => Assert.IsType<Change.Modified>(change));
        Assert.Equal(0, skipped.CostReads);
    }

    [Fact]
    public void Nested_element_extension_reuses_qualified_scopes_and_skips_nulls()
    {
        var study = SelectionInput.CreateFieldCatalog();
        var report = CatalogOrder.CreateFieldCatalog().Extend(study, order => new SelectionInput(
            [null, new(order.Amount)], new Dictionary<string, IReadOnlyList<SelectionRow>>()));
        var rows = new FieldReference(study.Id, new("auto:m:Rows"));
        var view = TaxReport.CreateFieldCatalog();
        var extended = report.Extend(rows, view, (SelectionRow row) =>
            new TaxReport(new CatalogOrder((int)row.Area!.Value)));
        var selected = extended.Prepare(new FieldSelection(Amount, ElementSelector.All(rows)));
        Assert.Collection(selected.Read(new(50)), first => Assert.IsType<FieldValue.NullAncestor>(first),
            second => Assert.Equal(5, Assert.IsType<FieldValue.Present>(second).Scalar.Value));
        Assert.Throws<ArgumentException>(() => extended.Extend(rows, view, (SelectionRow _) => throw new Exception()));
        Assert.Throws<ArgumentException>(() => report.Extend(rows, view, (FilterRow _) => throw new Exception()));
        Assert.Throws<ArgumentException>(() => report.Extend(Rows, view, (SelectionRow _) => throw new Exception()));
        Assert.Throws<ArgumentException>(() => extended.Prepare(new FieldSelection(Amount)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Filtered_calculations_share_values_and_mapper_failures(bool reflection)
    {
        var report = reflection ? ReflectionInspection.CreateFieldCatalog<FilterReport>(Rows.CatalogId)
            : FilterReport.CreateFieldCatalog();
        int calls = 0;
        var extended = report.Extend(Rows, TaxReport.CreateFieldCatalog(), (FilterRow row) =>
        {
            calls++;
            if (row.Id == "invalid") throw new InvalidOperationException("invalid row");
            return new TaxReport(new CatalogOrder(row.Cost));
        });
        var selected = extended.Prepare(new FieldSelection(Amount, ElementSelector.Where<int>(Rows, Amount, tax => tax >= 10)));
        var comparison = selected.CompareStructure(new([new("a", 90)]), new([new("a", 100)]));
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(9, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(10, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        Assert.Single(comparison.Project().Changes);
        Assert.Equal(2, calls);

        var failed = selected.Read(new([new("bad", 0, "invalid")]));
        var error = Assert.Throws<InvalidOperationException>(() => failed.First());
        Assert.Equal("invalid row", error.Message);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => failed.First()));
        Assert.Equal(3, calls);
    }
}
