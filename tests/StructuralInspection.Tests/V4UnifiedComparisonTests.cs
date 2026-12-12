using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class V4ComparisonFixture(int first, int last, bool failLast = false)
{
    private int firstReads, lastReads;
    public int A { get { Interlocked.Increment(ref firstReads); return first; } }
    public int Z
    {
        get
        {
            Interlocked.Increment(ref lastReads);
            return failLast ? throw new InvalidOperationException("last getter failed") : last;
        }
    }
    public int FirstReads() => firstReads;
    public int LastReads() => lastReads;
}

public sealed class V4UnifiedComparisonTests
{
    private static Comparison CompareStructure(V4ComparisonFixture before, V4ComparisonFixture after, bool reflection)
        => reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Partial_enumeration_and_failure_share_the_original_nodes(bool reflection)
    {
        var before = new V4ComparisonFixture(1, 3);
        var after = new V4ComparisonFixture(2, 4, failLast:true);
        var comparison = CompareStructure(before, after, reflection);
        Assert.Equal(0, before.FirstReads() + before.LastReads() + after.FirstReads() + after.LastReads());
        Assert.True(comparison.HasChanges);
        Assert.Equal(1, before.FirstReads());
        Assert.Equal(1, after.FirstReads());
        Assert.Equal(0, before.LastReads() + after.LastReads());

        var first = Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.True(comparison.Before.TryGetNode(first.Path, out var left));
        Assert.True(comparison.After.TryGetNode(first.Path, out var right));
        Assert.Same(first.Before, left);
        Assert.Same(first.After, right);
        var error = Assert.Throws<InvalidOperationException>(() => comparison.Changes.ToArray());
        Assert.Equal("last getter failed", error.Message);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => comparison.Changes.ToArray()));
        Assert.Same(first, comparison.Changes.First());
        Assert.True(comparison.HasChanges);
        Assert.Equal(1, before.FirstReads());
        Assert.Equal(1, after.FirstReads());
        Assert.Equal(1, before.LastReads());
        Assert.Equal(1, after.LastReads());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Concurrent_enumeration_and_projection_reuse_event_and_node_instances(bool reflection)
    {
        var before = new V4ComparisonFixture(1, 3);
        var after = new V4ComparisonFixture(2, 4);
        var comparison = CompareStructure(before, after, reflection);
        var expected = comparison.Changes.First();
        Parallel.For(0, 32, _ =>
        {
            var all = comparison.Changes.ToArray();
            Assert.Equal(2, all.Length);
            Assert.Same(expected, all[0]);
            Assert.True(comparison.HasChanges);
        });
        var changes = comparison.Changes.ToArray();
        var projection = comparison.Project(changesOnly:false);
        Assert.Equal(2, projection.Changes.Count);
        foreach (var change in changes)
        {
            var modified = Assert.IsType<Change.Modified>(change);
            Assert.True(comparison.Before.TryGetNode(change.Path, out var left));
            Assert.True(comparison.After.TryGetNode(change.Path, out var right));
            Assert.Same(modified.Before, left);
            Assert.Same(modified.After, right);
            Assert.Contains(projection.Changes, x => ReferenceEquals(x.Change, change));
        }
        Assert.Equal(1, before.FirstReads());
        Assert.Equal(1, after.FirstReads());
        Assert.Equal(1, before.LastReads());
        Assert.Equal(1, after.LastReads());
    }
}
