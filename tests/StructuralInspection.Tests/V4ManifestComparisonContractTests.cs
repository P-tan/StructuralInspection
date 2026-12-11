using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4ManifestComparisonContractTests
{
    private static CatalogManifest Manifest(string? id)=>new("method",[
        new CatalogFieldContract("area",new("double",false,meaningId:"area-v1",comparisonId:id),[])
    ]);

    [Fact]
    public void Declared_value_comparison_change_is_a_contract_change()
    {
        var before=Manifest("exact-v1");
        var after=Manifest("bucket-v1");
        Assert.Equal(new CatalogManifest.Difference(CatalogManifest.DifferenceKind.ValueContract,"area"),
            Assert.Single(before.CheckCompatibility(after)));
        Assert.Empty(before.CheckCompatibility(Manifest("exact-v1")));
        Assert.NotEmpty(Manifest(null).CheckCompatibility(before));
        Assert.NotEmpty(before.CheckCompatibility(Manifest(null)));
        Assert.Throws<ArgumentException>(()=>Manifest(" "));
    }

    [Fact]
    public void Snapshot_v2_roundtrips_comparison_contract_and_v1_remains_readable()
    {
        var baseline=CatalogManifestSnapshot.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","field-catalog-v1.json")));
        Assert.All(baseline.Fields,f=>Assert.Null(f.Value.ComparisonId));
        Assert.Empty(baseline.CheckCompatibility(CatalogManifestSnapshot.Read(CatalogManifestSnapshot.Write(baseline))));
        var manifest=Manifest("exact-v1");
        var json=CatalogManifestSnapshot.Write(manifest);
        Assert.Contains("\"formatVersion\": 2",json);
        Assert.Contains("\"comparisonId\": \"exact-v1\"",json);
        Assert.Empty(manifest.CheckCompatibility(CatalogManifestSnapshot.Read(json)));
        Assert.Throws<FormatException>(()=>CatalogManifestSnapshot.Read(json.Replace("\"formatVersion\": 2","\"formatVersion\": 1",StringComparison.Ordinal)));
        Assert.Throws<FormatException>(()=>CatalogManifestSnapshot.Read(json.Replace("\"comparisonId\": \"exact-v1\",","",StringComparison.Ordinal)));
    }
}
