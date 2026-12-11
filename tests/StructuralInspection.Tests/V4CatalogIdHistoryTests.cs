using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4CatalogIdHistoryTests
{
    private static CatalogManifest Manifest(params string[] ids)
        =>new("method",[ ..ids.Select(id=>new CatalogFieldContract(id,new("double",false),[])) ]);

    [Fact]
    public void Historical_removal_reserves_id_even_when_old_release_is_no_longer_supported()
    {
        var released=new[]{Manifest("area","height"),Manifest("height"),Manifest("height","width")};
        var candidate=Manifest("area","height","width");
        // Latest-release comparison alone considers a new field compatible.
        Assert.Empty(released[^1].CheckCompatibility(candidate));
        Assert.Equal(new CatalogIdHistory.Reuse("area",3),
            Assert.Single(CatalogIdHistory.FindReusedIds(released,candidate)));
        Assert.Empty(CatalogIdHistory.FindReusedIds(released,Manifest("height","width","volume")));
    }

    [Fact]
    public void Historical_reappearance_is_reported_even_if_candidate_has_removed_it_again()
    {
        var released=new[]{Manifest("area"),Manifest(),Manifest("area","height"),Manifest("height")};
        Assert.Equal(new CatalogIdHistory.Reuse("area",2),
            Assert.Single(CatalogIdHistory.FindReusedIds(released,Manifest("height"))));
    }

    [Fact]
    public void Continuously_present_ids_and_case_distinct_ids_are_not_reuse()
    {
        var released=new[]{Manifest("area","height"),Manifest("height"),Manifest("height","Area")};
        Assert.Empty(CatalogIdHistory.FindReusedIds(released,Manifest("height","Area")));
        Assert.Empty(CatalogIdHistory.FindReusedIds([],Manifest("area")));
        Assert.Empty(CatalogIdHistory.FindReusedIds([Manifest("area")],Manifest()));
        Assert.Empty(CatalogIdHistory.FindReusedIds([Manifest("area")],Manifest("area")));
        Assert.Throws<ArgumentException>(()=>CatalogIdHistory.FindReusedIds(
            [new CatalogManifest("another",[])],Manifest("area")));
    }
}
