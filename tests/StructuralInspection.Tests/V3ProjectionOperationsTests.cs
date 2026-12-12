using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionOperationsTests
{
    [Fact]
    public void Same_comparison_supports_asymmetric_projection_and_independent_formatting()
    {
        var comparison=new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var change=Assert.Single(comparison.Changes);
        var pb=ProjectionConfiguration.CreateBuilder();
        pb.For<V3PresentationSample>().Member(x=>x.Signal).Ignore();
        var hidden=pb.Build();
        var asymmetric=comparison.Project(hidden,null,changesOnly:true);
        Assert.Empty(asymmetric.Before!.Children);
        var row=Assert.Single(asymmetric.After!.Children);
        Assert.Same(change,row.DirectChange);
        Assert.Equal(ProjectionVisibility.PartiallyVisible,Assert.Single(asymmetric.Changes).Visibility);
        var both=comparison.Project(changesOnly:false);
        var left=Assert.Single(both.Before!.Children);
        var right=Assert.Single(both.After!.Children);
        Assert.Same(left.Source,right.Source);
        Assert.Same(change,right.DirectChange);
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.True(right.GetChangeDisplay(context)!.HasDisplayCollision);
        var sb=PresentationConfiguration.CreateBuilder();
        sb.For<double>().Formatter((v,c)=>v.ToString("F3",c));
        sb.For<V3PresentationSample>().Member(x=>x.Signal).DisplayName("Signal");
        var presentation=sb.Build();
        Assert.Equal("Area",right.GetDisplayName(context));
        Assert.Equal("Signal",right.GetDisplayName(context,presentation));
        Assert.Equal("1.020",right.GetDisplayValue(context,presentation));
        var pair=right.GetChangeDisplay(context,presentation)!;
        Assert.Equal("1.010",pair.Before);
        Assert.Equal("1.020",pair.After);
        Assert.False(pair.HasDisplayCollision);
        Assert.Equal("1.0",right.GetDisplayValue(context));
        var single=comparison.After.Project();
        Assert.Same(comparison.After,single!.Origin.Node);
        Assert.Equal("1.020",Assert.Single(single.Children).GetDisplayValue(context,presentation));
    }

    [Fact]
    public void Caller_linq_filter_and_sort_preserve_original_row_identity_and_comparison()
    {
        var before=new V3PresentationCollections(new Dictionary<string,int>{{"A",7},{"B",8},{"C",9}},[],[]);
        var after=new V3PresentationCollections(new Dictionary<string,int>{{"A",70},{"B",8},{"C",90}},[],[]);
        var comparison=before.CompareStructure(after);
        var projection=comparison.Project(changesOnly:false);
        var left=projection.Before!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Map"});
        var right=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Map"});
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var selected=right.Children.Where(x=>x.DirectChange is Change.Modified)
            .OrderByDescending(x=>x.GetDisplayKey(context),StringComparer.Ordinal).ToArray();
        Assert.Equal(new[]{"C","A"},selected.Select(x=>x.GetDisplayKey(context)));
        Assert.All(selected,row=>
        {
            var opposite=left.Children.Single(x=>ReferenceEquals(x.Source,row.Source));
            Assert.Same(opposite.DirectChange,row.DirectChange);
            Assert.Contains(comparison.Changes,c=>ReferenceEquals(c,row.DirectChange));
            Assert.True(comparison.After.TryGetNode(row.Origin.Path,out var original));
            Assert.Same(original,row.Origin.Node);
        });
        Assert.Equal(3,right.Children.Count());
        Assert.Equal(2,comparison.Changes.Count());
        Assert.All(projection.Changes,c=>Assert.Equal(ProjectionVisibility.Visible,c.Visibility));
    }

    [Fact]
    public void Synthetic_map_key_row_has_no_independent_scalar_change_display()
    {
        var before=new V3PresentationCollections(new Dictionary<string,int>{{"A",7}},[],[]);
        var after=new V3PresentationCollections(new Dictionary<string,int>{{"A",8}},[],[]);
        var comparison=before.CompareStructure(after);
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x=>x.Map).AsEntries();
        var view=comparison.Project(builder.Build(),changesOnly:true);
        var map=Assert.Single(view.After!.Children);
        var entry=Assert.Single(map.Children);
        var key=entry.ChildArray[0];
        var value=entry.ChildArray[1];
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("A",key.GetDisplayValue(context));
        Assert.Null(key.GetChangeDisplay(context));
        Assert.Null(entry.GetChangeDisplay(context));
        Assert.Equal("7",value.GetChangeDisplay(context)!.Before);
        Assert.Equal("8",value.GetChangeDisplay(context)!.After);
        Assert.Same(Assert.Single(comparison.Changes),value.DirectChange);
    }
}
