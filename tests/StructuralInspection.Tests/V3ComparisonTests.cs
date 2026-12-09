using System.Collections.Immutable;
using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;
using Path = StructuralInspection.V3.InspectionPath;

namespace StructuralInspection.Tests;

public sealed class V3ComparisonTests
{
    private static Node.Group Sequence(params int[] values) =>
        new(Segment.Root.Instance, GroupKind.Sequence, values.Select((v,i) =>
            (Node)Node.Scalar.Create(new Segment.Index(i),v)).ToImmutableArray());

    [Fact]
    public void Full_comparison_has_the_same_changes_as_lazy_diff_for_all_small_sequences()
    {
        var words = Enumerable.Range(0,5).SelectMany(n => Enumerable.Range(0,1 << n)
            .Select(bits => Enumerable.Range(0,n).Select(i => (bits >> i) & 1).ToArray())).ToArray();
        foreach (var before in words)
        foreach (var after in words)
        {
            var b = Sequence(before);
            var a = Sequence(after);
            var result = b.Compare(a);
            Assert.Equal(b.Diff(a).ToArray(),result.Changes.ToArray());
            Assert.Equal(!b.Equals(a),result.Root.HasChanges);
            Assert.Same(b,result.Before);
            Assert.Same(a,result.After);
            Assert.Equal(Math.Max(before.Length,after.Length),result.Root.Children.Length);
            foreach (var row in result.Root.Children)
            {
                if (row.BeforeIndex is int i)
                {
                    Assert.Same(b.Children[i],row.Before);
                    Assert.True(b.TryGetNode(row.BeforePath!,out var found));
                    Assert.Same(row.Before,found);
                }
                else
                {
                    Assert.Null(row.Before);
                    Assert.Null(row.BeforePath);
                }
                if (row.AfterIndex is int j)
                {
                    Assert.Same(a.Children[j],row.After);
                    Assert.True(a.TryGetNode(row.AfterPath!,out var found));
                    Assert.Same(row.After,found);
                }
                else
                {
                    Assert.Null(row.After);
                    Assert.Null(row.AfterPath);
                }
                if (row.DirectChange is { } change)
                    Assert.Contains(result.Changes,c => ReferenceEquals(c,change));
            }
        }
    }

    [Fact]
    public void Keyed_alignment_retains_both_actual_paths_and_relative_order()
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var policy = InspectionIdentity.CreateTyped<string>(comparer);
        Node Item(string key,int value) => new Node.Group(Segment.Key.Create(key,comparer),GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Area"),value)]);
        var b = new Node.Group(Segment.Root.Instance,GroupKind.KeyedSequence,
            [Item("A",1),Item("B",2),Item("C",3)],policy);
        var a = new Node.Group(Segment.Root.Instance,GroupKind.KeyedSequence,
            [Item("b",20),Item("a",1),Item("D",4)],policy);
        var result = b.Compare(a);
        Assert.Equal(b.Diff(a).ToArray(),result.Changes.ToArray());
        Assert.IsType<Delta.Reordered>(result.Root.DirectChange);
        Assert.Equal(4,result.Changes.Length);
        var row = Assert.Single(result.Root.Children,x => x.After?.Segment is Segment.Key { Value: "b" });
        Assert.Equal(1,row.BeforeIndex);
        Assert.Equal(0,row.AfterIndex);
        Assert.Equal("B",Assert.IsType<Segment.Key>(row.BeforePath!.LastSegment).Value);
        Assert.Equal("b",Assert.IsType<Segment.Key>(row.AfterPath!.LastSegment).Value);
        var leaf = Assert.Single(row.Children);
        Assert.Equal("B",Assert.IsType<Segment.Key>(leaf.BeforePath!.First()).Value);
        Assert.Equal("b",Assert.IsType<Segment.Key>(leaf.AfterPath!.First()).Value);
        Assert.Same(leaf.DirectChange,Assert.Single(result.Changes.OfType<Delta.Modified>()));
        var unchanged = Assert.Single(result.Root.Children,x => x.After?.Segment is Segment.Key { Value: "a" });
        Assert.False(unchanged.HasChanges);
        Assert.NotNull(unchanged.BeforePath);
        Assert.NotNull(unchanged.AfterPath);
    }

    [Fact]
    public void Structural_boundaries_and_added_subtrees_retain_the_original_nodes()
    {
        var segment = new Segment.Member("Item");
        var old = Node.Scalar.Create<string?>(segment,null);
        var replacement = new Node.Group(segment,GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Value"),42)]);
        var empty = new Node.Group(new Segment.Member("Empty"),GroupKind.Object,[]);
        var b = new Node.Group(Segment.Root.Instance,GroupKind.Object,[old]);
        var a = new Node.Group(Segment.Root.Instance,GroupKind.Object,[replacement,empty]);
        var result = b.Compare(a);
        Assert.Equal(b.Diff(a).ToArray(),result.Changes.ToArray());
        var changed = Assert.Single(result.Root.Children,x => ReferenceEquals(x.Before,old));
        Assert.True(changed.IsBoundary);
        Assert.Same(replacement,changed.After);
        Assert.Empty(changed.Children);
        Assert.IsType<Delta.Modified>(changed.DirectChange);
        var added = Assert.Single(result.Root.Children,x => ReferenceEquals(x.After,empty));
        Assert.Null(added.Before);
        Assert.Null(added.BeforePath);
        Assert.Same(empty,Assert.IsType<Delta.Added>(added.DirectChange).After);
        Assert.Empty(added.Children);
        Assert.False(b.Compare(b).Root.HasChanges);
        Assert.Single(b.Compare(b).Root.Children);
    }

    private sealed class CounterComparer : IEqualityComparer<int>
    {
        internal int Calls { get; private set; }
        public bool Equals(int a,int b) { Calls++; return a == b; }
        public int GetHashCode(int value) => value;
    }

    [Fact]
    public void Snapshot_diff_stays_lazy_and_full_comparison_does_not_repeat_scalar_comparison()
    {
        var comparer = new CounterComparer();
        Node.Group Make(int[] values) => new(Segment.Root.Instance,GroupKind.Sequence,
            values.Select((v,i) => (Node)Node.Scalar.Create(new Segment.Index(i),v,comparer)).ToImmutableArray());
        var b = Make([1,2,3]);
        var a = Make([9,2,8]);
        var diff = b.Diff(a);
        Assert.Equal(0,comparer.Calls);
        Assert.True(diff.Any());
        Assert.Equal(1,comparer.Calls);
        var result = b.Compare(a);
        Assert.Equal(4,comparer.Calls);
        Assert.Equal(2,result.Changes.Length);
        Assert.True(result.Root.HasChanges);
        Assert.False(result.Root.Children[1].HasChanges);
        Assert.Equal(4,comparer.Calls);
    }
}
