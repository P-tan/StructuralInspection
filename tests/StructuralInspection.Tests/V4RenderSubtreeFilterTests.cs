using Xunit;
using Node=StructuralInspection.InspectionNode;
using Segment=StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V4RenderSubtreeFilterTests
{
    private static Node Scalar(string id,int value)=>Node.Scalar.Create(new Segment.Member(id),value);
    private static Node.Group Group(string id,params Node[] children)
        =>new(new Segment.Member(id),GroupKind.Object,[..children]);
    private static Node.Group Root(params Node[] children)
        =>new(Segment.Root.Instance,GroupKind.Object,[..children]);

    [Theory]
    [InlineData(0,3)]
    [InlineData(1,4)]
    [InlineData(2,5)]
    [InlineData(null,5)]
    public void Added_subtree_uses_original_relative_depth_and_keeps_independent_changes(int? depth,int expectedRows)
    {
        var comparison=Root(Scalar("Independent",1)).CompareStructure(
            Root(Scalar("Independent",2),Group("Added",Group("Inner",Scalar("Leaf",3)))));
        var projected=comparison.Project();
        var original=projected.Changes.ToArray();
        var selected=RenderSubtreeFilter.Select(projected,depth);
        Assert.Equal(expectedRows,selected.Rows.Length);
        Assert.Equal(2,selected.Rows.SelectMany(r=>new[]{r.Before?.DirectChange,r.After?.DirectChange})
            .OfType<Change>().Distinct(ReferenceEqualityComparer.Instance).Count());
        if(depth is 0 or 1)
            Assert.Same(Assert.Single(comparison.Changes.OfType<Change.Added>()),Assert.Single(selected.OmittedEvents));
        else Assert.Empty(selected.OmittedEvents);
        Assert.Equal(original,projected.Changes.ToArray());
    }

    [Fact]
    public void Empty_added_group_does_not_create_omission_and_negative_depth_is_invalid()
    {
        var projected=Root().CompareStructure(Root(Group("Empty"))).Project();
        Assert.Empty(RenderSubtreeFilter.Select(projected,0).OmittedEvents);
        Assert.Throws<ArgumentOutOfRangeException>(()=>RenderSubtreeFilter.Select(projected,-1));
    }
}
