using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ComputedKeyTests
{
    [Fact]
    public void Computed_composite_keys_match_all_configured_comparison_paths()
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<GeneratedKeyItem>().KeyBy(x => (x.Channel, x.Name), policyId: "pair");
        builder.For<GeneratedKeyRoot>().Member(x => x.Positional).Elements<GeneratedKeyItem>().Positional();
        var options = builder.Build();
        var before = new GeneratedKeyRoot([new(1, "a", 10), new(2, null!, 20)], []);
        var after = new GeneratedKeyRoot([new(2, null!, 25), new(1, "a", 10)], []);
        var left = before.Inspect(options);
        var right = after.Inspect(options);
        var changes = before.CompareStructure(after, options).Changes.ToArray();
        Assert.Equal(ReflectionInspection.Inspect(before, options), left);
        Assert.Equal(ReflectionInspection.Inspect(after, options), right);
        Assert.Equal(ReflectionInspection.CompareStructure(before, after, options).Changes.ToArray(), changes);
        Assert.Equal(left.CompareStructure(right).Changes.ToArray(), changes);
        var reordered = Assert.IsType<Reordered>(Assert.Single(changes, x => x is Reordered));
        Assert.Equal("pair", reordered.AfterOrder[0].Policy.ExplicitId);
        Assert.Equal(typeof((int, string)), reordered.AfterOrder[0].KeyType);
        Assert.Equal((2, (string?)null), Assert.IsType<(int, string?)>(reordered.AfterOrder[0].Value));
    }

    [Fact]
    public void Member_key_by_overrides_type_rule_and_rejects_invalid_keys()
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<GeneratedKeyItem>().KeyBy(x => x.Channel);
        builder.For<GeneratedKeyRoot>().Member(x => x.Positional).Elements<GeneratedKeyItem>().KeyBy(x => x.Name);
        var options = builder.Build();
        var document = new GeneratedKeyRoot([new(1, "a", 10)], [new(1, "a", 10), new(1, "b", 20)]);
        var root = Assert.IsType<Group>(document.Inspect(options));
        var member = Assert.Single(root.Children, x => ((Member)x.Segment).Id == "Positional");
        Assert.Equal(typeof(string), Assert.IsType<Group>(member).KeyType);
        Assert.Throws<ArgumentException>(() => new GeneratedKeyRoot([new(1, "a", 10), new(1, "b", 20)], []).Inspect(options).EnumerateNodes().ToArray());
        var invalid = new GeneratedKeyRoot([], [new(1, null!, 10)]);
        Assert.Throws<ArgumentException>(() => invalid.Inspect(options).EnumerateNodes().ToArray());
        Assert.Throws<ArgumentException>(() => ReflectionInspection.Inspect(invalid, options).EnumerateNodes().ToArray());
        Assert.Throws<ArgumentNullException>(() => InspectionConfiguration.CreateBuilder().For<GeneratedKeyItem>().KeyBy<string>(null!));
    }
}
