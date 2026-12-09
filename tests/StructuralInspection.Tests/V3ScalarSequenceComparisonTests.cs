using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;
using Path = StructuralInspection.V3.InspectionPath;

namespace StructuralInspection.Tests;

public sealed class V3ScalarSequenceComparisonTests
{
    [Fact]
    public void Direct_results_agree_with_snapshot_for_all_small_sequences()
    {
        var words = Enumerable.Range(0, 5).SelectMany(n => Enumerable.Range(0, 1 << n)
            .Select(bits => Enumerable.Range(0, n).Select(i => (bits >> i) & 1).ToArray())).ToArray();
        var comparer = EqualityComparer<int>.Default;
        foreach (var b in words)
        foreach (var a in words)
        {
            var before = ScalarSequenceComparison.Inspect(b, Segment.Root.Instance, comparer);
            var after = ScalarSequenceComparison.Inspect(a, Segment.Root.Instance, comparer);
            var expected = before.Diff(after).ToArray();
            Assert.Equal(expected, ScalarSequenceComparison.Diff(b, a, Path.Root, comparer, comparer).ToArray());
            Assert.Equal(expected, ScalarSequenceComparison.Diff(b.Select(x => x), a.Select(x => x),
                Path.Root, comparer, comparer).ToArray());
        }
    }

    [Fact]
    public void Custom_comparer_preserves_null_and_both_payloads()
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        string?[] b = ["a", null, "x"];
        string?[] a = ["A", "", null, null];
        var before = ScalarSequenceComparison.Inspect(b, Segment.Root.Instance, comparer);
        var after = ScalarSequenceComparison.Inspect(a, Segment.Root.Instance, comparer);
        var changes = ScalarSequenceComparison.Diff(b, a, Path.Root, comparer, comparer).ToArray();
        Assert.Equal(before.Diff(after).ToArray(), changes);
        Assert.Collection(changes,
            change => { var m = Assert.IsType<Delta.Modified>(change); Assert.Null(Assert.IsType<Node.Scalar>(m.Before).Value); },
            change => { var m = Assert.IsType<Delta.Modified>(change); Assert.Null(Assert.IsType<Node.Scalar>(m.After).Value); },
            change => { var m = Assert.IsType<Delta.Added>(change); Assert.Equal(3, m.AfterIndex); });
    }

    [Fact]
    public void Policy_boundary_is_retained_even_for_the_same_empty_input()
    {
        string[] empty = [];
        var b = ScalarSequenceComparison.Inspect(empty, Segment.Root.Instance, StringComparer.Ordinal);
        var a = ScalarSequenceComparison.Inspect(empty, Segment.Root.Instance, StringComparer.OrdinalIgnoreCase);
        var change = Assert.IsType<Delta.Modified>(Assert.Single(ScalarSequenceComparison.Diff(empty, empty,
            Path.Root, StringComparer.Ordinal, StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(CollectionPolicyChange.ValueEquality, change.PolicyChanges);
        Assert.Equal(Assert.Single(b.Diff(a)), change);
    }

    [Fact]
    public void Direct_diff_is_lazy_and_disposes_both_enumerators_on_short_circuit()
    {
        int reads = 0, disposed = 0;
        IEnumerable<int> Values(int first)
        {
            try
            {
                reads++;
                yield return first;
                throw new InvalidOperationException("The suffix must not be read.");
            }
            finally { disposed++; }
        }
        var comparer = EqualityComparer<int>.Default;
        var changes = ScalarSequenceComparison.Diff(Values(1), Values(2), Path.Root, comparer, comparer);
        Assert.Equal(0, reads);
        Assert.True(changes.Any());
        Assert.Equal(2, reads);
        Assert.Equal(2, disposed);
    }
}
