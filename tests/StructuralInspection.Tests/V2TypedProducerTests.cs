using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V2TypedProducerSample(int Count, int? Optional, string? Label,
    IReadOnlyDictionary<int,string> Map);

public sealed class V2TypedProducerTests
{
    [Fact]
    public void Generated_scalar_and_key_payloads_keep_declared_domains()
    {
        var sample = new V2TypedProducerSample(7, null, null,
            new Dictionary<int,string>{{1,"old"}});
        var tree = Assert.IsType<Group>(sample.Inspect());
        Scalar ScalarMember(string name) => Assert.IsType<Scalar>(tree.Children.Single(x =>
            x.Segment is Member m && m.Id == name));

        Assert.Equal(Scalar.Create(new Member("Count"),7),ScalarMember("Count"));
        Assert.Equal(Scalar.Create<int?>(new Member("Optional"),null),ScalarMember("Optional"));
        Assert.Equal(Scalar.Create<string?>(new Member("Label"),null),ScalarMember("Label"));
        var map = Assert.IsType<Group>(tree.Children.Single(x =>
            x.Segment is Member m && m.Id == "Map"));
        Assert.Equal(Element.Create(1),map.Children[0].Segment);
        Assert.Equal(Scalar.Create(Element.Create(1),"old"),map.Children[0]);
        Assert.NotEqual(ScalarMember("Optional"),ScalarMember("Label"));

        var change = Assert.IsType<Modified>(Assert.Single(sample.CompareStructure(sample with { Count=8 }).Changes));
        Assert.Equal(Scalar.Create(new Member("Count"),7),change.Before);
        Assert.Equal(Scalar.Create(new Member("Count"),8),change.After);
    }

    [Fact]
    public void Formatted_and_unformatted_nodes_have_the_same_typed_semantics()
    {
        var root=PathSegment.Root.Instance;
        var formatted=new Scalar(root,1.5d,InspectionEquality<double>.Default,static (_,_)=>"custom");
        var plain=Scalar.Create(root,1.5d);
        Assert.Equal(plain,formatted);
        Assert.Equal(plain.GetHashCode(),formatted.GetHashCode());
        Assert.Equal("custom",formatted.RenderValue(PresentationContext.Current));
    }
}
