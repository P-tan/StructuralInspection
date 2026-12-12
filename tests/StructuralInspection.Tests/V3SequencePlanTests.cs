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
        GeneratedSchemaFactory.Sequence<IReadOnlyCollection<string>, string>(v => v, () => Text);

    [Fact]
    public void Erased_sequence_uses_declared_default_unless_element_equality_is_configured()
    {
        IReadOnlyCollection<string> b = new ValueArray<string>(["a", "x"], StringComparer.OrdinalIgnoreCase);
        IReadOnlyCollection<string> a = new ValueList<string>(["A", "y", "z"], StringComparer.OrdinalIgnoreCase);
        var before = Sequence.Inspect(b);
        var after = Sequence.Inspect(a);
        var expected = before.CompareStructure(after).Changes.ToArray();
        Assert.Equal(before, ReflectionInspection.Inspect(b));
        Assert.Equal(after, ReflectionInspection.Inspect(a));
        Assert.Equal(expected, Sequence.CompareStructure(b, a).Changes.ToArray());
        Assert.Equal(expected, ReflectionInspection.CompareStructure(b, a).Changes.ToArray());
        Assert.Equal(3, expected.Length);
        IReadOnlyCollection<string> other = new ValueArray<string>(["a", "x"]);
        Assert.Empty(Sequence.CompareStructure(b, other).Changes);
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        var configured = builder.Build();
        var custom = Sequence.CompareStructure(b,a,configured).Changes.ToArray();
        Assert.Equal(2,custom.Length);
        Assert.Equal(custom,ReflectionInspection.CompareStructure(b,a,configured).Changes.ToArray());
        Assert.Equal(custom,Sequence.Inspect(b,configured).CompareStructure(Sequence.Inspect(a,configured)).Changes.ToArray());
        Assert.Equal(Sequence.Inspect(b).CompareStructure(Sequence.Inspect(other)).Changes.ToArray(),
            Sequence.CompareStructure(b, other).Changes.ToArray());
    }

    [Fact]
    public void Structural_sequence_diffs_only_changed_members()
    {
        var number = GeneratedSchema<int>.Scalar(null,null,null);
        var item = GeneratedSchema<Item>.Object(
            GeneratedMember<Item>.Create(new PathSegment.Member("Value", "Value", typeof(Item)), v => v.Value, () => number));
        var schema = GeneratedSchemaFactory.Sequence<Item[], Item>(v => v, () => item);
        Item[] b = [new(1), new(2)], a = [new(1), new(3), new(4)];
        var before = schema.Inspect(b);
        var after = schema.Inspect(a);
        var expected = before.CompareStructure(after).Changes.ToArray();
        Assert.Equal(expected, schema.CompareStructure(b, a).Changes.ToArray());
        Assert.Equal(expected, ReflectionInspection.CompareStructure(b, a).Changes.ToArray());
        Assert.Equal(before, ReflectionInspection.Inspect(b));
        Assert.Equal(after, ReflectionInspection.Inspect(a));
        Assert.Collection(expected,
            change => Assert.IsType<Node.Scalar>(Assert.IsType<Delta.Modified>(change).After),
            change => Assert.IsType<Node.Group>(Assert.IsType<Delta.Added>(change).After));
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Root_sequence_captures_non_indexable_structure_once(bool reflection)
    {
        var number=GeneratedSchema<int>.Scalar(null,null,null);
        var item=GeneratedSchema<Item>.Object(
            GeneratedMember<Item>.Create(new PathSegment.Member("Value","Value",typeof(Item)),
                v=>v.Value,()=>number));
        var schema=GeneratedSchemaFactory.Sequence<IReadOnlyCollection<Item>,Item>(v=>v,()=>item);
        int reads=0,disposals=0;
        var before=new TrackedItems(new Item(1),()=>reads++,()=>disposals++);
        var after=new TrackedItems(new Item(2),()=>reads++,()=>disposals++);
        var changes=reflection?ReflectionInspection.CompareStructure<IReadOnlyCollection<Item>>(before,after).Changes:
            schema.CompareStructure(before,after).Changes;
        Assert.Equal(0,reads);
        Assert.Equal(0,disposals);
        Assert.True(changes.Any());
        Assert.Single(changes);
        Assert.Equal(4,reads);
        Assert.Equal(2,disposals);
    }

    private sealed class TrackedItems(Item first,Action read,Action disposed):IReadOnlyCollection<Item>
    {
        public int Count=>2;
        public IEnumerator<Item> GetEnumerator()
        {
            try
            {
                read();
                yield return first;
                read();
                yield return new Item(0);
            }
            finally { disposed(); }
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    public sealed record Item(int Value);
}
