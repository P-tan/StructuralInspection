using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4SparseProjectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sparse_projection_leaves_unchanged_keyed_alignments_deferred(bool reflection)
    {
        var left = Enumerable.Range(0, 130).Select(i => new TypedKeyedRow(i.ToString(System.Globalization.CultureInfo.InvariantCulture), i)).ToArray();
        var right = Enumerable.Range(0, 130).Select(i => new TypedKeyedRow(i.ToString(System.Globalization.CultureInfo.InvariantCulture), i == 64 ? -i : i)).ToArray();
        var before = new TypedKeyedRoot(left);
        var after = new TypedKeyedRoot(right);
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        var rows = Assert.IsType<DeferredInspectionList<AlignmentNode>>(Assert.Single(comparison.Root.Children).Children);

        Parallel.For(0, 4, _ =>
        {
            var view = comparison.Project();
            var change = Assert.Single(view.Changes);
            Assert.Equal(ProjectionVisibility.Visible, change.Visibility);
            var visible = view.EnumerateRows().ToArray();
            Assert.Equal(4, visible.Length);
            Assert.Equal(64, visible[2].After!.Source.AfterIndex);
            Assert.Same(change.Change, visible[3].After!.DirectChange);
            Assert.Same(change.Change, Assert.Single(comparison.Changes));
        });
        // The row factory is released once every alignment has been constructed.
        Assert.True(rows.HoldsFactory);
        Assert.Equal(392, comparison.Project(changesOnly: false).EnumerateRows().Count());
        Assert.False(rows.HoldsFactory);
        Assert.All(left.Concat(right), row =>
        {
            Assert.Equal(1, row.KeyReads());
            Assert.Equal(1, row.AreaReads());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scalar_projection_skips_equal_blocks_and_keeps_unmatched_tail(bool reflection)
    {
        var values = Enumerable.Range(0, 513).ToArray();
        var before = new TypedScalarRoot(values);
        var after = new TypedScalarRoot([.. values[..512], -1, 514]);
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        var view = comparison.Project();
        var visible = view.EnumerateRows().ToArray();
        Assert.Equal(4, visible.Length);
        Assert.Equal(512, visible[2].After!.Source.AfterIndex);
        Assert.Equal(513, visible[3].After!.Source.AfterIndex);
        Assert.Null(visible[3].Before);
        Assert.Same(Assert.IsType<Change.Modified>(view.Changes[0].Change), visible[2].After!.DirectChange);
        Assert.Same(Assert.IsType<Change.Added>(view.Changes[1].Change), visible[3].After!.DirectChange);
        Assert.True(Assert.IsType<DeferredInspectionList<AlignmentNode>>(Assert.Single(comparison.Root.Children).Children).HoldsFactory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reordered_survivors_keep_both_positions_even_without_scalar_changes(bool reflection)
    {
        var before = new TypedKeyedRoot([new("a", 1), new("b", 2), new("c", 3)]);
        var after = new TypedKeyedRoot([new("a", 1), new("c", 3), new("b", 2)]);
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        var projection = comparison.Project();
        var change = Assert.Single(projection.Changes);
        Assert.IsType<Change.Reordered>(change.Change);
        Assert.Equal(ProjectionVisibility.Visible, change.Visibility);
        foreach (var order in new[] { ComparisonRowOrder.Before, ComparisonRowOrder.After })
        {
            var rows = projection.EnumerateRows(order).Skip(2).ToArray();
            Assert.Equal(new int?[] { 0, 1, 2 }, rows.Select(r => order == ComparisonRowOrder.After
                ? r.After!.Source.AfterIndex : r.Before!.Source.BeforeIndex));
            Assert.Equal(new int?[] { 0, 2, 1 }, rows.Select(r => order == ComparisonRowOrder.After
                ? r.Before!.Source.BeforeIndex : r.After!.Source.AfterIndex));
            Assert.All(rows, row => Assert.Same(row.Before!.Source, row.After!.Source));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Later_comparer_failure_is_shared_with_changes_and_full_projection(bool reflection)
    {
        var before = new TypedPositionalRoot([new(1, 2), new(3, 4)]);
        var after = new TypedPositionalRoot([new(2, 2), new(5, 4)]);
        var comparer = new ThrowOnSecondRow();
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<int>().Equality(comparer);
        var options = builder.Build();
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after, options)
            : before.CompareStructure(after, options);
        Assert.True(comparison.HasChanges);
        Assert.Equal(1, comparer.Calls);
        var error = Assert.Throws<InvalidOperationException>(() => comparison.Project());
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => comparison.Changes.ToArray()));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => comparison.Project(changesOnly: false)));
        Assert.Equal(2, comparer.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Key_matching_and_reprojection_share_custom_indexer_reads(bool reflection)
    {
        var left = new TrackedList<TypedKeyedRow>([new("a", 1), new("b", 2)]);
        var right = new TrackedList<TypedKeyedRow>([new("a", 1), new("b", 3)]);
        var before = new TypedKeyedRoot(left);
        var after = new TypedKeyedRoot(right);
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        Assert.Equal(0, left.Reads + right.Reads);
        var change = Assert.Single(comparison.Project().Changes).Change;
        Assert.Same(change, Assert.Single(comparison.Changes));
        Assert.Same(change, Assert.Single(comparison.Project().Changes).Change);
        Assert.Same(change, Assert.Single(comparison.Project(changesOnly: false).Changes).Change);
        Assert.Equal(2, left.Reads);
        Assert.Equal(2, right.Reads);
    }

    private sealed class TrackedList<T>(T[] items) : IReadOnlyList<T>
    {
        internal int Reads;
        public int Count => items.Length;
        public T this[int index] { get { Reads++; return items[index]; } }
        public IEnumerator<T> GetEnumerator() => throw new InvalidOperationException();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class ThrowOnSecondRow : IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x, int y)
        {
            Calls++;
            return x == 3 ? throw new InvalidOperationException() : x == y;
        }
        public int GetHashCode(int value) => value;
    }
}
