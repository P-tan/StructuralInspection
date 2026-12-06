using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class UnitFormatter : IInspectionFormatter<double>
{
    public static string Format(double value, CultureInfo culture) => value.ToString("F3",culture)+" mg/L";
}
public sealed class KeyFormatter : IInspectionFormatter<int>
{
    public static string Format(int value, CultureInfo culture) => "#"+value.ToString(culture);
}
public sealed class NullableFormatter : IInspectionFormatter<double?>
{
    public static string? Format(double? value, CultureInfo culture) => value?.ToString("R",culture) ?? "missing";
}
[GenerateInspection]
public sealed record FormattedPeak(
    [property: DisplayFormat(DataFormatString="{0:R} min")] double Time,
    [property: InspectionFormatter(typeof(UnitFormatter))] double Area,
    double Raw,
    [property: InspectionFormatter(typeof(UnitFormatter),Target=InspectionFormatTarget.Element)] IReadOnlyList<double> Values,
    [property: InspectionFormatter(typeof(KeyFormatter),Target=InspectionFormatTarget.Key)]
    [property: InspectionFormatter(typeof(UnitFormatter),Target=InspectionFormatTarget.Element)] IReadOnlyDictionary<int,double> Map,
    [property: InspectionFormatter(typeof(NullableFormatter))] double? Optional);

public sealed class ScalarFormattingTests
{
    static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("fr-FR");
    static FormattedPeak Make(double x) => new(x,x,x,[x],new Dictionary<int,double>{{1,x}},null);
    [Fact]
    public void Property_and_collection_overrides_do_not_leak_to_same_type()
    {
        var a=Make(1.234567);
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.Equal("1,234567 min",Assert.IsType<Scalar>(tree.Children[0].Value).GetDisplayValue(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(tree.Children[1].Value).GetDisplayValue(Culture));
        Assert.Equal("1,234567",Assert.IsType<Scalar>(tree.Children[2].Value).GetDisplayValue(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(Assert.IsType<Group>(tree.Children[3].Value).Children[0].Value).GetDisplayValue(Culture));
        var pair=Assert.IsType<Group>(tree.Children[4].Value).Children[0];
        Assert.Equal("#1",pair.Name.GetDisplayName(Culture));
        Assert.Equal("1,235 mg/L",Assert.IsType<Scalar>(pair.Value).GetDisplayValue(Culture));
        Assert.Equal("missing",Assert.IsType<Scalar>(tree.Children[5].Value).GetDisplayValue(Culture));
        var changes=a.Diff(Make(1.234568)).ToArray();
        Assert.Equal(5,changes.Length);
        var area=changes.Single(x=>x.Path.Peek() is Member m && m.Id.EndsWith(".Area"));
        var display=area.GetScalarDisplay(Culture)!;
        Assert.True(display.CustomDisplayCollision);
        Assert.False(display.StandardDisplayCollision);
        Assert.Equal("1,234567",display.Before); Assert.Equal("1,234568",display.After);
        Assert.Equal(1.234567,Assert.IsType<double>(Assert.IsType<Scalar>(area.Before).Value));
        var key=changes.Single(x=>x.Path.Peek() is Element);
        Assert.Equal("#1",key.Path.Peek().GetDisplayName(Culture));
    }

    [Fact]
    public void Roundtrip_and_metadata_independence()
    {
        double a=1.0,b=Math.BitIncrement(a);
        var x=new Scalar(a);var y=new Scalar(b);
        Assert.NotEqual(x.GetDisplayValue(Culture),y.GetDisplayValue(Culture));
        Assert.Equal(b,double.Parse(y.GetDisplayValue(Culture),Culture));
        var custom=new Scalar(a,static (_,_)=>"same");
        Assert.Equal(x,custom); Assert.Equal(x.GetHashCode(),custom.GetHashCode());
        var change=new Change(ChangeKind.Modified,ValueStack<PathSegment>.Empty,custom,new Scalar(b,static (_,_)=>"same"));
        Assert.True(change.GetScalarDisplay(Culture)!.CustomDisplayCollision);
        Assert.Equal("1",change.GetScalarDisplay(Culture)!.Before);
        var dt=new DateTime(2020,1,2,3,4,5,DateTimeKind.Utc).AddTicks(1);
        Assert.Equal(dt.ToString("O",Culture),new Scalar(dt).GetDisplayValue(Culture));
        Assert.Equal("(null)",new Scalar(null).GetDisplayValue(Culture));
        var ambiguous=new Change(ChangeKind.Modified,ValueStack<PathSegment>.Empty,new Scalar(new Collision(1)),new Scalar(new Collision(2)));
        Assert.True(ambiguous.GetScalarDisplay(Culture)!.StandardDisplayCollision);
    }

    private sealed record Collision(int Id) { public override string ToString()=>"same"; }
}
