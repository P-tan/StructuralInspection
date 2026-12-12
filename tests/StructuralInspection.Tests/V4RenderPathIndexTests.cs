using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4RenderPathIndexTests
{
    private static ProjectedNode[] Segments(RenderPathIndex.Entry entry)
    {
        var segments = new RenderPathIndex.Entry[entry.Depth];
        entry.CopySegments(segments);
        return segments.Select(segment => segment.Row).ToArray();
    }

    [Fact]
    public void Asymmetric_entries_preserve_actual_visible_ancestry_and_roles()
    {
        var before=new V3PresentationCollections(new Dictionary<string,int>{{"A",1}},[],[]);
        var after=new V3PresentationCollections(new Dictionary<string,int>{{"A",2}},[],[]);
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x=>x.Map).AsEntries();
        var view=before.CompareStructure(after).Project(null,builder.Build());
        var left=new RenderPathIndex(view.Before);
        var right=new RenderPathIndex(view.After);
        var row=Assert.Single(view.EnumerateRows(),r=>r.After?.DirectChange is Change.Modified);
        var b=left[row.Before!];
        var a=right[row.After!];
        Assert.Equal(2,b.Depth);
        Assert.Equal(3,a.Depth);
        Assert.False(b.SamePlacement(a));
        Assert.Equal(new[]{ProjectionRole.Node,ProjectionRole.Node},Segments(b).Select(n=>n.Role));
        Assert.Equal(new[]{ProjectionRole.Node,ProjectionRole.MapEntry,ProjectionRole.Node},Segments(a).Select(n=>n.Role));
        Assert.Same(a.Row.Source,b.Row.Source);
        Assert.Same(a.Row,Segments(a).Last());
        var suffix = new RenderPathIndex.Entry[2];
        a.CopySegments(suffix);
        Assert.Same(a.Parent, suffix[0]);
        Assert.Same(a, suffix[1]);
        Assert.Throws<KeyNotFoundException>(()=>left[row.After!]);
    }

    [Fact]
    public void Matched_rows_with_same_hierarchy_share_placement_and_roots_are_excluded()
    {
        var view=new V3PresentationSample(1).CompareStructure(new V3PresentationSample(2)).Project();
        var left=new RenderPathIndex(view.Before);
        var right=new RenderPathIndex(view.After);
        foreach(var row in view.EnumerateRows())
        {
            var b=left[row.Before!];
            var a=right[row.After!];
            Assert.True(b.SamePlacement(a));
            Assert.Equal(row.BeforeDepth, b.Depth);
            Assert.Equal(row.AfterDepth, a.Depth);
            Assert.DoesNotContain(view.Before!, Segments(b));
            Assert.DoesNotContain(view.After!, Segments(a));
        }
        Assert.Empty(Segments(left[view.Before!]));
        Assert.Throws<KeyNotFoundException>(()=>new RenderPathIndex(null)[view.Before!]);
    }
}
