using System.Globalization;
using Xunit;
using Result = StructuralInspection.ReportValue<decimal?>;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("lab")]
public sealed partial record LabResult([property: FieldId("area")] Result? Area);

public sealed class ReportValueTests
{
    private static readonly FieldReference Area = new(new("lab"), new("area"));
    private static readonly PresentationContext French = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Standard_values_need_no_binding_and_keep_each_case_distinct(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<LabResult>(Area.CatalogId)
            : LabResult.CreateFieldCatalog();
        var definition = Assert.Single(catalog.EnumerateFields());
        Assert.Equal(typeof(Result), definition.ValueType);
        Assert.Equal(typeof(decimal?), definition.BasicType);
        Assert.True(definition.IsNumeric);
        var selected = catalog.Prepare(new FieldSelection(Area));
        Result?[] values = [null, new Result.Value(null), new Result.Value(1.23m), new Result.Text("1,23"),
            new Result.Text("N/A"), new Result.Unavailable("N/A"), new Result.Unavailable("ERR"),
            new Result.Error("ERR"), new Result.Error("ERR", "detail")];
        foreach (var left in values)
        foreach (var right in values)
            Assert.Equal(!ReferenceEquals(left, right), selected.CompareStructure(new(left), new(right)).HasChanges);
        Assert.False(selected.CompareStructure(new(new Result.Value(1.23m)), new(new Result.Value(1.230m))).HasChanges);
        Assert.False(selected.CompareStructure(new(new Result.Error("E", "a")), new(new Result.Error("E", "a"))).HasChanges);
        string Read(Result? item, PresentationConfiguration? display = null)
            => Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(new(item)))).GetDisplayValue(French, display);
        Assert.Equal("1,23", Read(new Result.Value(1.23m)));
        Assert.Equal("ERR", Read(new Result.Error("ERR", "detail")));
        Assert.Equal("N/A", Read(new Result.Unavailable("N/A")));
        Assert.Equal("N/A", Read(new Result.Text("N/A")));
        var rules = catalog.CreatePresentation(FieldFormat.Variant<Result?, decimal?>(Area,
            (x, c) => x?.ToString("F1", c.Culture) ?? "empty", (state, _) => state is null ? "none" : state.ToString()));
        Assert.Equal("1,2", Read(new Result.Value(1.23m), rules));
        Assert.Equal("empty", Read(new Result.Value(null), rules));
        Assert.Equal("none", Read(null, rules));
        Assert.Equal("N/A", Read(new Result.Text("N/A"), rules));
        var custom = catalog.WithVariantComparer(Area, new Rounded(), EqualityComparer<Result?>.Default)
            .Prepare(new FieldSelection(Area));
        Assert.False(custom.CompareStructure(new(new Result.Value(1.23m)), new(new Result.Value(1.24m))).HasChanges);
        Assert.True(custom.CompareStructure(new(new Result.Value(1.23m)), new(new Result.Text("1,2"))).HasChanges);
    }

    [Fact]
    public void Codes_are_required_but_text_can_be_empty()
    {
        Assert.Throws<ArgumentNullException>(() => new Result.Text(null!));
        Assert.Throws<ArgumentException>(() => new Result.Error(" "));
        Assert.Throws<ArgumentException>(() => new Result.Unavailable(""));
        Assert.Equal("", new Result.Text("").ToString());
    }

    private sealed class Rounded : IEqualityComparer<decimal?>
    {
        private static decimal? Round(decimal? value) => value is decimal d ? decimal.Round(d, 1) : null;
        public bool Equals(decimal? x, decimal? y) => Round(x) == Round(y);
        public int GetHashCode(decimal? obj) => Round(obj).GetHashCode();
    }
}
