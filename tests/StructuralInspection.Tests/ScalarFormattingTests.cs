using System.ComponentModel.DataAnnotations;
using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;

using Xunit;

namespace StructuralInspection.Tests;

public sealed class UnitFormatter : IPresentationFormatter<double>
{
    public static string Format(double value, CultureInfo culture) => value.ToString("F3",culture)+" mg/L";
}
public sealed class KeyFormatter : IPresentationFormatter<int>
{
    public static string Format(int value, CultureInfo culture) => "#"+value.ToString(culture);
}
public sealed class NullableFormatter : IPresentationFormatter<double?>
{
    public static string? Format(double? value, CultureInfo culture) => value?.ToString("R",culture) ?? "missing";
}
[GenerateInspection]
public sealed record FormattedPeak(
    [property: DisplayFormat(DataFormatString="{0:R} min")] double Time,
    [property: PresentationFormatter(typeof(UnitFormatter))] double Area,
    double Raw,
    [property: PresentationFormatter(typeof(UnitFormatter),Target=PresentationFormatTarget.Element)] IReadOnlyList<double> Values,
    [property: PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)]
    [property: PresentationFormatter(typeof(UnitFormatter),Target=PresentationFormatTarget.Element)] IReadOnlyDictionary<int,double> Map,
    [property: PresentationFormatter(typeof(NullableFormatter))] double? Optional);

public sealed class ScalarFormattingTests
{
    static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("fr-FR");
    static FormattedPeak Make(double x) => new(x,x,x,[x],new Dictionary<int,double>{{1,x}},null);
    [Fact]
    public void Property_and_collection_overrides_do_not_leak_to_same_type()
    {
        var a=Make(1.234567);
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.Equal("1,234567 min",Assert.IsType<Scalar>(tree.Children[0]).RenderValue(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(tree.Children[1]).RenderValue(Culture));
        Assert.Equal("1,234567",Assert.IsType<Scalar>(tree.Children[2]).RenderValue(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(Assert.IsType<Group>(tree.Children[3]).Children[0]).RenderValue(Culture));
        var pair=Assert.IsType<Group>(tree.Children[4]).Children[0];
        Assert.Equal("#1",pair.Segment.RenderLabel(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(pair).RenderValue(Culture));
        Assert.Equal("missing",Assert.IsType<Scalar>(tree.Children[5]).RenderValue(Culture));
        var changes=a.CompareStructure(Make(1.234568)).Changes.ToArray();
        Assert.Equal(5,changes.Length);
        var area=Assert.IsType<Modified>(changes.Single(x=>x.Path.LastSegment is Member m && m.Id == "Area"));
        var display=ProjectionPresentation.ChangeDisplay(area,PresentationContext.ForCulture(Culture))!;
        Assert.True(display.HasDisplayCollision);
        Assert.Equal("1,235 mg/L",display.Before); Assert.Equal("1,235 mg/L",display.After);
        Assert.Equal(1.234567,Assert.IsType<double>(Assert.IsType<Scalar>(area.Before).Value));
        var key=changes.Single(x=>x.Path.LastSegment! is SegmentKey);
        Assert.Equal("#1",key.Path.LastSegment!.RenderLabel(Culture));
    }

    [Fact]
    public void Roundtrip_and_metadata_independence()
    {
        double a=1.0,b=Math.BitIncrement(a);
        var root=PathSegment.Root.Instance;
        var x=Scalar.Create(root,a);var y=Scalar.Create(root,b);
        Assert.NotEqual(x.RenderValue(Culture),y.RenderValue(Culture));
        Assert.Equal(b,double.Parse(y.RenderValue(Culture),Culture));
        var custom=new Scalar(root,a,InspectionEquality<double>.Default,static (_,_)=>"same");
        Assert.Equal(x,custom); Assert.Equal(x.GetHashCode(),custom.GetHashCode());
        var change=Assert.Single(custom.CompareStructure(new Scalar(root,b,InspectionEquality<double>.Default,static (_,_)=>"same")).Changes);
        Assert.True(ProjectionPresentation.ChangeDisplay(change,PresentationContext.ForCulture(Culture))!.HasDisplayCollision);
        Assert.Equal("same",ProjectionPresentation.ChangeDisplay(change,PresentationContext.ForCulture(Culture))!.Before);
        var dt=new DateTime(2020,1,2,3,4,5,DateTimeKind.Utc).AddTicks(1);
        Assert.Equal(dt.ToString("O",Culture),Scalar.Create(root,dt).RenderValue(Culture));
        Assert.Equal("(null)",Scalar.Create<object?>(root,null).RenderValue(Culture));
        var ambiguous=Assert.Single(Scalar.Create(root,new Collision(1)).CompareStructure(Scalar.Create(root,new Collision(2))).Changes);
        Assert.True(ProjectionPresentation.ChangeDisplay(ambiguous,PresentationContext.ForCulture(Culture))!.HasDisplayCollision);
    }

    private sealed record Collision(int Id) { public override string ToString()=>"same"; }
}
