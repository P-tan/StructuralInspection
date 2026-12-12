using System.Collections.Immutable;
using StructuralInspection.Generated;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Delta = StructuralInspection.Change;
using Path = StructuralInspection.InspectionPath;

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
            var result = b.CompareStructure(a);
            var expectedCount=Enumerable.Range(0,Math.Max(before.Length,after.Length)).Count(i=>i>=before.Length||i>=after.Length||before[i]!=after[i]);
            Assert.Equal(expectedCount,result.Changes.Count());
            Assert.Equal(expectedCount!=0,result.HasChanges);
            Assert.Same(b,result.Before);
            Assert.Same(a,result.After);
            Assert.Equal(Math.Max(before.Length,after.Length),result.Root.Children.Count);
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
        var result = b.CompareStructure(a);
        Assert.Equal(b.CompareStructure(a).Changes.ToArray(),result.Changes.ToArray());
        Assert.IsType<Delta.Reordered>(result.Root.DirectChange);
        Assert.Equal(4,result.Changes.Count());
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
        var result = b.CompareStructure(a);
        Assert.Equal(b.CompareStructure(a).Changes.ToArray(),result.Changes.ToArray());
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
        Assert.False(b.CompareStructure(b).Root.HasChanges);
        Assert.Single(b.CompareStructure(b).Root.Children);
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
        var result = b.CompareStructure(a);
        Assert.Equal(0,comparer.Calls);
        Assert.True(result.HasChanges);
        Assert.Equal(1,comparer.Calls);
        Assert.Equal(2,result.Changes.Count());
        Assert.True(result.Root.HasChanges);
        Assert.False(result.Root.Children[1].HasChanges);
        Assert.Equal(3,comparer.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Domain_compare_reads_each_side_once_and_supports_reusable_snapshots(bool reflection)
    {
        var left=new V3CompareEntrySample(1,2);
        var right=new V3CompareEntrySample(3,2);
        var comparison=reflection?ReflectionInspection.CompareStructure(left,right):left.CompareStructure(right);
        Assert.Equal(0,left.Reads());
        Assert.Equal(0,right.Reads());
        Assert.True(comparison.HasChanges);
        Assert.Equal(1,left.Reads());
        Assert.Equal(1,right.Reads());
        var change=Assert.IsType<Delta.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal("A",Assert.IsType<Segment.Member>(change.Path.LastSegment).Id);
        Assert.Equal(1,Assert.IsType<Node.Scalar>(change.Before).Value);
        Assert.Equal(3,Assert.IsType<Node.Scalar>(change.After).Value);
        var reused=comparison.Before.CompareStructure(comparison.After);
        Assert.Same(comparison.Before,reused.Before);
        Assert.Same(comparison.After,reused.After);
        Assert.Equal(comparison.Changes,reused.Changes);
        Assert.Equal(2,left.Reads());
        Assert.Equal(2,right.Reads());
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V3CompareEntrySample>().Member(x=>x.A).Ignore();
        var options=builder.Build();
        var configured=reflection?ReflectionInspection.CompareStructure(left,right,options):left.CompareStructure(right,options);
        Assert.Empty(configured.Changes);
        Assert.Single(Assert.IsType<Node.Group>(configured.Before).Children);
    }

    [Fact]
    public void Generated_and_reflection_compare_match_direct_diff()
    {
        var before=new V3CompareEntrySample(1,2);
        var after=new V3CompareEntrySample(3,4);
        var result=before.CompareStructure(after);
        var reflected=ReflectionInspection.CompareStructure(before,after);
        Assert.Equal(before.CompareStructure(after).Changes.ToArray(),result.Changes.ToArray());
        Assert.Equal(result.Before,reflected.Before);
        Assert.Equal(result.After,reflected.After);
        Assert.Equal(result.Changes,reflected.Changes);
        Assert.Equal(result.Changes,result.Before.CompareStructure(result.After).Changes);
    }
}

[GenerateInspection]
public sealed class V3CompareEntrySample(int a,int b)
{
    private int reads;
    public int A { get { reads++;return a; } }
    public int B { get { reads++;return b; } }
    public int Reads()=>reads;
}
