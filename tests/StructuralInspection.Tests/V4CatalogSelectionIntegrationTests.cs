using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogSelectionRoot
{
    public required IReadOnlyDictionary<string, CatalogSelectionBucket> Buckets { get; init; }
    public required IReadOnlyList<CatalogSelectionRow> Rows { get; init; }
    public int Unselected => throw new InvalidOperationException("Unselected getter");
}
public sealed record CatalogSelectionBucket(IReadOnlyList<CatalogSelectionRow> Rows);
public sealed class CatalogSelectionRow(string id, int area)
{
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref CatalogSelectionCounts.Keys); return id; } }
    public int Area { get { Interlocked.Increment(ref CatalogSelectionCounts.Areas); return area; } }
    public int Other { get { Interlocked.Increment(ref CatalogSelectionCounts.Other); return 0; } }
}
internal static class CatalogSelectionCounts
{
    internal static int Keys, Areas, Other;
    internal static void Reset() { Keys=0; Areas=0; Other=0; }
}

public sealed class V4CatalogSelectionIntegrationTests
{
    private static GeneratedSchema<CatalogSelectionRoot> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<CatalogSelectionRoot>));
        return Assert.IsType<GeneratedSchema<CatalogSelectionRoot>>(descriptor.GetValue(null));
    }
    private static CatalogSelectionRoot Root(int area) => new()
    {
        Buckets=new Dictionary<string,CatalogSelectionBucket>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"]=new([new("x",area),new("y",2)]),
            ["B"]=new([new("x",99)])
        },
        Rows=[new("x",area),new("y",2)]
    };

    [Fact]
    public void Prepared_nested_selection_and_comparison_share_the_actual_lazy_nodes()
    {
        CatalogSelectionCounts.Reset();
        var schema=Schema();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var catalog=new CatalogSelectionProbe(schema.DescribeEffectiveCatalogForProbe(options));
        const string outer="auto:m:Buckets";
        const string inner="auto:m:Buckets/e/m:Rows";
        const string field=inner+"/e/m:Area";
        var plan=catalog.Prepare(field,new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"a"),
            new CatalogSelectionProbe.Binding.ByKey(inner,typeof(string),"X"));
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas+CatalogSelectionCounts.Other);
        var left=schema.InspectDeferredForProbe(Root(1),options);
        var right=schema.InspectDeferredForProbe(Root(10),options);
        var old=Assert.Single(plan.Read(left));
        var current=Assert.Single(plan.Read(right));
        Assert.Equal(CatalogSelectionProbe.Status.Present,current.Status);
        Assert.Equal(10,Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(current.Node).Value));
        Assert.Equal(4,CatalogSelectionCounts.Keys);
        Assert.Equal(2,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        Assert.Same(current.Node,Assert.Single(plan.Read(right)).Node);
        var comparison=SnapshotComparison.CompareDeferredForProbe(left,right);
        var change=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Same(old.Node,change.Before);
        Assert.Same(current.Node,change.After);
        Assert.Equal(current.Path,change.Path);
        Assert.Equal(2,CatalogSelectionCounts.Areas);
        Assert.Equal(4,CatalogSelectionCounts.Keys);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        var missing=catalog.Prepare(field,new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"unknown"),
            new CatalogSelectionProbe.Binding.All(inner));
        Assert.Equal(CatalogSelectionProbe.Status.Missing,Assert.Single(missing.Read(right)).Status);
        var all=catalog.Prepare(field,new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"A"),
            new CatalogSelectionProbe.Binding.All(inner));
        Assert.Equal(new[]{10,2},all.Read(right).Select(x=>(int)Assert.IsType<InspectionNode.Scalar>(x.Node).Value!));
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(field,new CatalogSelectionProbe.Binding.All(inner),
            new CatalogSelectionProbe.Binding.All(outer)));
    }

    [Fact]
    public void Effective_options_change_the_catalog_without_reading_values()
    {
        CatalogSelectionCounts.Reset();
        var schema=Schema();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Positional().Member(x=>x.Other).Ignore();
        var options=builder.Build();
        var catalog=new CatalogSelectionProbe(schema.DescribeEffectiveCatalogForProbe(options));
        const string scope="auto:m:Rows";
        Assert.DoesNotContain(catalog.Fields,x=>x.Id==scope+"/e/m:Other");
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(scope+"/e/m:Area",
            new CatalogSelectionProbe.Binding.ByKey(scope,typeof(string),"x")));
        var plan=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByIndex(scope,1));
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas);
        var result=Assert.Single(plan.Read(schema.InspectDeferredForProbe(Root(1),options)));
        Assert.Equal(2,Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(1,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Other);
    }
}
