using StructuralInspection.V3;
using Xunit;
using Node=StructuralInspection.V3.InspectionNode;
using Segment=StructuralInspection.V3.PathSegment;
using Delta=StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionEngineTests
{
    private static Node.Scalar Value(string id,int value)=>Node.Scalar.Create(new Segment.Member(id),value);
    private static Node.Group Group(string id,params Node[] children)=>new(new Segment.Member(id),GroupKind.Object,[..children]);
    private static Node.Group Root(params Node[] children)=>new(Segment.Root.Instance,GroupKind.Object,[..children]);
    private static string Id(ProjectionOrigin origin)=>Assert.IsType<Segment.Member>(origin.Node.Segment).Id;

    [Fact]
    public void Single_projection_preserves_original_order_and_nested_flatten_names()
    {
        var root=Root(Value("Z",0),Group("Outer",Value("Y",1),Group("Inner",Value("X",2))),Value("A",3));
        var projected=ProjectionEngine.Project(root,origin=>origin.Node.Segment is Segment.Member m?m.Id switch
        {
            "Outer"=>new(Flatten:true,ComposeName:true,Separator:"/"),
            "Inner"=>new(Flatten:true,ComposeName:true,Separator:":"),
            "A"=>new(Order:0),
            _=>new ProjectionRule()
        }:new ProjectionRule())!;
        Assert.Equal(new[]{"A","Z","Y","X"},projected.Children.Select(x=>Id(x.Origin)).ToArray());
        var leaf=projected.Children[3];
        Assert.Equal(new[]{"Outer","Inner","X"},leaf.Name.Select(x=>Assert.IsType<Segment.Member>(x.Segment).Id).ToArray());
        Assert.Equal(new[]{"","/",":"},leaf.Name.Select(x=>x.Separator).ToArray());
        Assert.Equal(3,leaf.Origin.Path.Count);
        Assert.True(root.TryGetNode(leaf.Origin.Path,out var original));
        Assert.Same(original,leaf.Origin.Node);
        Assert.Equal(3,leaf.Index);
    }

    [Fact]
    public void Comparison_asymmetric_filter_preserves_alignment_and_visibility()
    {
        var b=Root(Value("A",1),Value("B",2),Value("Stable",0));
        var a=Root(Value("A",3),Value("B",4),Value("Stable",0));
        var comparison=b.Compare(a);
        ProjectionRule HideB(ProjectionOrigin origin)=>origin.Node.Segment is Segment.Member {Id:"B"}?new(Ignore:true):new();
        ProjectionRule HideBoth(ProjectionOrigin origin)=>origin.Node.Segment is Segment.Member?new(Ignore:true):new();
        var projected=ProjectionEngine.Project(comparison,true,HideB);
        Assert.Equal(new[]{"A"},projected.Before!.Children.Select(x=>Id(x.Origin)).ToArray());
        Assert.Equal(new[]{"A","B"},projected.After!.Children.Select(x=>Id(x.Origin)).ToArray());
        Assert.Same(projected.Before.Children[0].Source,projected.After.Children[0].Source);
        Assert.Equal(new[]{ProjectionVisibility.Visible,ProjectionVisibility.PartiallyVisible},projected.Changes.Select(x=>x.Visibility).ToArray());
        var hidden=ProjectionEngine.Project(comparison,true,HideBoth,HideBoth);
        Assert.All(hidden.Changes,x=>Assert.Equal(ProjectionVisibility.Hidden,x.Visibility));
        Assert.Same(comparison.Changes[0],hidden.Changes[0].Change);
        Assert.Equal(3,ProjectionEngine.Project(comparison,false).After!.Children.Length);
    }

    [Fact]
    public void Added_group_can_be_flattened_without_inventing_changes_and_empty_groups_survive()
    {
        var b=Root();
        var a=Root(Group("New",Value("Keep",1),Value("Hide",2),Group("Empty")));
        var comparison=b.Compare(a);
        var projected=ProjectionEngine.Project(comparison,true,afterRules:origin=>origin.Node.Segment is Segment.Member m?m.Id switch
        {
            "New"=>new(Flatten:true),
            "Hide"=>new(Ignore:true),
            "Empty"=>new(Flatten:true),
            _=>new ProjectionRule()
        }:new ProjectionRule());
        Assert.Empty(projected.Before!.Children);
        Assert.Equal(new[]{"Keep","Empty"},projected.After!.Children.Select(x=>Id(x.Origin)).ToArray());
        var change=Assert.Single(projected.Changes);
        Assert.IsType<Delta.Added>(change.Change);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,change.Visibility);
        Assert.All(projected.After.Children,x=>Assert.Same(change.Change,x.Source.RelatedChange));
        Assert.Empty(projected.After.Children[1].Children);
    }

    [Fact]
    public void Invalid_flatten_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(()=>ProjectionEngine.Project(Root(Value("A",1)),
            origin=>origin.Node.Segment is Segment.Member?new(Flatten:true):new()));
    }
}
