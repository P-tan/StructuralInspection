using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("analysis"), GenerateInspection]
public sealed partial class CatalogSample
{
    private CatalogSample() => throw new InvalidOperationException();

    [InspectionId("a/µ"), FieldId("auto:m:Previous"), Display(Name = "Readings")]
    public IReadOnlyList<CatalogMeasurement> Rows => throw new InvalidOperationException();

    public IReadOnlyDictionary<string, int?> Map => throw new InvalidOperationException();

    [InspectionIgnore]
    public string Ignored => throw new InvalidOperationException();
}

public sealed record CatalogMeasurement(double Area, [property: FieldId("fixed")] int Count);

public static partial class CatalogContainer
{
    [GenerateFieldCatalog("only")]
    public readonly partial record struct @event(int Value);
}

[GenerateFieldCatalog("invalid")]
public sealed partial record CatalogCollision([property: FieldId("auto:m:Rows/e")] int Count, int[] Rows);

public sealed class FieldCatalogTests
{
    private static readonly PresentationContext En = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    private static readonly PresentationContext Ja = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Definitions_use_effective_schema_without_values(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<CatalogSample>(new("analysis"))
            : CatalogSample.CreateFieldCatalog();
        Assert.Equal(new CatalogId("analysis"), catalog.Id);
        Assert.False(catalog.IsRecursive);
        var fields = catalog.GetDescendants().ToArray();
        Assert.Equal(new[] { "auto:m:Map", "auto:m:Map/k", "auto:m:Map/e", "auto:m:Previous",
            "auto:m:a%2F%C2%B5/e", "auto:m:a%2F%C2%B5/e/m:Area", "fixed" },
            fields.Select(f => f.Reference.FieldId.Value));
        var map = fields[0];
        Assert.Null(map.Parent);
        Assert.Equal(FieldKind.Repeated, map.Kind);
        Assert.Null(map.ValueType);
        Assert.Equal("キー", fields[1].GetDisplayName(Ja));
        Assert.Equal(typeof(string), fields[1].ValueType);
        Assert.Equal(typeof(int?), fields[2].ValueType);
        Assert.Equal(map.Reference, fields[2].Parent);
        var rows = fields[3];
        Assert.Null(rows.Parent);
        Assert.Equal("Readings", rows.GetDisplayName(En));
        var element = fields[4];
        Assert.Equal(FieldKind.Group, element.Kind);
        Assert.Equal(rows.Reference, element.Parent);
        Assert.True(catalog.TryGetField(new(new("analysis"), new("fixed")), out var count));
        Assert.Same(fields[6], count);
        Assert.Equal(element.Reference, count.Parent);
        Assert.Equal(FieldKind.Scalar, count.Kind);
        Assert.Equal(typeof(int), count.ValueType);
        Assert.Equal("Count", count.GetDisplayName(Ja));
        Assert.False(catalog.TryGetField(new(new("other"), new("fixed")), out var missing));
        Assert.Null(missing);
        Assert.False(catalog.TryGetField(new(catalog.Id, new("unknown")), out _));
        if (catalog.GetDescendants() is IList<FieldDefinition> list)
        {
            Assert.Throws<NotSupportedException>(() => list.Clear());
            Assert.Throws<NotSupportedException>(() => list[0] = element);
        }
        Assert.Empty(catalog.GetDescendants(maxDepth: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = catalog.GetDescendants(maxDepth: -1); });
        Assert.Equal(new[] { map.Reference, rows.Reference },
            catalog.GetDescendants(maxDepth: 1).Select(f => f.Reference));
        Assert.Equal(fields.Take(5).Select(f => f.Reference),
            catalog.GetDescendants(maxDepth: 2).Select(f => f.Reference));
        Assert.Equal(fields.Select(f => f.Reference), catalog.GetDescendants(maxDepth: 3).Select(f => f.Reference));
        Assert.Equal(rows.Reference.FieldId.Value,
            Assert.Single(catalog.Plan.Fields, f => f.Id == "fixed").Steps.Single(s => s.Scope != null).Scope);
    }

    [Fact]
    public void Configuration_changes_both_catalogs_without_mutating_the_default()
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<CatalogSample>().Member(x => x.Map).Ignore();
        var options = builder.Build();
        var configured = CatalogSample.CreateFieldCatalog(options);
        Assert.Equal(4, configured.GetDescendants().Count());
        Assert.Equal(configured.GetDescendants().Select(f => f.Reference),
            ReflectionInspection.CreateFieldCatalog<CatalogSample>(configured.Id, options).GetDescendants().Select(f => f.Reference));
        Assert.Equal(7, CatalogSample.CreateFieldCatalog().GetDescendants().Count());
    }

    [Fact]
    public void Generated_nested_record_without_inspection_extensions()
    {
        var field = Assert.Single(CatalogContainer.@event.CreateFieldCatalog().GetDescendants());
        Assert.Equal(new FieldReference(new("only"), new("auto:m:Value")), field.Reference);
        Assert.DoesNotContain(typeof(GeneratedInspectionExtensions).GetMethods(),
            m => m.GetParameters().FirstOrDefault()?.ParameterType == typeof(CatalogContainer.@event));
    }

    [Fact]
    public void Duplicate_explicit_and_automatic_ids_fail_at_catalog_creation()
    {
        Assert.Throws<ArgumentException>(() => CatalogCollision.CreateFieldCatalog());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.CreateFieldCatalog<CatalogCollision>(new("invalid")));
    }
}
