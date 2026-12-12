using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record RenderSummaryModel(double A,double B,double C,double D);

public sealed class V4RenderEventSummaryTests
{
    [Fact]
    public void Event_summary_partitions_hidden_partial_and_unrepresented_visible_without_double_counting()
    {
        var comparison=new RenderSummaryModel(1,2,3,4).CompareStructure(new RenderSummaryModel(2,3,4,5));
        var left=ProjectionConfiguration.CreateBuilder();
        left.For<RenderSummaryModel>().Member(x=>x.A).Ignore();
        left.For<RenderSummaryModel>().Member(x=>x.B).Ignore();
        var right=ProjectionConfiguration.CreateBuilder();
        right.For<RenderSummaryModel>().Member(x=>x.A).Ignore();
        var projected=comparison.Project(left.Build(),right.Build());
        var rows=projected.EnumerateRows().ToArray();
        var represented=rows.Where(r=>(r.After??r.Before)!.Origin.Node.Segment is not PathSegment.Member {Id:"D"}).ToArray();
        var summary=RenderEventSummary.Create(projected,represented.Concat(represented));
        Assert.Equal(new RenderEventSummary(4,1,1,1),summary);
        Assert.Equal(new RenderEventSummary(4,1,1,0),RenderEventSummary.Create(projected,rows));
        Assert.Equal(new RenderEventSummary(4,1,1,2),RenderEventSummary.Create(projected,[]));
        Assert.Equal(4,comparison.Changes.Count());
    }

    [Fact]
    public void No_visible_rows_does_not_mean_no_original_changes()
    {
        var before=new RenderSummaryModel(1,2,3,4);
        var unchanged=before.CompareStructure(before).Project();
        Assert.Equal(default,RenderEventSummary.Create(unchanged,unchanged.EnumerateRows()));
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<RenderSummaryModel>().Member(x=>x.A).Ignore();
        var hidden=before.CompareStructure(before with {A=10}).Project(builder.Build());
        Assert.Equal(new RenderEventSummary(1,1,0,0),RenderEventSummary.Create(hidden,hidden.EnumerateRows()));
    }
}
