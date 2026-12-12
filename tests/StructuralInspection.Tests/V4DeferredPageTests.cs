using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4DeferredPageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Single_slot_publishes_null_or_the_same_error_and_releases_the_factory(bool fail)
    {
        int calls = 0;
        var error = new FormatException();
        DeferredInspectionList<int?>? values = null;
        values = new(1, index =>
        {
            Assert.Equal(0, index);
            Interlocked.Increment(ref calls);
            Assert.Throws<InvalidOperationException>(() => values![0]);
            return fail ? throw error : null;
        });

        Assert.Throws<IndexOutOfRangeException>(() => values[-1]);
        Assert.Throws<IndexOutOfRangeException>(() => values[1]);
        Assert.True(values.HoldsFactory);
        Parallel.For(0, 32, _ =>
        {
            if (fail) Assert.Same(error, Assert.Throws<FormatException>(() => values[0]));
            else Assert.Null(values[0]);
        });
        Assert.Equal(1, calls);
        Assert.False(values.HoldsFactory);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(63)]
    [InlineData(64)]
    public void Boundary_failure_is_independent_of_all_other_slots(int failed)
    {
        var calls = new int[65];
        var error = new FormatException();
        var list = new DeferredInspectionList<int?>(calls.Length, i =>
        {
            calls[i]++;
            if (i == failed) throw error;
            return i == 0 ? null : i;
        });

        Assert.Same(error, Assert.Throws<FormatException>(() => list[failed]));
        for (int i = 0; i < list.Count; i++)
            if (i != failed) Assert.Equal(i == 0 ? (int?)null : i, list[i]);
        Assert.False(list.HoldsFactory);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (i == failed) Assert.Same(error, Assert.Throws<FormatException>(() => list[i]));
            else Assert.Equal(i == 0 ? (int?)null : i, list[i]);
        }
        Assert.All(calls, count => Assert.Equal(1, count));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_success_and_failure_survive_completion_of_the_outer_slot(bool outerFails)
    {
        var calls = new int[64];
        var inner = new FormatException();
        var outer = new ArgumentException();
        DeferredInspectionList<int>? list = null;
        list = new(calls.Length, i =>
        {
            Assert.Equal(1, ++calls[i]);
            if (i == 32) throw inner;
            if (i == 31)
            {
                var slots = list!;
                Assert.Equal(63, slots[63]);
                Assert.Same(inner, Assert.Throws<FormatException>(() => slots[32]));
                Assert.Throws<InvalidOperationException>(() => slots[31]);
                if (outerFails) throw outer;
            }
            return i;
        });

        for (int pass = 0; pass < 2; pass++)
        {
            if (outerFails) Assert.Same(outer, Assert.Throws<ArgumentException>(() => list[31]));
            else Assert.Equal(31, list[31]);
            Assert.Equal(63, list[63]);
            Assert.Same(inner, Assert.Throws<FormatException>(() => list[32]));
        }
        Assert.Equal(3, calls.Sum());
        Assert.True(list.HoldsFactory);
    }

    [Fact]
    public void Parallel_readers_share_values_and_failures_across_full_and_partial_pages()
    {
        var calls = new int[129];
        var values = calls.Select(_ => new object()).ToArray();
        var errors = calls.Select(_ => new FormatException()).ToArray();
        var list = new DeferredInspectionList<object>(calls.Length, i =>
        {
            Interlocked.Increment(ref calls[i]);
            return i is 63 or 64 or 128 ? throw errors[i] : values[i];
        });

        Parallel.For(0, 12, reader =>
        {
            int start = reader % 3 * 64;
            for (int offset = 0; offset < list.Count; offset++)
            {
                int i = (start + offset) % list.Count;
                if (i is 63 or 64 or 128) Assert.Same(errors[i], Assert.Throws<FormatException>(() => list[i]));
                else Assert.Same(values[i], list[i]);
            }
        });
        Assert.False(list.HoldsFactory);
        Assert.All(calls, count => Assert.Equal(1, count));
    }
}
