using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record MemoProbeRoot(IReadOnlyList<MemoProbePeak> Peaks);

public sealed class MemoProbePeak(double area)
{
    public double Area
    {
        get
        {
            Interlocked.Increment(ref MemoProbeCounter.Reads);
            return area;
        }
    }
}

internal static class MemoProbeCounter
{
    internal static int Reads;
}

public sealed class V4MemoizedNodeProbeTests
{
    private static readonly GeneratedSchema<MemoProbePeak> PeakSchema =
        GeneratedSchema<MemoProbePeak>.Object(
            GeneratedMember<MemoProbePeak>.Create(
                new PathSegment.Member("Area", "Area", typeof(MemoProbePeak)),
                static p=>p.Area, static ()=>GeneratedSchema<double>.Scalar(null,null,null)));

    private static InspectionNode.Group Deferred(MemoProbeRoot root)
    {
        var plan = PeakSchema.Bind(new GeneratedPlanContext(InspectionOptions.Empty), default);
        var group = InspectionNode.Group.DeferredSequence(
            new PathSegment.Member("Peaks", "Peaks", typeof(MemoProbeRoot)),
            root.Peaks.Count,
            i=>plan.InspectNode(root.Peaks[i], new TraversalState(), new PathSegment.Index(i)),
            typeof(IReadOnlyList<MemoProbePeak>));
        return new InspectionNode.Group(PathSegment.Root.Instance, GroupKind.Object,
            [group], declaredType: typeof(MemoProbeRoot));
    }

    [Fact]
    public void Partial_then_full_evaluation_matches_generated_snapshot_and_never_rereads()
    {
        var data = new MemoProbeRoot([new(1), new(2), new(3)]);
        var eager = data.Inspect();
        MemoProbeCounter.Reads = 0;
        var lazy = Deferred(data);
        var group = Assert.IsType<InspectionNode.Group>(lazy.Children[0]);
        Assert.Equal(3, group.Children.Count);
        Assert.Equal(0, MemoProbeCounter.Reads);

        var item = group.Children[1];
        Assert.Equal(1, MemoProbeCounter.Reads);
        Assert.Same(item, group.Children[1]);
        Assert.Equal(1, MemoProbeCounter.Reads);
        Assert.Equal(eager, lazy);
        Assert.Equal(3, MemoProbeCounter.Reads);
        Assert.Equal(eager.GetHashCode(), lazy.GetHashCode());
        Assert.Empty(eager.Diff(lazy));
        Assert.Equal(3, MemoProbeCounter.Reads);
    }

    [Fact]
    public void Concurrent_initial_access_only_evaluates_each_slot_once()
    {
        var data = new MemoProbeRoot(Enumerable.Range(0, 64).Select(i=>new MemoProbePeak(i)).ToArray());
        MemoProbeCounter.Reads = 0;
        var group = Assert.IsType<InspectionNode.Group>(Deferred(data).Children[0]);
        Parallel.For(0, 512, i=> { _ = group.Children[i % 64]; });
        Assert.Equal(64, MemoProbeCounter.Reads);
        Parallel.For(0, 512, i=> { _ = group.Children[i % 64]; });
        Assert.Equal(64, MemoProbeCounter.Reads);
    }

    [Fact]
    public void Null_and_failure_are_terminal_and_factory_is_released()
    {
        int calls = 0;
        var list = new DeferredInspectionList<string?>(2, i =>
        {
            calls++;
            if (i == 1) throw new InvalidOperationException("fixture");
            return null;
        });
        Assert.True(list.HoldsFactory);
        Assert.Null(list[0]);
        Assert.Null(list[0]);
        Assert.Equal(1, calls);
        Assert.Throws<InvalidOperationException>(()=>list[1]);
        Assert.Throws<InvalidOperationException>(()=>list[1]);
        Assert.Equal(2, calls);
        Assert.False(list.HoldsFactory);
        var empty = new DeferredInspectionList<int>(0, _=>throw new InvalidOperationException());
        Assert.Empty(empty);
        Assert.False(empty.HoldsFactory);
    }

    [Fact]
    public void Deferred_added_boundary_compare_does_not_read_children()
    {
        var before = Deferred(new MemoProbeRoot([]));
        var after = Deferred(new MemoProbeRoot([new(1), new(2), new(3)]));
        MemoProbeCounter.Reads = 0;
        // Existing positional alignment still reads immediate element nodes.
        // A whole group addition is represented by a boundary event, so test
        // the source walk independently by comparing an absent object member.
        var empty = new InspectionNode.Group(PathSegment.Root.Instance, GroupKind.Object, []);
        var comparison = empty.Compare(after);
        var change = Assert.IsType<Change.Added>(Assert.Single(comparison.Changes));
        Assert.Equal(0, MemoProbeCounter.Reads);
        var source = Assert.Single(ProjectionSource.From(comparison).EnumerateChildren(true));
        Assert.Same(change, source.DirectChange);
        Assert.Equal(0, MemoProbeCounter.Reads);
        Assert.Equal(3, Assert.IsType<InspectionNode.Group>(source.After).Children.Count);
        Assert.Equal(0, MemoProbeCounter.Reads);
        // Existing full projection still expands the boundary.
        _ = comparison.Project();
        Assert.Equal(3, MemoProbeCounter.Reads);
        GC.KeepAlive(before);
    }

    [Fact]
    public void Shared_lazy_alignment_short_circuits_and_reuses_inspection_and_changes()
    {
        var left = new MemoProbeRoot([new(1), new(2), new(3)]);
        var right = new MemoProbeRoot([new(10), new(2), new(30)]);
        var expected = left.Compare(right);
        MemoProbeCounter.Reads = 0;
        var comparison = SnapshotComparison.CompareDeferredForProbe(Deferred(left), Deferred(right));
        Assert.Equal(0, MemoProbeCounter.Reads);

        var b = Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(
            comparison.Before).Children[0]);
        _ = b.Children[0];
        Assert.Equal(1, MemoProbeCounter.Reads);
        var first = comparison.Changes.First();
        Assert.Equal(2, MemoProbeCounter.Reads);
        Assert.True(comparison.Changes.Any());
        Assert.Same(first, comparison.Changes.First());
        Assert.Equal(2, MemoProbeCounter.Reads);

        var all = comparison.Changes.ToArray();
        Assert.Equal(expected.Changes.ToArray(), all);
        Assert.Equal(6, MemoProbeCounter.Reads);
        Assert.Same(first, all[0]);
        var materialized = comparison.Materialize();
        Assert.Same(first, materialized.Changes[0]);
        Assert.Equal(expected.Changes, materialized.Changes);
        Assert.Equal(expected.Before, comparison.Before);
        Assert.Equal(expected.After, comparison.After);
        _ = materialized.Project();
        Assert.Equal(6, MemoProbeCounter.Reads);
    }

    [Fact]
    public void Shared_lazy_alignment_parallel_enumeration_reuses_values()
    {
        var left = new MemoProbeRoot([new(1), new(2), new(3)]);
        var right = new MemoProbeRoot([new(10), new(2), new(30)]);
        MemoProbeCounter.Reads = 0;
        var comparison = SnapshotComparison.CompareDeferredForProbe(Deferred(left), Deferred(right));
        Parallel.For(0, 16, _=>Assert.Equal(2, comparison.Changes.Count()));
        Assert.Equal(6, MemoProbeCounter.Reads);
    }

    [Fact]
    public void Shared_lazy_alignment_preserves_keyed_map_set_and_reorder_semantics()
    {
        var before = new V3GeneratedIntegrationModel(1, V3GeneratedIntegrationModel.Flags.First,
            [new(1,1),new(2,2)],new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["A"]=1 },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "x" },null);
        var after = before with {
            Number=2, Bits=V3GeneratedIntegrationModel.Flags.Second,
            Peaks=[new(2,3),new(1,1),new(3,4)],
            Map=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["a"]=2 },
            Set=new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "X", "y" }, Optional=4
        };
        var expected = before.Compare(after);
        var actual = SnapshotComparison.CompareDeferredForProbe(before.Inspect(), after.Inspect());
        Assert.Equal(expected.Changes.ToArray(), actual.Changes.ToArray());
        Assert.Equal(expected.Changes, actual.Materialize().Changes);
        Assert.Single(actual.Changes, c=>c is Change.Reordered);
    }
}
