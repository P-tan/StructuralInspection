using StructuralInspection.Generated;
using Xunit;
using Node=StructuralInspection.InspectionNode;
using Segment=StructuralInspection.PathSegment;
using Delta=StructuralInspection.Change;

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
        Assert.Equal(new[]{"A","Z","Y","X"},projected.ChildArray.Select(x=>Id(x.Origin)).ToArray());
        var leaf=projected.ChildArray[3];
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
        var comparison=b.CompareStructure(a);
        ProjectionRule HideB(ProjectionOrigin origin)=>origin.Node.Segment is Segment.Member {Id:"B"}?new(Ignore:true):new();
        ProjectionRule HideBoth(ProjectionOrigin origin)=>origin.Node.Segment is Segment.Member?new(Ignore:true):new();
        var projected=ProjectionEngine.Project(comparison,true,HideB);
        Assert.Equal(new[]{"A"},projected.Before!.ChildArray.Select(x=>Id(x.Origin)).ToArray());
        Assert.Equal(new[]{"A","B"},projected.After!.ChildArray.Select(x=>Id(x.Origin)).ToArray());
        Assert.Same(projected.Before.ChildArray[0].Source,projected.After.ChildArray[0].Source);
        Assert.Equal(new[]{ProjectionVisibility.Visible,ProjectionVisibility.PartiallyVisible},projected.Changes.Select(x=>x.Visibility).ToArray());
        var hidden=ProjectionEngine.Project(comparison,true,HideBoth,HideBoth);
        Assert.All(hidden.Changes,x=>Assert.Equal(ProjectionVisibility.Hidden,x.Visibility));
        Assert.Same(comparison.Changes.ElementAt(0),hidden.Changes.ElementAt(0).Change);
        Assert.Equal(3,ProjectionEngine.Project(comparison,false).After!.ChildArray.Length);
    }

    [Fact]
    public void Added_group_can_be_flattened_without_inventing_changes_and_empty_groups_survive()
    {
        var b=Root();
        var a=Root(Group("New",Value("Keep",1),Value("Hide",2),Group("Empty")));
        var comparison=b.CompareStructure(a);
        var projected=ProjectionEngine.Project(comparison,true,afterRules:origin=>origin.Node.Segment is Segment.Member m?m.Id switch
        {
            "New"=>new(Flatten:true),
            "Hide"=>new(Ignore:true),
            "Empty"=>new(Flatten:true),
            _=>new ProjectionRule()
        }:new ProjectionRule());
        Assert.Empty(projected.Before!.ChildArray);
        Assert.Equal(new[]{"Keep","Empty"},projected.After!.ChildArray.Select(x=>Id(x.Origin)).ToArray());
        var change=Assert.Single(projected.Changes);
        Assert.IsType<Delta.Added>(change.Change);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,change.Visibility);
        Assert.All(projected.After.ChildArray,x=>Assert.Same(change.Change,x.Source.RelatedChange));
        Assert.Empty(projected.After.ChildArray[1].ChildArray);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hiding_ancestor_on_one_side_marks_modified_descendants_partial(bool changesOnly)
    {
        var before=Root(Group("Outer",Group("Inner",Value("Leaf",1))));
        var after=Root(Group("Outer",Group("Inner",Value("Leaf",2))));
        var comparison=before.CompareStructure(after);
        ProjectionRule HideOuter(ProjectionOrigin origin) =>
            origin.Node.Segment is Segment.Member {Id:"Outer"} ? new(Ignore:true) : new();
        var view=ProjectionEngine.Project(comparison,changesOnly,HideOuter);
        Assert.Empty(view.Before!.ChildArray);
        var change=Assert.Single(view.Changes);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,change.Visibility);
        Assert.Same(Assert.Single(comparison.Changes),change.Change);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Hidden_ancestor_does_not_mark_absent_side_of_addition_or_removal(
        bool added,bool changesOnly)
    {
        var empty=Root(Group("Outer"));
        var populated=Root(Group("Outer",Value("Leaf",1)));
        var comparison=added ? empty.CompareStructure(populated) : populated.CompareStructure(empty);
        ProjectionRule HideOuter(ProjectionOrigin origin) =>
            origin.Node.Segment is Segment.Member {Id:"Outer"} ? new(Ignore:true) : new();
        var view=added
            ? ProjectionEngine.Project(comparison,changesOnly,beforeRules:HideOuter)
            : ProjectionEngine.Project(comparison,changesOnly,afterRules:HideOuter);
        var change=Assert.Single(view.Changes);
        Assert.Equal(ProjectionVisibility.Visible,change.Visibility);
        Assert.Same(Assert.Single(comparison.Changes),change.Change);
        Assert.Empty((added ? view.Before! : view.After!).ChildArray);
        Assert.Single(Assert.Single((added ? view.After! : view.Before!).ChildArray).ChildArray);
    }

    [Fact]
    public void Invalid_flatten_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(()=>ProjectionEngine.Project(Root(Value("A",1)),
            origin=>origin.Node.Segment is Segment.Member?new(Flatten:true):new()));
    }

    private static ProjectionRule FlattenDetector(ProjectionOrigin origin) =>
        origin.Node.Segment is Segment.Member { Id: "Detector" }
            ? new(Flatten:true,ComposeName:true,Separator:".") : new();

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Flatten_null_boundary_omits_only_the_null_side_and_preserves_original_change(
        bool reverse,bool changesOnly)
    {
        var missingValue=Node.Scalar.Create<object?>(new Segment.Member("Detector"),null);
        var emptySide=Root(missingValue,Value("Stable",0));
        var presentSide=Root(Group("Detector",Value("Wavelength",254),Value("Bandwidth",4)),Value("Stable",0));
        var before=reverse?presentSide:emptySide;
        var after=reverse?emptySide:presentSide;
        var comparison=before.CompareStructure(after);
        var change=Assert.IsType<Delta.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(new Segment.Member("Detector"),change.Path.LastSegment);
        Assert.Same(missingValue,reverse?change.After:change.Before);
        var view=ProjectionEngine.Project(comparison,changesOnly,FlattenDetector,FlattenDetector);
        var omitted=reverse?view.After!:view.Before!;
        var expanded=reverse?view.Before!:view.After!;
        Assert.Equal(changesOnly?Array.Empty<string>():["Stable"],omitted.ChildArray.Select(x=>Id(x.Origin)).ToArray());
        Assert.Equal(changesOnly?2:3,expanded.ChildArray.Length);
        foreach(var row in expanded.ChildArray.Take(2))
        {
            Assert.Null(row.DirectChange);
            Assert.Same(change,row.Source.RelatedChange);
            Assert.Equal(2,row.Origin.Path.Count);
        }
        Assert.Equal(ProjectionVisibility.PartiallyVisible,Assert.Single(view.Changes).Visibility);
        Assert.Same(change,Assert.Single(view.Changes).Change);
        var restored=ProjectionEngine.Project(comparison,changesOnly,_=>new(),_=>new());
        var restoredNull=reverse?restored.After!:restored.Before!;
        Assert.Same(missingValue,restoredNull.ChildArray.Single(x=>Id(x.Origin)=="Detector").Origin.Node);
        Assert.True(emptySide.TryGetNode(change.Path,out var original));
        Assert.Same(missingValue,original);
    }

    [Fact]
    public void Flatten_null_omission_is_distinct_from_empty_group_and_absent_member()
    {
        var value=Node.Scalar.Create<object?>(new Segment.Member("Detector"),null);
        var nullSnapshot=Root(value);
        Assert.Empty(ProjectionEngine.Project(nullSnapshot,FlattenDetector)!.ChildArray);
        var empty=Assert.Single(ProjectionEngine.Project(Root(Group("Detector")),FlattenDetector)!.ChildArray);
        Assert.IsType<Node.Group>(empty.Origin.Node);
        Assert.Empty(empty.ChildArray);
        var comparison=Root().CompareStructure(nullSnapshot);
        var view=ProjectionEngine.Project(comparison,true,FlattenDetector,FlattenDetector);
        Assert.Empty(view.Before!.ChildArray);
        Assert.Empty(view.After!.ChildArray);
        var item=Assert.Single(view.Changes);
        Assert.Equal(ProjectionVisibility.Hidden,item.Visibility);
        Assert.Same(value,Assert.IsType<Delta.Added>(item.Change).After);
        Assert.Same(Assert.Single(comparison.Changes),item.Change);
        var restored=ProjectionEngine.Project(comparison,true,_=>new(),_=>new());
        Assert.Empty(restored.Before!.ChildArray);
        Assert.Same(value,Assert.Single(restored.After!.ChildArray).Origin.Node);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_collection_shape_conversion_keeps_the_scalar_row(bool entries)
    {
        var member=new Segment.Member("Items");
        var absentValue=Node.Scalar.Create<object?>(member,null);
        var nullSnapshot=Root(absentValue);
        var key=Segment.Key.Create(1);
        var present=Root(new Node.Group(member,entries?GroupKind.Map:GroupKind.KeyedSequence,
            [Node.Scalar.Create(key,2)],InspectionEquality<int>.Default));
        ProjectionRule ConvertShape(ProjectionOrigin origin) =>
            origin.Node.Segment is Segment.Member {Id:"Items"}
                ? new(Shape:entries?ProjectionShape.AsEntries:ProjectionShape.AsList) : new();
        var comparison=nullSnapshot.CompareStructure(present);
        var view=ProjectionEngine.Project(comparison,true,ConvertShape,ConvertShape);
        var left=Assert.Single(view.Before!.ChildArray);
        var right=Assert.Single(view.After!.ChildArray);
        Assert.Same(absentValue,left.Origin.Node);
        Assert.Null(left.Value);
        Assert.Equal(ProjectionShape.Original,left.Shape);
        Assert.Empty(left.ChildArray);
        Assert.Equal(entries?ProjectionShape.AsEntries:ProjectionShape.AsList,right.Shape);
        Assert.Single(right.ChildArray);
        Assert.Same(Assert.Single(comparison.Changes),left.DirectChange);
        Assert.Equal(ProjectionVisibility.Visible,Assert.Single(view.Changes).Visibility);
    }
}
