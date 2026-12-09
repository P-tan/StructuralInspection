using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionOperationsTests
{
    [Fact]
    public void Same_comparison_supports_asymmetric_projection_and_independent_formatting()
    {
        var comparison=new V3PresentationSample(1.01).Compare(new V3PresentationSample(1.02));
        var change=Assert.Single(comparison.Changes);
        var pb=ProjectionOptions.CreateBuilder();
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
        var sb=PresentationOptions.CreateBuilder();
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
    public void Synthetic_map_key_row_has_no_independent_scalar_change_display()
    {
        var before=new V3PresentationCollections(new Dictionary<string,int>{{"A",7}},[],[]);
        var after=new V3PresentationCollections(new Dictionary<string,int>{{"A",8}},[],[]);
        var comparison=before.Compare(after);
        var builder=ProjectionOptions.CreateBuilder();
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
