using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("meter")]
public sealed partial class Meter(FieldBindingValue? value, string name)
{
    private int reads;
    [FieldId("reading")]
    public FieldBindingValue? Reading { get { reads++; return value; } }
    [FieldId("name")]
    public string Name => name;
    public int Unselected => throw new InvalidOperationException();
    internal int Reads => reads;
}

public sealed class FieldFormatTests
{
    private static readonly FieldReference Reading = new(new("meter"), new("reading"));
    private static readonly FieldReference Name = new(new("meter"), new("name"));
    private static readonly PresentationContext Context = new(CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ja-JP"));

    private static FieldCatalog<Meter> Source(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<Meter>(new("meter")) : Meter.CreateFieldCatalog();

    private static FieldCatalog<Meter> Numeric(FieldCatalog<Meter> source) =>
        source.WithVariant<FieldBindingValue?, double?>(Reading,
            value => value is FieldBindingValue.Number n ? (true, n.Data) : (false, null));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_and_render_share_rules_but_never_change_stored_values(bool reflection)
    {
        var source = Source(reflection);
        var catalog = Numeric(source).WithVariantComparer(Reading,
            EqualityComparer<double?>.Default, EqualityComparer<FieldBindingValue?>.Default);
        Assert.True(source.TryGetField(Reading, out var original));
        Assert.False(original.IsNumeric);
        Assert.True(catalog.TryGetField(Reading, out var field));
        Assert.Equal(typeof(FieldBindingValue), field.ValueType);
        Assert.Equal(typeof(double?), field.BasicType);
        Assert.True(field.IsNumeric);

        int calls = 0;
        var presentation = catalog.CreatePresentation(FieldFormat.Variant<FieldBindingValue?, double?>(Reading,
            (v, c) => { calls++; return v?.ToString("F2", c.Culture) ?? "empty"; },
            (v, c) => v switch
            {
                null => "absent",
                FieldBindingValue.Text text => text.Data,
                FieldBindingValue.Unavailable => c.UICulture.TwoLetterISOLanguageName == "ja" ? "対象外" : "N/A",
                FieldBindingValue.Error error => error.Code,
                _ => throw new InvalidOperationException()
            }));
        var selected = catalog.Prepare(new FieldSelection(Reading));
        string Display(FieldBindingValue? value) => Assert.IsType<FieldValue.Present>(
            Assert.Single(selected.Read(new(value, "unused")))).GetDisplayValue(Context, presentation);
        Assert.Equal("absent", Display(null));
        Assert.Equal("対象外", Display(new FieldBindingValue.Unavailable()));
        Assert.Equal("ERR", Display(new FieldBindingValue.Error("ERR")));
        Assert.Equal("1,23", Display(new FieldBindingValue.Text("1,23")));
        Assert.Equal(0, calls);
        Assert.Equal("empty", Display(new FieldBindingValue.Number(null)));
        Assert.Equal("1,23", Display(new FieldBindingValue.Number(1.234)));
        Assert.Equal(2, calls);
        var left = new Meter(new FieldBindingValue.Number(1.234), "left");
        var right = new Meter(new FieldBindingValue.Text("1,23"), "right");
        var comparison = selected.CompareStructure(left, right);
        Assert.Equal(0, left.Reads);
        Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(2, calls);
        var view = comparison.Project();
        var settings = new RenderConfiguration { Presentation = presentation };
        Assert.Contains("1,23", view.RenderMarkdown(Context, settings));
        Assert.Contains("1,23", view.RenderHtml(Context, settings));
        Assert.Equal(1, left.Reads);
        Assert.Equal(1, right.Reads);
        Assert.Single(selected.CompareStructure(new(null, ""), new(new FieldBindingValue.Number(null), "")).Changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Field_rules_survive_qualification_and_only_affect_selected_fields(bool reflection)
    {
        var source = Source(reflection);
        var extension = Numeric(source).WithComparer(Name, StringComparer.OrdinalIgnoreCase);
        var catalog = FilterReport.CreateFieldCatalog().Extend(extension, report => new Meter(null, report.Rows[0].Name));
        var selected = catalog.Prepare(new FieldSelection(Name));
        var before = new FilterReport([new FilterRow("A", 0)]);
        var after = new FilterReport([new FilterRow("a", 0)]);
        Assert.False(selected.CompareStructure(before, after).HasChanges);
        Assert.True(source.Prepare(new FieldSelection(Name)).CompareStructure(new(null, "A"), new(null, "a")).HasChanges);
        var display = catalog.CreatePresentation(FieldFormat.For<string>(Name, (v, _) => "meter=" + v));
        var value = Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(after)));
        Assert.Equal("meter=a", value.GetDisplayValue(Context, display));
        Assert.True(catalog.TryGetField(Reading, out var field));
        Assert.True(field.IsNumeric);
    }

    [Fact]
    public void Invalid_or_ambiguous_bindings_fail_before_opening_inputs()
    {
        var catalog = Numeric(Source(false));
        var format = FieldFormat.For<string>(Name, (v, _) => v);
        Assert.Throws<ArgumentException>(() => Numeric(catalog));
        Assert.Throws<ArgumentException>(() => catalog.WithComparer(Reading, StringComparer.Ordinal));
        Assert.Throws<ArgumentException>(() => catalog.WithComparer(Name, StringComparer.Ordinal)
            .WithComparer(Name, StringComparer.OrdinalIgnoreCase));
        Assert.Throws<ArgumentException>(() => catalog.WithVariantComparer(Reading, EqualityComparer<decimal>.Default,
            EqualityComparer<FieldBindingValue?>.Default));
        Assert.Throws<ArgumentException>(() => catalog.CreatePresentation(format, format));
        Assert.Throws<ArgumentException>(() => catalog.CreatePresentation(FieldFormat.For<int>(Name, (_, _) => "")));
        Assert.Throws<ArgumentException>(() => catalog.CreatePresentation(FieldFormat.Variant<FieldBindingValue?, int>(
            Reading, (_, _) => "", (_, _) => "")));
        Assert.Throws<ArgumentException>(() => catalog.CreatePresentation(FieldFormat.For<string>(
            new(new("unknown"), Name.FieldId), (_, _) => "")));
    }
}
