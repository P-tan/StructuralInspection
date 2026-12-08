using ValueCollections;

namespace StructuralInspection;

// Feasibility spike: use one typed array walk with statically selected row policy.
// No inspection nodes, paths, or boxed values are needed to advance the cursor.
internal enum ScalarArrayRowKind { Unchanged, Modified, Removed, Added }

internal interface IScalarArrayRowMode
{
    static abstract bool IncludeUnchanged { get; }
}

internal readonly struct ChangedScalarRows : IScalarArrayRowMode
{
    public static bool IncludeUnchanged => false;
}

internal readonly struct AllScalarRows : IScalarArrayRowMode
{
    public static bool IncludeUnchanged => true;
}

// Internal mutable cursor, consumed locally; never exposed as a public snapshot.
internal struct ScalarArrayCursor<T, TMode>
    where TMode : struct, IScalarArrayRowMode
{
    private readonly T[] before;
    private readonly T[] after;
    private readonly int common;
    private readonly int count;
    private int next;

    internal ScalarArrayCursor(T[] before, T[] after)
    {
        this.before = before;
        this.after = after;
        common = Math.Min(before.Length, after.Length);
        count = Math.Max(before.Length, after.Length);
        next = 0;
        Index = -1;
        Kind = default;
    }

    internal int Index { get; private set; }
    internal ScalarArrayRowKind Kind { get; private set; }

    internal bool MoveNext()
    {
        while (next < common)
        {
            int i = next++;
            bool equal = EqualityComparer<T>.Default.Equals(before[i], after[i]);
            if (equal && !TMode.IncludeUnchanged)
                continue;
            Index = i;
            Kind = equal ? ScalarArrayRowKind.Unchanged : ScalarArrayRowKind.Modified;
            return true;
        }

        if (next >= count)
            return false;

        Index = next++;
        Kind = Index < before.Length ? ScalarArrayRowKind.Removed : ScalarArrayRowKind.Added;
        return true;
    }
}

internal static class ScalarArrayComparison
{
    // Compare against the existing default-array fast path with identical
    // Change payload construction; do not switch the production path yet.
    internal static IEnumerable<Change> Diff<T>(T[] before, T[] after,
        ValueStack<PathSegment> path, Func<T, ValueTree> inspectBefore,
        Func<T, ValueTree> inspectAfter)
        => ReferenceEquals(before, after)
            ? Array.Empty<Change>()
            : Enumerate(before, after, path, inspectBefore, inspectAfter);

    private static IEnumerable<Change> Enumerate<T>(T[] before, T[] after,
        ValueStack<PathSegment> path, Func<T, ValueTree> inspectBefore,
        Func<T, ValueTree> inspectAfter)
    {
        var cursor = new ScalarArrayCursor<T, ChangedScalarRows>(before, after);
        while (cursor.MoveNext())
        {
            int i = cursor.Index;
            var itemPath = path.Push(new Index(i));
            yield return cursor.Kind switch
            {
                ScalarArrayRowKind.Modified => new Modified(itemPath, inspectBefore(before[i]), inspectAfter(after[i])),
                ScalarArrayRowKind.Removed => new Removed(itemPath, inspectBefore(before[i]), i),
                ScalarArrayRowKind.Added => new Added(itemPath, inspectAfter(after[i]), i),
                _ => throw new InvalidOperationException("A changed-row cursor emitted an unchanged row.")
            };
        }
    }
}
