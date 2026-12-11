using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3PresentationCollections(
    IReadOnlyDictionary<string,int> Map,
    IReadOnlyList<int> Sequence,
    IReadOnlyList<V3PresentationCollectionItem> Items);

public sealed record V3PresentationCollectionItem([property:InspectionKey] string Id,int Value);

public sealed class V3PresentationCollectionOptionsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Collection_rules_apply_to_immediate_elements_and_keys_only(bool reflection)
    {
        var data=new V3PresentationCollections(new Dictionary<string,int>{{"A",7}},[8],[new("B",9)]);
        var snapshot=reflection?ReflectionInspection.Inspect(data):data.Inspect();
        var projection=ProjectionEngine.Project(snapshot,o=>o.Node.Segment is PathSegment.Member {Id:"Map"}
            ?new(Shape:ProjectionShape.AsEntries):new())!;
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<int>().Formatter((v,c)=>v.ToString("D2",c));
        builder.For<V3PresentationCollections>().Member(x=>x.Map).Elements<int>().Formatter((v,c)=>v.ToString("D4",c));
        builder.For<V3PresentationCollections>().Member(x=>x.Map).Keys<string>().Formatter((v,_)=>"map:"+v);
        builder.For<V3PresentationCollections>().Member(x=>x.Sequence).Elements<int>().Formatter((v,c)=>v.ToString("D3",c));
        builder.For<V3PresentationCollections>().Member(x=>x.Items).Keys<string>().Formatter((v,_)=>"item:"+v);
        var rules=builder.Build().Rules;
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        ProjectedNode Member(string id)=>projection.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member m && m.Id==id);
        var mapEntry=Assert.Single(Member("Map").Children);
        Assert.Equal("map:A",ProjectionPresentation.Value(mapEntry.ChildArray[0],context,rules));
        Assert.Equal("0007",ProjectionPresentation.Value(mapEntry.ChildArray[1],context,rules));
        var item=Assert.Single(Member("Items").Children);
        Assert.Equal("item:B",ProjectionPresentation.DisplayKey(item,context,rules));
        Assert.Equal("09",ProjectionPresentation.Value(item.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Value"}),context,rules));
        var sequence=Assert.Single(Member("Sequence").Children);
        Assert.Equal("008",ProjectionPresentation.Value(sequence,context,rules));
        builder.At(sequence.Origin.Path).Formatter<int>((v,c)=>v.ToString("D5",c));
        Assert.Equal("00008",ProjectionPresentation.Value(sequence,context,builder.Build().Rules));
        Assert.Equal("008",ProjectionPresentation.Value(sequence,context,rules));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wrong_collection_formatter_type_is_rejected_before_invocation(bool key)
    {
        var data=new V3PresentationCollections(new Dictionary<string,int>{{"A",7}},[8],[new("B",9)]);
        var snapshot=data.Inspect();
        var projection=ProjectionEngine.Project(snapshot,o=>o.Node.Segment is PathSegment.Member {Id:"Map"}
            ?new(Shape:ProjectionShape.AsEntries):new())!;
        var entry=Assert.Single(projection.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Map"}).Children);
        var builder=PresentationConfiguration.CreateBuilder();
        var member=builder.For<V3PresentationCollections>().Member(x=>x.Map);
        int calls=0;
        if(key)
            member.Keys<int>().Formatter((v,c)=>{calls++;return v.ToString(c);});
        else
            member.Elements<string>().Formatter((v,_)=>{calls++;return v;});
        var rules=builder.Build().Rules;
        Assert.Throws<InvalidOperationException>(()=>ProjectionPresentation.Value(entry.ChildArray[key?0:1],PresentationContext.Current,rules));
        Assert.Equal(0,calls);
        Assert.NotNull(ProjectionPresentation.Value(entry.ChildArray[key?1:0],PresentationContext.Current,rules));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Collection_formatter_rules_reject_conflicts_without_mutating_snapshot(bool key)
    {
        var builder=PresentationConfiguration.CreateBuilder();
        var member=builder.For<V3PresentationCollections>().Member(x=>x.Map);
        if(key) Verify(member.Keys<string>(),"A","first:A");
        else Verify(member.Elements<int>(),7,"first:7");

        void Verify<T>(PresentationCollectionScope<T> scope,T sample,string expected)
        {
            scope.UseDefaultFormatter(false).Formatter((v,_)=>"first:"+v);
            var original=builder.Build();
            scope.UseDefaultFormatter(false);
            Assert.Throws<InvalidOperationException>(()=>scope.UseDefaultFormatter(true));
            Assert.Throws<InvalidOperationException>(()=>scope.Formatter((v,_)=>"second:"+v));
            var current=builder.Build();
            var address=(typeof(V3PresentationCollections),"Map");
            var oldRule=(key ? original.Rules.Keys! : original.Rules.Elements!)[address];
            var newRule=(key ? current.Rules.Keys! : current.Rules.Elements!)[address];
            Assert.Equal(oldRule,newRule);
            Assert.False(newRule.UseDefaultFormatter);
            Assert.Equal(expected,newRule.Formatter!(sample,CultureInfo.InvariantCulture));
        }
    }
}
