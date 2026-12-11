using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4IdentityFirstProbeTests
{
    private sealed record Row(string Key, double Value);
    private static readonly IInspectionEquality Policy =
        InspectionIdentity.CreateTyped(StringComparer.OrdinalIgnoreCase, "probe-ignore-case");

    private static InspectionNode.Group Build(Row[] rows, Action onRead, bool lazy)
    {
        var keys = rows.Select(row=>new PathSegment.Key(row.Key, Policy)).ToImmutableArray();
        InspectionNode Child(int i)
        {
            onRead();
            return InspectionNode.Scalar.Create(keys[i],rows[i].Value);
        }
        return lazy
            ? InspectionNode.Group.DeferredKeyedSequenceForProbe(PathSegment.Root.Instance,
                keys,Policy,Child,typeof(Row[]))
            : new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.KeyedSequence,
                Enumerable.Range(0,rows.Length).Select(Child).ToImmutableArray(),Policy,
                declaredType:typeof(Row[]));
    }

    [Fact]
    public void Key_index_does_not_materialize_unrelated_payloads_for_first_change()
    {
        Row[] left=[new("A",1),new("B",2),new("C",3)];
        Row[] right=[new("a",10),new("c",3),new("b",20),new("D",4)];
        int calls=0;
        var before=Build(left,()=>calls++,true);
        var after=Build(right,()=>calls++,true);
        var comparison=SnapshotComparison.CompareDeferredForProbe(before,after);
        Assert.Equal(0,calls);
        Assert.Equal(3,before.Children.Count);
        Assert.Equal(0,calls);
        var first=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Equal(2,calls);
        Assert.Equal("A",Assert.IsType<PathSegment.Key>(first.Before.Segment).Value);
        Assert.Equal("a",Assert.IsType<PathSegment.Key>(first.After.Segment).Value);
        Assert.Same(first,comparison.Changes.First());
        Assert.Equal(2,calls);
        var expected=Build(left,static ()=>{},false).Compare(Build(right,static ()=>{},false));
        Assert.Equal(expected.Changes.ToArray(),comparison.Changes.ToArray());
        Assert.Equal(7,calls);
        Assert.Equal(expected.Changes,comparison.Materialize().Changes);
        Assert.Equal(7,calls);
    }

    [Fact]
    public void Comparer_equivalent_duplicate_is_rejected_without_payload_reads()
    {
        int calls=0;
        Assert.Throws<ArgumentException>(()=>Build([new("a",1),new("A",2)],()=>calls++,true));
        Assert.Equal(0,calls);
    }

    [Fact]
    public void Empty_keyed_group_preserves_policy_and_full_equality()
    {
        var lazy=Build([],static ()=>throw new InvalidOperationException(),true);
        var eager=Build([],static ()=>throw new InvalidOperationException(),false);
        Assert.Equal(eager,lazy);
        Assert.Equal(eager.GetHashCode(),lazy.GetHashCode());
        Assert.Empty(SnapshotComparison.CompareDeferredForProbe(eager,lazy).Changes);
    }
}
