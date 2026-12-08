using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ScalarArrayKernelTests
{
    private static int[][] Words() =>
        Enumerable.Range(0, 5)
            .SelectMany(n => Enumerable.Range(0, 1 << n)
                .Select(bits => Enumerable.Range(0, n).Select(i => (bits >> i) & 1).ToArray()))
            .ToArray();

    [Fact]
    public void Changed_and_all_modes_match_independent_model_and_existing_diff()
    {
        var words = Words();
        var path = ValueStack<PathSegment>.Empty;
        foreach (var before in words)
        foreach (var after in words)
        {
            var expected = Enumerable.Range(0, Math.Max(before.Length, after.Length))
                .Select(i => (Index: i, Kind: i >= before.Length ? ScalarArrayRowKind.Added
                    : i >= after.Length ? ScalarArrayRowKind.Removed
                    : before[i] == after[i] ? ScalarArrayRowKind.Unchanged : ScalarArrayRowKind.Modified))
                .ToArray();
            var all = new ScalarArrayCursor<int, AllScalarRows>(before, after);
            var rows = new List<(int Index, ScalarArrayRowKind Kind)>();
            while (all.MoveNext())
                rows.Add((all.Index, all.Kind));
            Assert.Equal(expected, rows.ToArray());

            var changed = new ScalarArrayCursor<int, ChangedScalarRows>(before, after);
            rows.Clear();
            while (changed.MoveNext())
                rows.Add((changed.Index, changed.Kind));
            Assert.Equal(expected.Where(x => x.Kind != ScalarArrayRowKind.Unchanged).ToArray(), rows.ToArray());

            ValueTree InspectBefore(int x) => Scalar.Create($"before:{x}");
            ValueTree InspectAfter(int x) => Scalar.Create($"after:{x}");
            var baseline = InspectionRuntime.DiffScalarSequence(before, after, path, InspectBefore, InspectAfter);
            var candidate = ScalarArrayComparison.Diff(before, after, path, InspectBefore, InspectAfter);
            Assert.Equal(baseline.ToArray(), candidate.ToArray());
            Assert.Equal(baseline.ToArray(), ScalarArrayComparison.DiffScan(before, after, path, InspectBefore, InspectAfter).ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Any_only_inspects_first_changed_pair_and_does_not_compare_suffix(bool scan)
    {
        var probe = new Probe();
        var before = new[] { new Counted(1, probe), new Counted(2, probe), new Counted(3, probe) };
        var after = new[] { new Counted(1, probe), new Counted(9, probe), new Counted(8, probe) };
        int beforeReads = 0, afterReads = 0;
        ValueTree InspectBefore(Counted x) { beforeReads++; return Scalar.Create(x.Value); }
        ValueTree InspectAfter(Counted x) { afterReads++; return Scalar.Create(x.Value); }
        var changes = scan
            ? ScalarArrayComparison.DiffScan(before, after, ValueStack<PathSegment>.Empty, InspectBefore, InspectAfter)
            : ScalarArrayComparison.Diff(before, after, ValueStack<PathSegment>.Empty, InspectBefore, InspectAfter);
        Assert.Equal(0, probe.Comparisons);
        Assert.Equal(0, beforeReads + afterReads);
        Assert.True(changes.Any());
        Assert.Equal(2, probe.Comparisons);
        Assert.Equal(1, beforeReads);
        Assert.Equal(1, afterReads);
        Assert.Equal(2, changes.Count());
        Assert.Equal(5, probe.Comparisons);
        Assert.Equal(3, beforeReads);
        Assert.Equal(3, afterReads);
    }

    [Fact]
    public void All_rows_preserve_shared_array_and_default_equality_semantics()
    {
        double?[] values = [null, double.NaN, -0.0];
        double?[] other = [null, double.NaN, +0.0];
        var all = new ScalarArrayCursor<double?, AllScalarRows>(values, values);
        for (int i = 0; i < values.Length; i++)
        {
            Assert.True(all.MoveNext());
            Assert.Equal(i, all.Index);
            Assert.Equal(ScalarArrayRowKind.Unchanged, all.Kind);
        }
        Assert.False(all.MoveNext());
        Assert.False(all.MoveNext());
        var changed = new ScalarArrayCursor<double?, ChangedScalarRows>(values, other);
        Assert.False(changed.MoveNext());
    }

    private sealed class Probe { internal int Comparisons; }

    private sealed class Counted(int value, Probe probe) : IEquatable<Counted>
    {
        internal int Value => value;
        public bool Equals(Counted? other)
        {
            probe.Comparisons++;
            return other is not null && value == other.Value;
        }
        public override bool Equals(object? obj) => obj is Counted other && Equals(other);
        public override int GetHashCode() => value;
    }
}
