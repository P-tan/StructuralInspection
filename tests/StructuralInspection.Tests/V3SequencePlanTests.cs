using StructuralInspection.Generated;
using ValueCollections;
using Xunit;
using Delta = StructuralInspection.Change;
using Node = StructuralInspection.InspectionNode;

namespace StructuralInspection.Tests;

public sealed class V3SequencePlanTests
{
    private static readonly GeneratedSchema<string> Text = GeneratedSchema<string>.Scalar(null,null,null);
    private static readonly GeneratedSchema<IReadOnlyCollection<string>> Sequence =
        GeneratedShapes.Sequence<IReadOnlyCollection<string>, string>(v => v, () => Text);

    [Fact]
    public void Erased_sequence_uses_declared_default_unless_element_equality_is_configured()
    {
        IReadOnlyCollection<string> b = new ValueArray<string>(["a", "x"], StringComparer.OrdinalIgnoreCase);
        IReadOnlyCollection<string> a = new ValueList<string>(["A", "y", "z"], StringComparer.OrdinalIgnoreCase);
        var before = Sequence.Inspect(b);
        var after = Sequence.Inspect(a);
        var expected = before.Diff(after).ToArray();
        Assert.Equal(before, ReflectionInspection.Inspect(b));
        Assert.Equal(after, ReflectionInspection.Inspect(a));
        Assert.Equal(expected, Sequence.Diff(b, a).ToArray());
        Assert.Equal(expected, ReflectionInspection.Diff(b, a).ToArray());
        Assert.Equal(3, expected.Length);
        IReadOnlyCollection<string> other = new ValueArray<string>(["a", "x"]);
        Assert.Empty(Sequence.Diff(b, other));
        var builder = InspectionOptions.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        var configured = builder.Build();
        var custom = Sequence.Diff(b,a,configured).ToArray();
        Assert.Equal(2,custom.Length);
        Assert.Equal(custom,ReflectionInspection.Diff(b,a,configured).ToArray());
        Assert.Equal(custom,Sequence.Inspect(b,configured).Diff(Sequence.Inspect(a,configured)).ToArray());
        Assert.Equal(Sequence.Inspect(b).Diff(Sequence.Inspect(other)).ToArray(),
            Sequence.Diff(b, other).ToArray());
    }

    [Fact]
    public void Structural_sequence_diffs_only_changed_members()
    {
        var number = GeneratedSchema<int>.Scalar(null,null,null);
        var item = GeneratedSchema<Item>.Object(
            GeneratedMember<Item>.Create(new PathSegment.Member("Value", "Value", typeof(Item)), v => v.Value, () => number));
        var schema = GeneratedShapes.Sequence<Item[], Item>(v => v, () => item);
        Item[] b = [new(1), new(2)], a = [new(1), new(3), new(4)];
        var before = schema.Inspect(b);
        var after = schema.Inspect(a);
        var expected = before.Diff(after).ToArray();
        Assert.Equal(expected, schema.Diff(b, a).ToArray());
        Assert.Equal(expected, ReflectionInspection.Diff(b, a).ToArray());
        Assert.Equal(before, ReflectionInspection.Inspect(b));
        Assert.Equal(after, ReflectionInspection.Inspect(a));
        Assert.Collection(expected,
            change => Assert.IsType<Node.Scalar>(Assert.IsType<Delta.Modified>(change).After),
            change => Assert.IsType<Node.Group>(Assert.IsType<Delta.Added>(change).After));
    }

    public sealed record Item(int Value);
}
