using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4CatalogVariantManifestTests
{
    private static CatalogManifest Manifest(CatalogValueContract value)
        => new("analysis-v1",[new("auto:m:Area",value,ImmutableArray<CatalogScopeContract>.Empty)]);

    [Fact]
    public void Variant_contracts_have_order_independent_value_equality_and_immutable_snapshot()
    {
        string[] cases=["value-v1","text-ordinal-v1","error-v1"];
        var contract=new CatalogValueContract("double-v1",false,cases);
        var reordered=new CatalogValueContract("double-v1",false,cases.Reverse());
        cases[0]="changed";
        Assert.Equal(contract,reordered);
        Assert.Equal(contract.GetHashCode(),reordered.GetHashCode());
        Assert.Empty(Manifest(contract).CheckCompatibility(Manifest(reordered)));
        Assert.Equal(new CatalogValueContract("double-v1",false),
            new CatalogValueContract("double-v1",false,["value-v1"]));
    }

    [Theory]
    [InlineData("double-v2",false,"value-v1","text-v1")]
    [InlineData("double-v1",true,"value-v1","text-v1")]
    [InlineData("double-v1",false,"value-v1","error-v1")]
    [InlineData("double-v1",false,"value-v1","text-v2")]
    public void Changed_base_nullability_or_variant_semantics_are_diagnosed(string id,bool nullable,string first,string second)
    {
        var baseline=Manifest(new("double-v1",false,["value-v1","text-v1"]));
        var candidate=Manifest(new(id,nullable,[first,second]));
        var difference=Assert.Single(baseline.CheckCompatibility(candidate));
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,difference.Kind);
        Assert.Equal("auto:m:Area",difference.Field);
    }

    [Fact]
    public void Adding_or_removing_variants_is_not_silently_declared_compatible()
    {
        var basic=Manifest(new("double-v1",false));
        var variants=Manifest(new("double-v1",false,["value-v1","text-v1"]));
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,Assert.Single(basic.CheckCompatibility(variants)).Kind);
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,Assert.Single(variants.CheckCompatibility(basic)).Kind);
    }

    [Fact]
    public void Invalid_variant_contracts_are_rejected()
    {
        Assert.Throws<ArgumentException>(()=>new CatalogValueContract("double-v1",false,[]));
        Assert.Throws<ArgumentException>(()=>new CatalogValueContract("double-v1",false,["value-v1","value-v1"]));
        Assert.Throws<ArgumentException>(()=>new CatalogValueContract("double-v1",false,[" "]));
        Assert.Throws<ArgumentNullException>(()=>new CatalogValueContract("double-v1",false,[null!]));
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Base_and_storage_nullability_are_independent_contract_axes(bool basicNullable,bool storageNullable)
    {
        string[] variants=["value-v1","text-v1"];
        var contract=new CatalogValueContract("double-v1",basicNullable,variants,storageNullable);
        Assert.Equal(basicNullable,contract.Nullable);
        Assert.Equal(storageNullable,contract.StorageNullable);
        var baseline=Manifest(contract);
        Assert.Empty(baseline.CheckCompatibility(Manifest(new("double-v1",basicNullable,variants,storageNullable))));
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,Assert.Single(
            baseline.CheckCompatibility(Manifest(new("double-v1",!basicNullable,variants,storageNullable)))).Kind);
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,Assert.Single(
            baseline.CheckCompatibility(Manifest(new("double-v1",basicNullable,variants,!storageNullable)))).Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ordinary_scalar_nullability_retains_existing_default(bool nullable)
    {
        var contract=new CatalogValueContract("double-v1",nullable);
        Assert.Equal(nullable,contract.StorageNullable);
        Assert.Equal(contract,new CatalogValueContract("double-v1",nullable,storageNullable:nullable));
    }
}
