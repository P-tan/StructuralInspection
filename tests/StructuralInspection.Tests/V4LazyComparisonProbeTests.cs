using System.Runtime.ExceptionServices;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class ComparisonReplayProbeModel(int first, int last)
{
    public int First
    {
        get
        {
            Interlocked.Increment(ref ComparisonReplayProbeCounter.First);
            return first;
        }
    }

    public int Last
    {
        get
        {
            Interlocked.Increment(ref ComparisonReplayProbeCounter.Last);
            return last;
        }
    }
}

internal static class ComparisonReplayProbeCounter
{
    internal static int First;
    internal static int Last;
}

// Independent test-only spike: replay the existing direct Diff iterator.
// It deliberately does not claim that independent Before/After inspection
// shares getter evaluations with this iterator.
public sealed class V4LazyComparisonProbeTests
{
    private sealed class Replay<T>(Func<IEnumerator<T>> create) : IEnumerable<T>
    {
        private readonly object gate = new();
        private readonly List<T> cache = [];
        private Func<IEnumerator<T>>? factory = create;
        private IEnumerator<T>? source;
        private ExceptionDispatchInfo? failure;
        private bool complete;
        private bool advancing;

        private bool TryRead(int index, out T value)
        {
            lock (gate)
            {
                if (index < cache.Count)
                {
                    value = cache[index];
                    return true;
                }
                failure?.Throw();
                if (complete)
                {
                    value = default!;
                    return false;
                }

                if (advancing)
                    throw new InvalidOperationException("Reentrant comparison enumeration.");

                advancing = true;
                try
                {
                    if (source is null)
                    {
                        source = factory!();
                        factory = null;
                    }
                    if (source.MoveNext())
                    {
                        value = source.Current;
                        cache.Add(value);
                        return true;
                    }
                    var finished = source;
                    source = null;
                    complete = true;
                    finished.Dispose();
                    value = default!;
                    return false;
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                    complete = true;
                    var failed = source;
                    source = null;
                    factory = null;
                    // Preserve the original fault even if iterator cleanup fails.
                    try { failed?.Dispose(); } catch { }
                    throw;
                }
                finally { advancing = false; }
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; TryRead(i, out var value); i++)
                yield return value;
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    [Fact]
    public void Any_short_circuits_and_later_enumeration_reuses_prefix()
    {
        var before = new ComparisonReplayProbeModel(1, 10);
        var after = new ComparisonReplayProbeModel(2, 20);
        var expected = before.Diff(after).ToArray();
        ComparisonReplayProbeCounter.First = 0;
        ComparisonReplayProbeCounter.Last = 0;

        var changes = new Replay<Change>(()=>before.Diff(after).GetEnumerator());
        Assert.Equal(0, ComparisonReplayProbeCounter.First);
        Assert.Equal(0, ComparisonReplayProbeCounter.Last);
        Assert.True(changes.Any());
        Assert.Equal(2, ComparisonReplayProbeCounter.First);
        Assert.Equal(0, ComparisonReplayProbeCounter.Last);

        Assert.True(changes.Any());
        Assert.Equal(2, ComparisonReplayProbeCounter.First);
        Assert.Equal(0, ComparisonReplayProbeCounter.Last);
        Assert.Equal(expected, changes.ToArray());
        Assert.Equal(2, ComparisonReplayProbeCounter.First);
        Assert.Equal(2, ComparisonReplayProbeCounter.Last);
        Assert.Equal(expected, changes.ToArray());
        Assert.Equal(2, ComparisonReplayProbeCounter.First);
        Assert.Equal(2, ComparisonReplayProbeCounter.Last);
    }

    [Fact]
    public void Two_enumerators_and_parallel_consumers_share_the_same_progress()
    {
        int calls = 0;
        IEnumerable<int> Items()
        {
            for (int i = 0; i < 128; i++)
            {
                Interlocked.Increment(ref calls);
                yield return i;
            }
        }
        var replay = new Replay<int>(()=>Items().GetEnumerator());
        using (var first = replay.GetEnumerator())
        using (var second = replay.GetEnumerator())
        {
            Assert.True(first.MoveNext());
            Assert.True(first.MoveNext());
            Assert.True(second.MoveNext());
            Assert.Equal(0, second.Current);
            Assert.Equal(2, calls);
        }
        Parallel.For(0, 16, _=>Assert.Equal(Enumerable.Range(0,128), replay.ToArray()));
        Assert.Equal(128, calls);
    }

    [Fact]
    public void Completion_releases_iterator_and_empty_is_not_recomputed()
    {
        int starts = 0, ends = 0;
        IEnumerable<int> Items()
        {
            starts++;
            try { yield break; }
            finally { ends++; }
        }
        var replay = new Replay<int>(()=>Items().GetEnumerator());
        Assert.False(replay.Any());
        Assert.False(replay.Any());
        Assert.Equal(1, starts);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Fault_is_cached_after_valid_prefix_and_iterator_is_disposed()
    {
        int starts = 0, ends = 0;
        IEnumerable<int> Items()
        {
            starts++;
            try
            {
                yield return 42;
                throw new InvalidOperationException("fixture");
            }
            finally { ends++; }
        }
        var replay = new Replay<int>(()=>Items().GetEnumerator());
        Assert.True(replay.Any());
        Assert.Equal(42, replay.First());
        Assert.Throws<InvalidOperationException>(()=>replay.ToArray());
        Assert.Throws<InvalidOperationException>(()=>replay.ToArray());
        Assert.Equal(42, replay.First());
        Assert.Equal(1, starts);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Existing_direct_diff_and_snapshot_compare_match_for_complete_replay()
    {
        var before = new ComparisonReplayProbeModel(1, 10);
        var after = new ComparisonReplayProbeModel(2, 10);
        var expected = before.Compare(after).Changes.ToArray();
        var replay = new Replay<Change>(()=>before.Diff(after).GetEnumerator());
        Assert.Equal(expected, replay.ToArray());
    }
}
