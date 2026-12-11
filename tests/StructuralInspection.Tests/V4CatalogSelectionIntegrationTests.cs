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

    private static CatalogSelectionProbe Catalog(InspectionOptions options, bool reflection)
        => new(reflection ? ReflectionInspection.DescribeEffectiveCatalogForProbe<CatalogSelectionRoot>(options)
            : Schema().DescribeEffectiveCatalogForProbe(options));

    private static InspectionNode Inspect(CatalogSelectionRoot root, InspectionOptions options, bool reflection)
        => reflection ? ReflectionInspection.InspectDeferredForProbe(root, options)
            : Schema().InspectDeferredForProbe(root, options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prepared_nested_selection_and_comparison_share_the_actual_lazy_nodes(bool reflection)
    {
        CatalogSelectionCounts.Reset();
         var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var catalog=Catalog(options,reflection);
        const string outer="auto:m:Buckets";
        const string inner="auto:m:Buckets/e/m:Rows";
        const string field=inner+"/e/m:Area";
        var plan=catalog.Prepare(field,new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"a"),
            new CatalogSelectionProbe.Binding.ByKey(inner,typeof(string),"X"));
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas+CatalogSelectionCounts.Other);
        var left=Inspect(Root(1),options,reflection);
        var right=Inspect(Root(10),options,reflection);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selected_logical_comparison_reuses_nodes_and_projects_without_reading_other_fields(bool reflection)
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var catalog=Catalog(options,reflection);
        const string scope="auto:m:Rows";
        var plan=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.All(scope));
        var before=new CatalogSelectionRoot
        {
            Buckets=new Dictionary<string,CatalogSelectionBucket>(),
            Rows=[new("a",1),new("b",2),new("c",3)]
        };
        var after=new CatalogSelectionRoot
        {
            Buckets=new Dictionary<string,CatalogSelectionBucket>(),
            Rows=[new("B",20),new("A",1),new("d",4)]
        };
        CatalogSelectionCounts.Reset();
        var left=Inspect(before,options,reflection);
        var right=Inspect(after,options,reflection);
        var actual=plan.CompareSelected(left,right);
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas+CatalogSelectionCounts.Other);
        var changes=actual.Changes.ToArray();
        Assert.Equal(4,changes.Length);
        Assert.Single(changes.OfType<Change.Removed>());
        Assert.Single(changes.OfType<Change.Added>());
        Assert.Single(changes.OfType<Change.Reordered>());
        var modified=Assert.Single(changes.OfType<Change.Modified>());
        var selected=plan.Read(right).Single(x=>x.Node is InspectionNode.Scalar { Value: 20 });
        Assert.Same(selected.Node,modified.After);
        Assert.Equal(selected.Path,modified.Path);
        var projection=ProjectionEngine.ProjectDeferredForProbe(actual,false);
        _=projection.Changes;
        Assert.Equal(6,CatalogSelectionCounts.Keys);
        Assert.Equal(6,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        // No unselected root member is inspected even by complete projection.
        var materialized=actual.Materialize();
        Assert.Equal(changes,materialized.Changes.ToArray());
        var one=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByKey(scope,typeof(string),"d"));
        Assert.IsType<Change.Added>(Assert.Single(one.CompareSelected(left,right).Changes));
        Assert.Equal(CatalogSelectionProbe.Status.Missing,Assert.Single(one.Read(left)).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Multiple_selected_fields_share_their_prefix_and_validate_duplicate_bindings(bool reflection)
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var catalog=Catalog(options,reflection);
        const string scope="auto:m:Rows";
        var area=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.All(scope));
        var id=catalog.Prepare(scope+"/e/m:Id",new CatalogSelectionProbe.Binding.All(scope));
        var same=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByKey(scope,typeof(string),"x"));
        CatalogSelectionCounts.Reset();
        var left=Inspect(Root(1),options,reflection);
        var right=Inspect(Root(10),options,reflection);
        Assert.Throws<ArgumentException>(()=>CatalogSelectionProbe.PreparedSelection.CompareSelected(left,right,[area,same]));
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas);
        var actual=CatalogSelectionProbe.PreparedSelection.CompareSelected(left,right,[area,id]);
        Assert.Single(actual.Changes);
        _=ProjectionEngine.ProjectDeferredForProbe(actual,false).Changes;
        Assert.Equal(4,CatalogSelectionCounts.Keys);
        Assert.Equal(4,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        var equivalent=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByKey(scope,typeof(string),"X"));
        var duplicate=CatalogSelectionProbe.PreparedSelection.CompareSelected(left,right,[same,equivalent]);
        Assert.Throws<ArgumentException>(()=>duplicate.Changes.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sparse_positional_comparison_preserves_original_indices_and_skips_unselected_rows(bool reflection)
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Positional();
        var options=builder.Build();
        var catalog=Catalog(options,reflection);
        const string scope="auto:m:Rows";
        var plan=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByIndex(scope,2));
        var second=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByIndex(scope,4));
        CatalogSelectionCounts.Reset();
        var before=new CatalogSelectionRoot
        {
            Buckets=new Dictionary<string,CatalogSelectionBucket>(),
            Rows=[new("0",0),new("1",1),new("2",2),new("3",3),new("4",4)]
        };
        var after=new CatalogSelectionRoot
        {
            Buckets=new Dictionary<string,CatalogSelectionBucket>(),
            Rows=[new("0",0),new("1",1),new("2",20)]
        };
        var left=Inspect(before,options,reflection);
        var right=Inspect(after,options,reflection);
        var actual=CatalogSelectionProbe.PreparedSelection.CompareSelected(left,right,[plan,second]);
        var changes=actual.Changes.ToArray();
        Assert.Equal(2,changes.Length);
        var modified=Assert.IsType<Change.Modified>(changes[0]);
        Assert.Equal(2,Assert.IsType<PathSegment.Index>(modified.Path.Parent!.LastSegment).Position);
        var removed=Assert.IsType<Change.Removed>(changes[1]);
        Assert.Equal(4,Assert.IsType<PathSegment.Index>(removed.Path.LastSegment).Position);
        Assert.True(actual.After.TryGetNode(modified.Path,out var located));
        Assert.Same(modified.After,located);
        Assert.True(actual.Before.TryGetNode(removed.Path,out _));
        Assert.False(actual.After.TryGetNode(removed.Path,out _));
        var unselected=InspectionPath.Root.Append(new PathSegment.Member("Rows")).Append(new PathSegment.Index(0));
        Assert.False(actual.Before.TryGetNode(unselected,out _));
        var source=Assert.Single(ProjectionSource.From(actual.ProjectionRoot).EnumerateChildren(false));
        var rows=source.EnumerateChildren(false).ToArray();
        Assert.Equal(2,rows[0].BeforeIndex);
        Assert.Equal(2,rows[0].AfterIndex);
        Assert.Equal(4,rows[1].BeforeIndex);
        Assert.Null(rows[1].AfterIndex);
        Assert.Equal(changes,actual.Before.Diff(actual.After).ToArray());
        Assert.Equal(changes,actual.Materialize().Changes.ToArray());
        _=ProjectionEngine.ProjectDeferredForProbe(actual,false).Changes;
        Assert.Equal(3,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Other);
        Assert.Equal(CatalogSelectionProbe.Status.Missing,Assert.Single(second.Read(right)).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_key_and_value_selection_share_identity_and_distinct_logical_paths(bool reflection)
    {
        var options=InspectionOptions.Empty;
        var catalog=Catalog(options,reflection);
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        var keys=catalog.Prepare(outer+"/k",new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"a"));
        var area=catalog.Prepare(inner+"/e/m:Area",new CatalogSelectionProbe.Binding.ByKey(outer,typeof(string),"a"),
            new CatalogSelectionProbe.Binding.ByKey(inner,typeof(string),"x"));
        CatalogSelectionCounts.Reset();
        var left=Inspect(Root(1),options,reflection);
        var right=Inspect(Root(10),options,reflection);
        var actual=CatalogSelectionProbe.PreparedSelection.CompareSelected(left,right,[keys,area]);
        var modified=Assert.IsType<Change.Modified>(Assert.Single(actual.Changes));
        Assert.Same(Assert.Single(area.Read(right)).Node,modified.After);
        var segments=modified.Path.ToArray();
        Assert.Equal("e",Assert.IsType<PathSegment.Member>(segments[2]).Id);
        Assert.True(actual.After.TryGetNode(modified.Path,out var located));
        Assert.Same(modified.After,located);
        var root=Assert.IsType<InspectionNode.Group>(actual.After);
        var map=Assert.IsType<InspectionNode.Group>(Assert.Single(root.Children));
        var entry=Assert.IsType<InspectionNode.Group>(Assert.Single(map.Children));
        Assert.Equal("A",Assert.IsType<InspectionNode.Scalar>(entry.Children[0]).Value);
        Assert.Equal("k",Assert.IsType<PathSegment.Member>(entry.Children[0].Segment).Id);
        Assert.Equal("e",Assert.IsType<PathSegment.Member>(entry.Children[1].Segment).Id);
        _=ProjectionEngine.ProjectDeferredForProbe(actual,false).Changes;
        Assert.Equal(4,CatalogSelectionCounts.Keys);
        Assert.Equal(2,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        var original=Assert.Single(area.Read(right));
        Assert.True(right.TryGetNode(original.Path,out var originalNode));
        Assert.Same(original.Node,originalNode);
        Assert.Equal(0,CatalogSelectionCounts.Other);
        Assert.Equal(2,CatalogSelectionCounts.Areas);
        var keyOnly=keys.CompareSelected(left,right);
        Assert.Empty(keyOnly.Changes);
        var absent=new CatalogSelectionRoot { Buckets=new Dictionary<string,CatalogSelectionBucket>(StringComparer.OrdinalIgnoreCase),Rows=[] };
        var added=CatalogSelectionProbe.PreparedSelection.CompareSelected(Inspect(absent,options,reflection),right,[keys,area]);
        Assert.IsType<Change.Added>(Assert.Single(added.Changes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Effective_options_change_the_catalog_without_reading_values(bool reflection)
    {
        CatalogSelectionCounts.Reset();
         var builder=InspectionOptions.CreateBuilder();
        builder.For<CatalogSelectionRow>().Positional().Member(x=>x.Other).Ignore();
        var options=builder.Build();
        var catalog=Catalog(options,reflection);
        const string scope="auto:m:Rows";
        Assert.DoesNotContain(catalog.Fields,x=>x.Id==scope+"/e/m:Other");
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(scope+"/e/m:Area",
            new CatalogSelectionProbe.Binding.ByKey(scope,typeof(string),"x")));
        var plan=catalog.Prepare(scope+"/e/m:Area",new CatalogSelectionProbe.Binding.ByIndex(scope,1));
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Areas);
        var result=Assert.Single(plan.Read(Inspect(Root(1),options,reflection)));
        Assert.Equal(2,Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(1,CatalogSelectionCounts.Areas);
        Assert.Equal(0,CatalogSelectionCounts.Keys+CatalogSelectionCounts.Other);
    }
}
