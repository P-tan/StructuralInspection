namespace StructuralInspection.V3;

// Only changed positions leave this kernel. Neither result nodes nor paths
// are constructed for equal values. Keep the default array loop specialized
// so primitive EqualityComparer<T>.Default remains visible to the JIT.
internal static class ScalarSequenceKernel
{
    internal readonly record struct Difference<T>(int Index, bool HasBefore, T Before, bool HasAfter, T After);

    internal static IEnumerable<Difference<T>> Compare<T>(IEnumerable<T> before, IEnumerable<T> after,
        IEqualityComparer<T> comparer)
    {
        if (ReferenceEquals(before, after)) return Array.Empty<Difference<T>>();
        if (before is T[] b && after is T[] a)
            return ReferenceEquals(comparer, EqualityComparer<T>.Default)
                ? DefaultArray(b, a) : CustomArray(b, a, comparer);
        return Enumerate(before, after, comparer);
    }

    private static bool Equal<T>(T before, T after, IEqualityComparer<T> comparer)
        => before is null || after is null ? before is null && after is null : comparer.Equals(before, after);

    private static IEnumerable<Difference<T>> DefaultArray<T>(T[] before, T[] after)
    {
        int common = Math.Min(before.Length, after.Length);
        for (int i = 0; i < common; i++)
            if (!EqualityComparer<T>.Default.Equals(before[i], after[i]))
                yield return new(i, true, before[i], true, after[i]);
        for (int i = common; i < before.Length; i++)
            yield return new(i, true, before[i], false, default!);
        for (int i = common; i < after.Length; i++)
            yield return new(i, false, default!, true, after[i]);
    }

    private static IEnumerable<Difference<T>> CustomArray<T>(T[] before, T[] after, IEqualityComparer<T> comparer)
    {
        int common = Math.Min(before.Length, after.Length);
        for (int i = 0; i < common; i++)
            if (!Equal(before[i], after[i], comparer))
                yield return new(i, true, before[i], true, after[i]);
        for (int i = common; i < before.Length; i++)
            yield return new(i, true, before[i], false, default!);
        for (int i = common; i < after.Length; i++)
            yield return new(i, false, default!, true, after[i]);
    }

    private static IEnumerable<Difference<T>> Enumerate<T>(IEnumerable<T> before, IEnumerable<T> after,
        IEqualityComparer<T> comparer)
    {
        using var b = before.GetEnumerator();
        using var a = after.GetEnumerator();
        int i = 0;
        while (true)
        {
            bool hasBefore = b.MoveNext(), hasAfter = a.MoveNext();
            if (!hasBefore && !hasAfter) yield break;
            if (!hasBefore)
                yield return new(i, false, default!, true, a.Current);
            else if (!hasAfter)
                yield return new(i, true, b.Current, false, default!);
            else
            {
                var old = b.Current;
                var current = a.Current;
                if (!Equal(old, current, comparer))
                    yield return new(i, true, old, true, current);
            }
            i++;
        }
    }
}
