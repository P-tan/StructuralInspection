using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogMetadataProbeRoot
{
    public IReadOnlyList<CatalogMetadataProbePeak> Peaks
        => throw new InvalidOperationException("Catalog must not read data.");
    public IReadOnlyDictionary<string, CatalogMetadataProbePeak> Map
        => throw new InvalidOperationException("Catalog must not read data.");
    public IReadOnlyList<double> Signal
        => throw new InvalidOperationException("Catalog must not read data.");
    public IReadOnlySet<int> Set
        => throw new InvalidOperationException("Catalog must not read data.");
}

public sealed record CatalogMetadataProbePeak(
    [property: InspectionKey] int Id,
    [property: InspectionId("area")] double Area);

public sealed class V4CatalogMetadataProbeTests
{
    [Fact]
    public void Generated_descriptor_exposes_declared_collection_and_member_metadata_without_values()
    {
        // Test-harness discovery only; actual product entry point will be
        // generated and typed. This does not establish Native AOT compatibility.
        var storage = typeof(GeneratedInspectionExtensions)
            .GetNestedType("ConfiguredSchemas", BindingFlags.NonPublic)!;
        var field = Assert.Single(storage.GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(f=>f.FieldType == typeof(GeneratedSchema<CatalogMetadataProbeRoot>)));
        var descriptor = Assert.IsType<GeneratedSchema<CatalogMetadataProbeRoot>>(field.GetValue(null));
        var root = descriptor.DescribeForCatalogProbe();
        Assert.Equal("object", root.Kind);
        Assert.Equal(typeof(CatalogMetadataProbeRoot), root.DeclaredType);
        Assert.Equal(4, root.Members.Count);
        var peaks = root.Members.Single(m=>m.Id == "Peaks").Shape();
        Assert.Equal("keyed-sequence", peaks.Kind);
        Assert.Equal(typeof(int), peaks.KeyType);
        var element = peaks.Element!();
        Assert.Equal(typeof(CatalogMetadataProbePeak), element.DeclaredType);
        Assert.Equal("scalar", element.Members.Single(m=>m.Id == "area").Shape().Kind);
        Assert.Equal(typeof(double), element.Members.Single(m=>m.Id == "area").Shape().DeclaredType);

        var map = root.Members.Single(m=>m.Id == "Map").Shape();
        Assert.Equal("map", map.Kind);
        Assert.Equal(typeof(string), map.KeyType);
        Assert.Equal(typeof(CatalogMetadataProbePeak), map.Element!().DeclaredType);
        var signal = root.Members.Single(m=>m.Id == "Signal").Shape();
        Assert.Equal("sequence", signal.Kind);
        Assert.Null(signal.KeyType);
        Assert.Equal(typeof(double), signal.Element!().DeclaredType);
        var set = root.Members.Single(m=>m.Id == "Set").Shape();
        Assert.Equal("set", set.Kind);
        Assert.Equal(typeof(int), set.KeyType);
        Assert.Equal(typeof(int), set.Element!().DeclaredType);
    }
}
