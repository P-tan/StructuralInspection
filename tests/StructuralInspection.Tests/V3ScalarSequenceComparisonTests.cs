using System.Collections;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Delta = StructuralInspection.Change;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3SequenceSample(IReadOnlyCollection<int> Items);

[GenerateInspection]
public sealed record V3StringSequenceSample(IReadOnlyCollection<string?> Items);

public sealed class V3ScalarSequenceComparisonTests
{
    private sealed class Collection<T>(T[] values):IReadOnlyCollection<T>
    {
        public int Count=>values.Length;
        public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)values).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    [Fact]
    public void Direct_results_agree_with_snapshot_for_all_small_sequences()
    {
        var words = Enumerable.Range(0, 5).SelectMany(n => Enumerable.Range(0, 1 << n)
            .Select(bits => Enumerable.Range(0, n).Select(i => (bits >> i) & 1).ToArray())).ToArray();
        foreach (var b in words)
        foreach (var a in words)
        {
            var before=new V3SequenceSample(b);
            var after=new V3SequenceSample(a);
            var expected=before.Inspect().CompareStructure(after.Inspect()).Changes.ToArray();
            Assert.Equal(expected,before.CompareStructure(after).Changes.ToArray());
            Assert.Equal(expected,ReflectionInspection.CompareStructure(before,after).Changes.ToArray());
            var wrappedBefore=new V3SequenceSample(new Collection<int>(b));
            var wrappedAfter=new V3SequenceSample(new Collection<int>(a));
            Assert.Equal(expected,wrappedBefore.CompareStructure(wrappedAfter).Changes.ToArray());
            Assert.Equal(expected,ReflectionInspection.CompareStructure(wrappedBefore,wrappedAfter).Changes.ToArray());
        }
    }

    [Fact]
    public void Custom_comparer_preserves_null_and_both_payloads()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string?>().Equality(StringComparer.OrdinalIgnoreCase);
        var options=builder.Build();
        var b=new V3StringSequenceSample(["a",null,"x"]);
        var a=new V3StringSequenceSample(["A","",null,null]);
        var before=b.Inspect(options);
        var after=a.Inspect(options);
        var changes=b.CompareStructure(a,options).Changes.ToArray();
        Assert.Equal(before.CompareStructure(after).Changes.ToArray(),changes);
        Assert.Equal(changes,ReflectionInspection.CompareStructure(b,a,options).Changes.ToArray());
        Assert.Collection(changes,
            change=>{var m=Assert.IsType<Delta.Modified>(change);Assert.Null(Assert.IsType<Node.Scalar>(m.Before).Value);},
            change=>{var m=Assert.IsType<Delta.Modified>(change);Assert.Null(Assert.IsType<Node.Scalar>(m.After).Value);},
            change=>{var m=Assert.IsType<Delta.Added>(change);Assert.Equal(3,m.AfterIndex);});
    }

    [Fact]
    public void Policy_boundary_is_retained_even_for_the_same_empty_input()
    {
        var empty=new V3StringSequenceSample([]);
        var b=InspectionConfiguration.CreateBuilder();
        b.For<string?>().Equality(StringComparer.Ordinal);
        var a=InspectionConfiguration.CreateBuilder();
        a.For<string?>().Equality(StringComparer.OrdinalIgnoreCase);
        var before=empty.Inspect(b.Build());
        var after=empty.Inspect(a.Build());
        var change=Assert.IsType<Delta.Modified>(Assert.Single(before.CompareStructure(after).Changes));
        Assert.Equal(CollectionPolicyChange.ValueEquality,change.PolicyChanges);
        Assert.Equal(change,Assert.Single(before.CompareStructure(after).Changes));
        Assert.Equal(change,Assert.Single(ReflectionInspection.Inspect(empty,b.Build()).CompareStructure(ReflectionInspection.Inspect(empty,a.Build())).Changes));
    }

    private sealed class Tracked(int first,Action read,Action disposed):IReadOnlyCollection<int>
    {
        public int Count=>2;
        public IEnumerator<int> GetEnumerator()
        {
            try
            {
                read();
                yield return first;
                read();
                yield return 0;
            }
            finally { disposed(); }
        }
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_sequence_captures_non_indexable_structure_once(bool reflection)
    {
        int reads=0,disposed=0;
        var before=new V3SequenceSample(new Tracked(1,()=>reads++,()=>disposed++));
        var after=new V3SequenceSample(new Tracked(2,()=>reads++,()=>disposed++));
        var changes=reflection?ReflectionInspection.CompareStructure(before,after).Changes:before.CompareStructure(after).Changes;
        Assert.Equal(0,reads);
        Assert.True(changes.Any());
        Assert.Equal(4,reads);
        Assert.Equal(2,disposed);
        Assert.Single(changes);
        Assert.Equal(4,reads);
        Assert.Equal(2,disposed);
    }
}
