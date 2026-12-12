using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;

using Xunit;

namespace StructuralInspection.Tests;

public sealed class PresentationContractTests
{
    private static readonly PresentationContext Mixed=new(CultureInfo.GetCultureInfo("fr-FR"),CultureInfo.GetCultureInfo("ja-JP"));

    private static void AssertDisplayEqual(InspectionNode expected,InspectionNode actual,PresentationContext context)
    {
        Assert.Equal(expected,actual);
        if(expected is Scalar scalar)
        {
            Assert.Equal(scalar.RenderValue(context),Assert.IsType<Scalar>(actual).RenderValue(context));
            return;
        }
        var a=Assert.IsType<Group>(expected);
        var b=Assert.IsType<Group>(actual);
        foreach(var child in a.Children)
        {
            var other=Assert.Single(b.Children,x=>x.Segment.Equals(child.Segment));
            Assert.Equal(child.Segment.RenderLabel(context),other.Segment.RenderLabel(context));
            AssertDisplayEqual(child,other,context);
        }
    }

    [Fact]
    public void Explicit_cultures_and_attribute_formatters_agree_between_backends()
    {
        var a=new FormattedPeak(1.234567,1.234567,1.234567,[1.234567],
            new Dictionary<int,double>{{1,1.234567}},null);
        var b=a with {Area=1.234568};
        AssertDisplayEqual(a.Inspect(),ReflectionInspection.Inspect(a),Mixed);
        var generated=Assert.Single(a.CompareStructure(b).Changes);
        var reflection=Assert.Single(ReflectionInspection.CompareStructure(a,b).Changes);
        Assert.Equal(generated,reflection);
        var display=ProjectionPresentation.ChangeDisplay(generated,Mixed)!;
        Assert.Equal("1,235 mg/L",display.Before);
        Assert.Equal(display.Before,display.After);
        Assert.True(display.HasDisplayCollision);
        Assert.Equal(display,ProjectionPresentation.ChangeDisplay(reflection,Mixed));
    }

    [Fact]
    public void Enum_and_resource_labels_use_ui_culture_independently_of_numeric_culture()
    {
        var a=new LocalizedTree(LocalizedMode.Enabled,LocalizedMode.Enabled,
            new Dictionary<LocalizedMode,int>{{LocalizedMode.Enabled,1}},
            new HashSet<LocalizedMode>{LocalizedMode.Enabled},
            [new LocalizedItem(LocalizedMode.Enabled,1)],LocalizedFlags.A|LocalizedFlags.B);
        var before=CultureInfo.CurrentCulture;
        var uiBefore=CultureInfo.CurrentUICulture;
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.Equal("検出閾値",tree.Children[0].Segment.RenderLabel(Mixed));
        Assert.Equal("有効",Assert.IsType<Scalar>(tree.Children[0]).RenderValue(Mixed));
        Assert.Equal("1,25",Scalar.Create(PathSegment.Root.Instance,1.25).RenderValue(Mixed));
        AssertDisplayEqual(tree,ReflectionInspection.Inspect(a),Mixed);
        Assert.Equal(before,CultureInfo.CurrentCulture);
        Assert.Equal(uiBefore,CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void Only_genuine_scalar_modifications_have_collision_results()
    {
        var root=InspectionPath.Root;
        var a=Scalar.Create(PathSegment.Root.Instance,1,policyId:"one");
        var b=Scalar.Create(PathSegment.Root.Instance,1,policyId:"two");
        Assert.True(ProjectionPresentation.ChangeDisplay(Assert.Single(a.CompareStructure(b).Changes),Mixed)!.HasDisplayCollision);
        var segment=new Member("Item");
        var path=root.Append(segment);
        var item=Scalar.Create(segment,1);
        Assert.Null(ProjectionPresentation.ChangeDisplay(new Added(path,item),Mixed));
        Assert.Null(ProjectionPresentation.ChangeDisplay(new Removed(path,item),Mixed));
        Assert.Empty(a.CompareStructure(a).Changes); // a genuine identical comparison emits no modification
        Assert.Null(ProjectionPresentation.ChangeDisplay(Assert.Single(a.CompareStructure(new Group(PathSegment.Root.Instance,GroupKind.Object,[])).Changes),Mixed));
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<FormattedPeak>().Member(x=>x.Area).Formatter((v,c)=>v.ToString("F1",c));
        var options=builder.Build();
        var value=new FormattedPeak(1,2.34,3,[],new Dictionary<int,double>(),null);
        foreach(var snapshot in new[]{value.Inspect(),ReflectionInspection.Inspect(value)})
            Assert.Equal(value.Area.ToString("F1",Mixed.Culture),Assert.Single(snapshot.Project()!.Children,x=>x.Origin.Node.Segment is Member {Id:"Area"}).GetDisplayValue(Mixed,options));
    }
}
