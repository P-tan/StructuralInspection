using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("order")]
public sealed partial record CatalogOrder([property: FieldId("amount")] int Amount)
{
    [FieldId("catalog:tax/amount")]
    public int Encoded => 77;
    public int Unselected => throw new InvalidOperationException();
}

[GenerateFieldCatalog("tax")]
public sealed partial class TaxReport(CatalogOrder order)
{
    [FieldId("amount"), PresentationResourceKey(nameof(Labels.Threshold), ResourceType = typeof(Labels))]
    public int Amount => order.Amount / 10;
    public int Total => order.Amount + Amount;
    public IReadOnlyList<int> Entries => [Amount, Total];
    public int Unselected => throw new InvalidOperationException();
}

public sealed class FieldCatalogViewTests
{
    private static readonly FieldReference OrderAmount = new(new("order"), new("amount"));
    private static readonly FieldReference TaxAmount = new(new("tax"), new("amount"));
    private static FieldCatalog<TaxReport> Tax(bool reflection)
        => reflection ? ReflectionInspection.CreateFieldCatalog<TaxReport>(new("tax")) : TaxReport.CreateFieldCatalog();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void View_keeps_its_own_identity_when_the_display_language_changes(bool reflection)
    {
        var view = Tax(reflection);
        Assert.False(view.TryGetField(OrderAmount, out _));
        Assert.True(view.TryGetField(TaxAmount, out var amount));
        var selection = view.Prepare(new FieldSelection(amount.Reference));
        var values = selection.Read(new TaxReport(new CatalogOrder(120)));
        Assert.Equal("検出閾値", amount.GetDisplayName(PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"))));
        Assert.Equal("Detection threshold", amount.GetDisplayName(PresentationContext.ForCulture(CultureInfo.GetCultureInfo("en-US"))));
        var value = Assert.IsType<FieldValue.Present>(Assert.Single(values));
        Assert.Equal(12, value.Scalar.Value);
        Assert.Equal(TaxAmount, value.Selection.Reference);
        Assert.Same(value.Scalar, Assert.IsType<FieldValue.Present>(Assert.Single(values)).Scalar);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Independent_view_maps_once_per_read_and_memoizes_failure(bool reflection)
    {
        int calls = 0;
        var view = Tax(reflection).MapSource<CatalogOrder>(x =>
        {
            Interlocked.Increment(ref calls);
            if (x.Amount < 0) throw new InvalidOperationException();
            return new TaxReport(x);
        });
        var selected = view.Prepare(new FieldSelection(TaxAmount),
            new FieldSelection(new(view.Id, new("auto:m:Total"))));
        var results = selected.Read(new(110));
        Assert.Equal(0, calls);
        Parallel.For(0, 8, i =>
        {
            Assert.Equal(new[] { 11, 121 }, results.Select(v => (int)Assert.IsType<FieldValue.Present>(v).Scalar.Value!));
        });
        Assert.Equal(1, calls);
        var failed = selected.Read(new(-1));
        var error = Assert.Throws<InvalidOperationException>(() => failed.First());
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => failed.First()));
        Assert.Equal(2, calls);
        Assert.Equal(2, selected.CompareStructure(new(10), new(20)).Changes.Count());
        Assert.Equal(4, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Extension_keeps_base_paths_and_qualifies_only_the_new_view(bool reflection)
    {
        int calls = 0;
        var original = reflection ? ReflectionInspection.CreateFieldCatalog<CatalogOrder>(new("order"))
            : CatalogOrder.CreateFieldCatalog();
        var view = Tax(reflection);
        var extended = original.Extend(view, order => { calls++; return new TaxReport(order); });
        Assert.Equal(original.Id, extended.Id);
        Assert.Equal(original.EnumerateFields().Concat(view.EnumerateFields()).Select(f => f.Reference),
            extended.EnumerateFields().Select(f => f.Reference));
        Assert.False(original.TryGetField(TaxAmount, out _));
        Assert.True(extended.TryGetField(OrderAmount, out _));
        Assert.True(extended.TryGetField(TaxAmount, out _));
        var order = new CatalogOrder(120);
        var amount = new FieldSelection(OrderAmount);
        var originalPath = Assert.Single(original.Prepare(amount).Read(order)).Path;
        var baseOnly = extended.Prepare(amount);
        Assert.Equal(originalPath, Assert.Single(baseOnly.Read(order)).Path);
        Assert.Equal(originalPath, Assert.Single(baseOnly.CompareStructure(order, new(200)).Changes).Path);
        Assert.Equal(0, calls);

        var combined = extended.Prepare(amount, new FieldSelection(TaxAmount),
            new FieldSelection(new(view.Id, new("auto:m:Entries/e")),
                ElementSelector.ByIndex(new(view.Id, new("auto:m:Entries")), 1)),
            new FieldSelection(new(original.Id, new("catalog:tax/amount"))));
        var values = combined.Read(order).ToArray();
        Assert.Equal(1, calls);
        Assert.Equal(new[] { 120, 12, 132, 77 }, values.Select(v => (int)Assert.IsType<FieldValue.Present>(v).Scalar.Value!));
        Assert.Equal(originalPath, values[0].Path);
        Assert.Equal("catalog:tax", Assert.IsType<PathSegment.Member>(values[1].Path.First()).Id);
        Assert.Equal(2, values[1].Path.Count);
        var comparison = combined.CompareStructure(order, new(200));
        Assert.Equal(1, calls);
        Assert.Equal(3, comparison.Changes.Count());
        Assert.Contains(comparison.Changes, change => change.Path.Equals(values[1].Path));
        Assert.Contains("tax", comparison.RenderMarkdown());
        Assert.Equal(3, calls);
        Assert.Throws<ArgumentException>(() => extended.Extend(view, x => new TaxReport(x)));
        Assert.Throws<ArgumentException>(() => original.Extend(original, x => x));
    }

    [Fact]
    public void Nested_catalog_preserves_the_namespace_and_scope_of_every_component()
    {
        var view = TaxReport.CreateFieldCatalog().Extend(SelectionInput.CreateFieldCatalog(),
            tax => new SelectionInput([new SelectionRow(tax.Total)], new Dictionary<string, IReadOnlyList<SelectionRow>>()));
        var catalog = CatalogOrder.CreateFieldCatalog().Extend(view, order => new TaxReport(order));
        var study = new CatalogId("study");
        var selected = catalog.Prepare(new FieldSelection(new(study, new("auto:m:Rows/e/m:Area")),
            ElementSelector.All(new(study, new("auto:m:Rows")))));
        Assert.Equal(132d, Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(new(120)))).Scalar.Value);
        Assert.Throws<ArgumentException>(() => catalog.Extend(SelectionInput.CreateFieldCatalog(),
            _ => throw new InvalidOperationException()));
    }
}
