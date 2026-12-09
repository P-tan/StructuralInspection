using StructuralInspection.V3;
using ValueCollections;
using Xunit;
using Delta = StructuralInspection.V3.Change;
using Node = StructuralInspection.V3.InspectionNode;

namespace StructuralInspection.Tests;

public sealed class V3SequencePlanTests
{
    private static readonly GeneratedSchema<string> Text = GeneratedSchema<string>.Scalar(
        v => InspectionRuntime.InspectScalar(v, null, null));
    private static readonly GeneratedSchema<IReadOnlyCollection<string>> Sequence =
        GeneratedShapes.Sequence<IReadOnlyCollection<string>, string>(v => v, () => Text);

    [Fact]
    public void Erased_sequence_uses_declared_default_unless_element_equality_is_configured()
    {
        IReadOnlyCollection<string> b = new ValueArray<string>(["a", "x"], StringComparer.OrdinalIgnoreCase);
        IReadOnlyCollection<string> a = new ValueList<string>(["A", "y", "z"], StringComparer.OrdinalIgnoreCase);
        var before = Sequence.InspectV3(b);
        var after = Sequence.InspectV3(a);
        var expected = before.Diff(after).ToArray();
        Assert.Equal(before, ReflectionInspection.InspectV3(b));
        Assert.Equal(after, ReflectionInspection.InspectV3(a));
        Assert.Equal(expected, Sequence.DiffV3(b, a).ToArray());
        Assert.Equal(expected, ReflectionInspection.DiffV3(b, a).ToArray());
        Assert.Equal(3, expected.Length);
        IReadOnlyCollection<string> other = new ValueArray<string>(["a", "x"]);
        Assert.Empty(Sequence.DiffV3(b, other));
        var builder = InspectionOptions.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        var configured = builder.Build();
        var custom = Sequence.DiffV3(b,a,configured).ToArray();
        Assert.Equal(2,custom.Length);
        Assert.Equal(custom,ReflectionInspection.DiffV3(b,a,configured).ToArray());
        Assert.Equal(custom,Sequence.InspectV3(b,configured).Diff(Sequence.InspectV3(a,configured)).ToArray());
        Assert.Equal(Sequence.InspectV3(b).Diff(Sequence.InspectV3(other)).ToArray(),
            Sequence.DiffV3(b, other).ToArray());
    }

    [Fact]
    public void Structural_sequence_diffs_only_changed_members()
    {
        var number = GeneratedSchema<int>.Scalar(v => InspectionRuntime.InspectScalar(v, null, null));
        var item = GeneratedSchema<Item>.Object(
            GeneratedMember<Item>.Create(new Member("Value", "Value", typeof(Item)), v => v.Value, () => number));
        var schema = GeneratedShapes.Sequence<Item[], Item>(v => v, () => item);
        Item[] b = [new(1), new(2)], a = [new(1), new(3), new(4)];
        var before = schema.InspectV3(b);
        var after = schema.InspectV3(a);
        var expected = before.Diff(after).ToArray();
        Assert.Equal(expected, schema.DiffV3(b, a).ToArray());
        Assert.Equal(expected, ReflectionInspection.DiffV3(b, a).ToArray());
        Assert.Equal(before, ReflectionInspection.InspectV3(b));
        Assert.Equal(after, ReflectionInspection.InspectV3(a));
        Assert.Collection(expected,
            change => Assert.IsType<Node.Scalar>(Assert.IsType<Delta.Modified>(change).After),
            change => Assert.IsType<Node.Group>(Assert.IsType<Delta.Added>(change).After));
    }

    public sealed record Item(int Value);
}
