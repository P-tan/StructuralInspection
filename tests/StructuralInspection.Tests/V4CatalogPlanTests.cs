using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogPlanRoot
{
    public required IReadOnlyDictionary<string,CatalogPlanBucket> Buckets { get; init; }
    public required IReadOnlyList<CatalogPlanRow> Rows { get; init; }
    public int Unselected=>throw new InvalidOperationException("Unselected getter.");
}
public sealed record CatalogPlanBucket(IReadOnlyList<CatalogPlanRow> Rows);
public sealed class CatalogPlanRow(string id,int area)
{
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref CatalogPlanCounts.Keys); return id; } }
    public int Area { get { Interlocked.Increment(ref CatalogPlanCounts.Areas); return area; } }
    public int Other { get { Interlocked.Increment(ref CatalogPlanCounts.Other); return 0; } }
}
internal static class CatalogPlanCounts
{
    internal static int Keys,Areas,Other;
    internal static void Reset(){Keys=0;Areas=0;Other=0;}
}

public sealed class V4CatalogPlanTests
{
    private static GeneratedSchema<CatalogPlanRoot> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<CatalogPlanRoot>));
        return Assert.IsType<GeneratedSchema<CatalogPlanRoot>>(descriptor.GetValue(null));
    }

    private static CatalogPlan<CatalogPlanRoot> Create(bool reflection,InspectionOptions? options=null)
        => reflection?ReflectionInspection.CreateCatalogPlan<CatalogPlanRoot>(options):Schema().CreateCatalogPlan(options);

    private static CatalogPlanRoot Root(int area)=>new()
    {
        Buckets=new Dictionary<string,CatalogPlanBucket>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"]=new([new("x",area),new("y",2)]),
            ["B"]=new([new("x",99)])
        },
        Rows=[new("x",area),new("y",2)]
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_selection_reuses_the_exact_bound_lazy_plan_and_domain_comparison(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogPlanRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var catalog=Create(reflection,builder.Build());
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        const string field=inner+"/e/m:Area";
        var selected=catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"a"),
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(inner,typeof(string),"X"));
        var left=catalog.Open(Root(1));
        var right=catalog.Open(Root(10));
        var comparison=catalog.Compare(left,right);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        var old=Assert.Single(selected.Read(left));
        var current=Assert.Single(selected.Read(right));
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Present,current.Status);
        Assert.Equal(10,Assert.IsType<InspectionNode.Scalar>(current.Node).Value);
        Assert.Equal(4,CatalogPlanCounts.Keys);
        Assert.Equal(2,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Other);
        Assert.Same(current.Node,Assert.Single(selected.Read(right)).Node);
        Assert.Same(left.Root,comparison.Before);
        Assert.Same(right.Root,comparison.After);
        var change=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Same(old.Node,change.Before);
        Assert.Same(current.Node,change.After);
        Assert.Equal(current.Path,change.Path);
        Assert.Equal(2,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Other);
        var other=Create(reflection,builder.Build());
        Assert.Throws<ArgumentException>(()=>selected.Read(other.Open(Root(9))));
        Assert.Throws<ArgumentException>(()=>catalog.Compare(left,other.Open(Root(9))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_null_and_map_key_are_distinct_without_evaluating_payload(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var catalog=Create(reflection);
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        var input=catalog.Open(Root(1));
        var key=catalog.Prepare(outer+"/k",new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"a"));
        var result=Assert.Single(key.Read(input));
        Assert.True(result.IsMapKey);
        Assert.Equal("A",Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        var missing=catalog.Prepare(inner+"/e/m:Area",
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"unknown"),
            new CatalogPlan<CatalogPlanRoot>.Binding.All(inner));
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Missing,Assert.Single(missing.Read(input)).Status);
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.NullAncestor,Assert.Single(key.Read(catalog.Open(null!))).Status);
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(inner+"/e/m:Area",
            new CatalogPlan<CatalogPlanRoot>.Binding.All(inner),
            new CatalogPlan<CatalogPlanRoot>.Binding.All(outer)));
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Effective_configuration_controls_fields_and_scope_before_values_are_read(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogPlanRow>().Positional();
        builder.For<CatalogPlanRow>().Member(x=>x.Other).Ignore();
        var catalog=Create(reflection,builder.Build());
        const string scope="auto:m:Rows";
        const string field=scope+"/e/m:Area";
        Assert.Contains(catalog.Fields,x=>x.Id==field && x.Type==typeof(int));
        Assert.DoesNotContain(catalog.Fields,x=>x.Id==scope+"/e/m:Other");
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(scope+"/e/m:Other",
            new CatalogPlan<CatalogPlanRoot>.Binding.All(scope)));
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(scope,typeof(string),"x")));
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,-1)));
        var selection=catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,1));
        var missing=catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,9));
        var session=catalog.Open(Root(1));
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Missing,Assert.Single(missing.Read(session)).Status);
        Assert.Equal(0,CatalogPlanCounts.Areas);
        var result=Assert.Single(selection.Read(session));
        Assert.Equal(2,Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(1,Assert.IsType<PathSegment.Index>(result.Path.ElementAt(1)).Position);
        Assert.Equal(1,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Other);
        var empty=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[]
        });
        Assert.Empty(catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.All(scope)).Read(empty));
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selected_comparison_preserves_sparse_positions_and_original_nodes(bool reflection)
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogPlanRow>().Positional();
        var catalog=Create(reflection,builder.Build());
        const string scope="auto:m:Rows";
        var first=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,2));
        var second=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,4));
        CatalogPlanCounts.Reset();
        var b=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[new("0",0),new("1",1),new("2",2),new("3",3),new("4",4)]
        });
        var a=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[new("0",0),new("1",1),new("2",20)]
        });
        var comparison=catalog.CompareSelected(b,a,[first,second]);
        Assert.Equal(0,CatalogPlanCounts.Areas);
        var changes=comparison.Changes.ToArray();
        Assert.Equal(2,changes.Length);
        var modified=Assert.IsType<Change.Modified>(changes[0]);
        var removed=Assert.IsType<Change.Removed>(changes[1]);
        Assert.Equal(2,Assert.IsType<PathSegment.Index>(modified.Path.Parent!.LastSegment).Position);
        Assert.Equal(4,Assert.IsType<PathSegment.Index>(removed.Path.LastSegment).Position);
        Assert.Same(Assert.Single(first.Read(a)).Node,modified.After);
        Assert.True(comparison.After.TryGetNode(modified.Path,out var located));
        Assert.Same(modified.After,located);
        Assert.False(comparison.After.TryGetNode(removed.Path,out _));
        Assert.False(comparison.Before.TryGetNode(InspectionPath.Root.Append(new PathSegment.Member("Rows")).Append(new PathSegment.Index(0)),out _));
        var root=ProjectionSource.From(comparison);
        var rows=Assert.Single(root.EnumerateChildren(false)).EnumerateChildren(false).ToArray();
        Assert.Equal(2,rows[0].BeforeIndex);
        Assert.Equal(2,rows[0].AfterIndex);
        Assert.Equal(4,rows[1].BeforeIndex);
        Assert.Null(rows[1].AfterIndex);
        _=comparison.Project(changesOnly:false).Changes;
        Assert.Equal(3,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Other);
        Assert.Throws<ArgumentException>(()=>catalog.CompareSelected(b,a,[first,first]));
        var all=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.All(scope));
        Assert.Throws<ArgumentException>(()=>catalog.CompareSelected(b,a,[all,first]));
    }

}
