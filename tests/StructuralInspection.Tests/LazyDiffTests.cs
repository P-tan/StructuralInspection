using StructuralInspection;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record LazySample(IReadOnlyCollection<int> Values);

public sealed class LazyDiffTests
{
    private sealed class Tracked(params int[] values) : IReadOnlyCollection<int>
    {
        public int Reads { get; private set; }
        public int Disposals { get; private set; }
        public int Count => values.Length;
        public IEnumerator<int> GetEnumerator()
        {
            try { foreach (var value in values) { Reads++; yield return value; } }
            finally { Disposals++; }
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void Non_indexable_sources_are_captured_once_and_disposed()
    {
        var a = new Tracked(1, 2, 3);
        var b = new Tracked(9, 2, 3);
        var comparison = new LazySample(a).CompareStructure(new LazySample(b));
        Assert.Equal(0, a.Reads);
        Assert.True(comparison.HasChanges);
        Assert.Equal(3, a.Reads);
        Assert.Equal(3, b.Reads);
        Assert.Equal(1, a.Disposals);
        Assert.Equal(1, b.Disposals);
        var change = Assert.Single(comparison.Changes);
        Assert.Same(change, Assert.Single(comparison.Changes));
        Assert.Equal(3, a.Reads);
        Assert.Equal(3, b.Reads);
        Assert.Equal(1, a.Disposals);
        Assert.Equal(1, b.Disposals);
    }

    [Fact]
    public void Array_fast_path_preserves_changes_and_order()
    {
        var a = new LazySample(new[] { 1, 2, 3 });
        var b = new LazySample(new[] { 1, 9 });
        var changes = a.CompareStructure(b).Changes.ToArray();
        Assert.Collection(changes,
            x => { var change=Assert.IsType<Modified>(x); Assert.Equal(new StructuralInspection.PathSegment.Index(1), x.Path.LastSegment!); Assert.Equal(2, Assert.IsType<Scalar>(change.Before).Value); },
            x => { Assert.Equal(2,Assert.IsType<Removed>(x).BeforeIndex); });
        Assert.IsType<Added>(b.CompareStructure(a).Changes.Last());
    }

    [Fact]
    public void Equal_values_traverse_all_elements()
    {
        var a = new Tracked(1, 2, 3);
        var b = new Tracked(1, 2, 3);
        Assert.False(new LazySample(a).CompareStructure(new LazySample(b)).HasChanges);
        Assert.Equal(3, a.Reads);
        Assert.Equal(1, b.Disposals);
    }
}
