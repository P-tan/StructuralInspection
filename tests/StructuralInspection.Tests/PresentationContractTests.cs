using System.Globalization;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class PresentationContractTests
{
    private static readonly PresentationContext Mixed=new(CultureInfo.GetCultureInfo("fr-FR"),CultureInfo.GetCultureInfo("ja-JP"));

    private static void AssertDisplayEqual(ValueTree expected,ValueTree actual,PresentationContext context)
    {
        Assert.Equal(expected,actual);
        if(expected is Scalar scalar)
        {
            Assert.Equal(scalar.GetDisplayValue(context),Assert.IsType<Scalar>(actual).GetDisplayValue(context));
            return;
        }
        var a=Assert.IsType<Group>(expected);
        var b=Assert.IsType<Group>(actual);
        foreach(var child in a.Children)
        {
            var other=Assert.Single(b.Children,x=>x.Name.Equals(child.Name));
            Assert.Equal(child.Name.GetDisplayName(context),other.Name.GetDisplayName(context));
            AssertDisplayEqual(child.Value,other.Value,context);
        }
    }

    [Fact]
    public void Explicit_cultures_and_attribute_formatters_agree_between_backends()
    {
        var a=new FormattedPeak(1.234567,1.234567,1.234567,[1.234567],
            new Dictionary<int,double>{{1,1.234567}},null);
        var b=a with {Area=1.234568};
        AssertDisplayEqual(a.Inspect(),ReflectionInspection.Inspect(a),Mixed);
        var generated=Assert.Single(a.Diff(b));
        var reflection=Assert.Single(ReflectionInspection.Diff(a,b));
        Assert.Equal(generated,reflection);
        var display=generated.GetScalarDisplay(Mixed)!;
        Assert.Equal("1,235 mg/L",display.Before);
        Assert.Equal(display.Before,display.After);
        Assert.True(display.HasDisplayCollision);
        Assert.Equal(display,reflection.GetScalarDisplay(Mixed));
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
        Assert.Equal("検出閾値",tree.Children[0].Name.GetDisplayName(Mixed));
        Assert.Equal("有効",Assert.IsType<Scalar>(tree.Children[0].Value).GetDisplayValue(Mixed));
        Assert.Equal("1,25",Scalar.Create(1.25).GetDisplayValue(Mixed));
        AssertDisplayEqual(tree,ReflectionInspection.Inspect(a),Mixed);
        Assert.Equal(before,CultureInfo.CurrentCulture);
        Assert.Equal(uiBefore,CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void Only_genuine_scalar_modifications_have_collision_results()
    {
        var root=ValueStack<PathSegment>.Empty;
        var a=Scalar.Create(1,policyId:"one");
        var b=Scalar.Create(1,policyId:"two");
        Assert.True(new Modified(root,a,b).GetScalarDisplay(Mixed)!.HasDisplayCollision);
        Assert.Null(new Added(root,a).GetScalarDisplay(Mixed));
        Assert.Null(new Removed(root,b).GetScalarDisplay(Mixed));
        Assert.Null(new Modified(root,a,a).GetScalarDisplay(Mixed));
        Assert.Null(new Modified(root,a,new Group(GroupKind.Object,[])).GetScalarDisplay(Mixed));
        var builder=InspectionOptions.CreateBuilder();
        builder.For<FormattedPeak>().Member(x=>x.Area).Formatter((v,c)=>v.ToString("F1",c));
        var options=builder.Build();
        var value=new FormattedPeak(1,2.34,3,[],new Dictionary<int,double>(),null);
        AssertDisplayEqual(value.Inspect(options),ReflectionInspection.Inspect(value,options),Mixed);
    }
}
