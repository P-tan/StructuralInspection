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
}
