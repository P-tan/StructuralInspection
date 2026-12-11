using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4DeferredProjectionProbeTests
{
    [Fact]
    public void Added_boundary_remains_unread_until_expansion_or_exact_visibility()
    {
        // Use a dedicated source fixture to avoid sharing the getter counter
        // with another xUnit test class running in parallel.
        var reads=0;
        var peaks=new InspectionNode.Group(new PathSegment.Member("Peaks"),GroupKind.Object,
            [InspectionNode.Group.DeferredSequence(new PathSegment.Member("Rows"),3,
                i=>InspectionNode.Group.DeferredObjectForProbe(new PathSegment.Index(i),
                    [new PathSegment.Member("Area")],_=>{
                        reads++;
                        return InspectionNode.Scalar.Create(new PathSegment.Member("Area"),(double)(i+1));
                    },typeof(MemoProbePeak)),typeof(IReadOnlyList<MemoProbePeak>))]);
        var before=new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,[]);
        var after=new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,[peaks]);
        var comparison=SnapshotComparison.CompareDeferredForProbe(before,after).Materialize();
        var added=Assert.IsType<Change.Added>(Assert.Single(comparison.Changes));
        ProjectionRule Rules(ProjectionOrigin origin)=>origin.Node.Segment is PathSegment.Member {Id:"Area"}
            && origin.Path.Any(s=>s is PathSegment.Index {Position:1})?new(Ignore:true):new();
        var projected=ProjectionEngine.ProjectDeferredForProbe(comparison,true,afterRules:Rules);
        var root=Assert.IsType<ProjectedNode>(projected.After);
        Assert.Equal(0,reads);
        var boundary=Assert.Single(root.Children);
        Assert.Same(added,boundary.DirectChange);
        Assert.Equal(0,reads);
        Assert.Contains("deferred",InspectionDebugView.Projected(boundary));
        Assert.Equal(0,reads);
        var rows=Assert.Single(boundary.Children);
        var first=rows.Children.First();
        Assert.Equal(0,reads);
        var area=Assert.Single(first.Children);
        Assert.Equal(1d,area.Value);
        Assert.Same(added,area.Source.RelatedChange);
        Assert.Equal(1,reads);
        Assert.Same(area,Assert.Single(first.Children));
        Assert.Equal(1,reads);
        var coverage=Assert.Single(projected.Changes);
        Assert.Same(added,coverage.Change);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,coverage.Visibility);
        Assert.Equal(3,reads);
        Assert.Equal(coverage,Assert.Single(projected.Changes));
        Assert.Equal(3,reads);
    }

    [Fact]
    public void Lazy_projection_matches_existing_rows_visibility_and_left_right_source_correspondence()
    {
        static InspectionNode.Scalar Scalar(string id,int value)
            =>InspectionNode.Scalar.Create(new PathSegment.Member(id),value);
        static InspectionNode.Group Group(string id,params InspectionNode[] children)
            =>new(new PathSegment.Member(id),GroupKind.Object,[..children]);
        static InspectionNode.Group Root(params InspectionNode[] children)
            =>new(PathSegment.Root.Instance,GroupKind.Object,[..children]);
        var comparison=Root(Group("Outer",Scalar("A",1),Scalar("B",2)),Scalar("Z",0))
            .Compare(Root(Group("Outer",Scalar("A",3),Scalar("B",4)),Scalar("Z",0)));
        static ProjectionRule BeforeRules(ProjectionOrigin origin)
            =>origin.Node.Segment is PathSegment.Member {Id:"Outer"}?new(Flatten:true,ComposeName:true,Separator:"/"):new();
        static ProjectionRule AfterRules(ProjectionOrigin origin)
            =>origin.Node.Segment is PathSegment.Member {Id:"B"}?new(Ignore:true):new();
        var eager=ProjectionEngine.Project(comparison,true,BeforeRules,AfterRules);
        var lazy=ProjectionEngine.ProjectDeferredForProbe(comparison,true,BeforeRules,AfterRules);
        Assert.Equal(Rows(eager.Before!),Rows(lazy.Before!));
        Assert.Equal(Rows(eager.After!),Rows(lazy.After!));
        Assert.Equal(eager.Changes,lazy.Changes);
        var b=lazy.Before!.ChildArray[0];
        var a=lazy.After!.ChildArray[0].ChildArray[0];
        Assert.Same(b.Source,a.Source);

        static string[] Rows(ProjectedNode root)
            =>root.EnumerateRows().Select(row=>string.Join("|",
                row.Depth,row.Node.Origin.Path,row.Node.Role,row.Node.Index,
                string.Join("/",row.Node.Name.Select(part=>part.Segment.ToString())))).ToArray();
    }

    [Fact]
    public void Hidden_added_boundary_is_not_expanded_even_for_exact_visibility()
    {
        int reads=0;
        var child=InspectionNode.Group.DeferredSequence(new PathSegment.Member("Hidden"),128,
            i=>{reads++;return InspectionNode.Scalar.Create(new PathSegment.Index(i),i);},typeof(int[]));
        var before=new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,[]);
        var after=new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,[child]);
        var comparison=SnapshotComparison.CompareDeferredForProbe(before,after).Materialize();
        int rules=0;
        var projected=ProjectionEngine.ProjectDeferredForProbe(comparison,true,afterRules:origin=>
        {
            rules++;
            return origin.Node.Segment is PathSegment.Member {Id:"Hidden"}?new(Ignore:true):new();
        });
        Assert.Empty(projected.After!.Children);
        Assert.Equal(0,reads);
        Assert.Equal(2,rules);
        Assert.Equal(ProjectionVisibility.Hidden,Assert.Single(projected.Changes).Visibility);
        Assert.Equal(0,reads);
        Assert.Equal(2,rules);
    }

    [Fact]
    public void Exact_visibility_does_not_repeat_rules_or_replace_rows()
    {
        static InspectionNode.Group Root(int n)=>new(PathSegment.Root.Instance,GroupKind.Object,
            [new InspectionNode.Group(new PathSegment.Member("Group"),GroupKind.Object,
                [InspectionNode.Scalar.Create(new PathSegment.Member("Value"),n)])]);
        var comparison=Root(1).Compare(Root(2));
        int beforeRules=0,afterRules=0;
        var projected=ProjectionEngine.ProjectDeferredForProbe(comparison,true,
            _=>{Interlocked.Increment(ref beforeRules);return new();},
            _=>{Interlocked.Increment(ref afterRules);return new();});
        var after=Assert.Single(Assert.Single(projected.After!.Children).Children);
        Assert.Equal(3,afterRules);
        Assert.Equal(ProjectionVisibility.Visible,Assert.Single(projected.Changes).Visibility);
        Assert.Equal(3,beforeRules);
        Assert.Equal(3,afterRules);
        Assert.Same(after,Assert.Single(Assert.Single(projected.After.Children).Children));
        _=projected.Changes;
        Assert.Equal(3,afterRules);
    }

    [Fact]
    public void Reorder_visibility_is_independent_of_side_expansion_order()
    {
        var policy=InspectionIdentity.CreateTyped(StringComparer.Ordinal);
        InspectionNode.Group Root(params string[] keys)=>new(PathSegment.Root.Instance,
            GroupKind.KeyedSequence,keys.Select(k=>
                (InspectionNode)InspectionNode.Scalar.Create(new PathSegment.Key(k,policy),k)).ToImmutableArray(),policy);
        var comparison=Root("a","b","c").Compare(Root("b","a","c"));
        ProjectionRule HideC(ProjectionOrigin origin)
            =>origin.Node.Segment is PathSegment.Key {Value:"c"}?new(Ignore:true):new();
        var expected=ProjectionEngine.Project(comparison,true,HideC,HideC);
        var actual=ProjectionEngine.ProjectDeferredForProbe(comparison,true,HideC,HideC);
        _=actual.After!.Children.ToArray();
        Assert.Equal(expected.Changes,actual.Changes);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,Assert.Single(actual.Changes).Visibility);
    }
}
