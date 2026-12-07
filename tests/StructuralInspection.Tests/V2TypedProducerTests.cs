using ValueCollections;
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
            x.Name is Member m && m.Id.EndsWith("." + name, StringComparison.Ordinal)).Value);

        Assert.Equal(Scalar.Create(7),ScalarMember("Count"));
        Assert.Equal(Scalar.Create<int?>(null),ScalarMember("Optional"));
        Assert.Equal(Scalar.Create<string?>(null),ScalarMember("Label"));
        var map = Assert.IsType<Group>(tree.Children.Single(x =>
            x.Name is Member m && m.Id.EndsWith(".Map", StringComparison.Ordinal)).Value);
        Assert.Equal(Element.Create(1),map.Children[0].Name);
        Assert.Equal(Scalar.Create("old"),map.Children[0].Value);
        Assert.NotEqual(ScalarMember("Optional"),ScalarMember("Label"));

        var change = Assert.IsType<Modified>(Assert.Single(sample.Diff(sample with { Count=8 })));
        Assert.Equal(Scalar.Create(7),change.Before);
        Assert.Equal(Scalar.Create(8),change.After);
    }

    [Fact]
    public void Formatted_and_unformatted_nodes_have_the_same_typed_semantics()
    {
        var formatted = InspectionRuntime.InspectScalar(1.5d, static (_,_) => "custom", null);
        var plain = Scalar.Create(1.5d);
        Assert.Equal(plain,formatted);
        Assert.Equal(plain.GetHashCode(),formatted.GetHashCode());
        Assert.Equal("custom",formatted.GetDisplayValue());
    }
}
