using System.ComponentModel.DataAnnotations;
using Xunit;
using Node=StructuralInspection.InspectionNode;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3AttributeMethod(
    [property:ProjectionIgnore] int InternalId,
    [property:ProjectionFlatten(ComposeName=true,Separator="/")] V3AttributeDetector? Detector,
    [property:ProjectionAsList] IReadOnlyList<V3AttributePeak> Peaks,
    [property:Display(Order=-2)] int Priority);
public sealed record V3AttributeDetector(int Wavelength,int Bandwidth);
public sealed record V3AttributePeak([property:InspectionKey] int Id,int Area);

public sealed class V3ProjectionAttributeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Attributes_bind_to_snapshots_without_altering_comparison(bool reflection)
    {
        var left=new V3AttributeMethod(1,null,[new(7,10)],3);
        var right=new V3AttributeMethod(2,new(254,4),[new(7,11)],3);
        Node Inspect(V3AttributeMethod value)=>reflection?ReflectionInspection.Inspect(value):value.Inspect();
        var before=Inspect(left);
        var after=Inspect(right);
        var comparison=before.CompareStructure(after);
        Assert.Equal(3,comparison.Changes.Count());
        Assert.Equal(left.CompareStructure(right).Changes.ToArray(),comparison.Changes.ToArray());
        Assert.Equal(right.Inspect(),after);
        Assert.Equal(right.Inspect().GetHashCode(),after.GetHashCode());
        var view=ProjectionEngine.Project(after)!;
        var context=PresentationContext.Current;
        Assert.Equal("Priority",ProjectionPresentation.Name(view.ChildArray[0],context));
        Assert.DoesNotContain(view.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"InternalId"});
        Assert.Contains(view.Children,x=>ProjectionPresentation.Name(x,context)=="Detector/Wavelength");
        var list=view.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
        Assert.Equal(ProjectionShape.AsList,list.Shape);
        Assert.Equal("0",ProjectionPresentation.DisplayKey(Assert.Single(list.Children),context));
        var delta=ProjectionEngine.Project(comparison,true);
        Assert.Contains(delta.Changes,x=>x.Change.Path.LastSegment is PathSegment.Member {Id:"InternalId"} &&
            x.Visibility==ProjectionVisibility.Hidden);
        Assert.Contains(delta.Changes,x=>x.Change.Path.LastSegment is PathSegment.Member {Id:"Detector"} &&
            x.Visibility==ProjectionVisibility.PartiallyVisible);
        var rules=ProjectionRules.Empty with { UseDefaults=false };
        var restored=ProjectionEngine.Project(after,rules.Resolve)!;
        Assert.Equal(4,restored.ChildArray.Length);
        Assert.Contains(restored.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Detector"});
        Assert.Contains(restored.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"InternalId"});
        var originalList=restored.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
        Assert.Equal(ProjectionShape.Original,originalList.Shape);
    }
}
