using System.Collections.Immutable;

namespace StructuralInspection;

// Snapshot Diff and full comparison share identity matching, policy boundaries
// and change creation. Diff does not build an alignment tree.
/// <summary>取得済みルートスナップショットの比較操作。</summary>
public static class SnapshotComparison
{
    /// <summary>取得済みルート同士の差分を遅延列挙します。元のGetterは実行しません。</summary>
    /// <param name="before">変更前のルート。</param>
    /// <param name="after">変更後のルート。</param>
    public static IEnumerable<Change> Diff(this InspectionNode before, InspectionNode after)
    {
        ValidateRoots(before, after);
        return DiffCore(before, after, InspectionPath.Root);
    }

    /// <summary>取得済みのルートスナップショットを比較します。</summary>
    /// <remarks>元のスナップショットを再利用し、ドメインオブジェクトを再評価しません。</remarks>
    public static Comparison Compare(this InspectionNode before, InspectionNode after)
    {
        ValidateRoots(before, after);
        var changes = ImmutableArray.CreateBuilder<Change>();
        var root = Align(before, after, InspectionPath.Root, InspectionPath.Root,
            null, null, changes);
        return new(before, after, root, changes.ToImmutable());
    }

    private static void ValidateRoots(InspectionNode before, InspectionNode after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (!before.Segment.IsRoot || !after.Segment.IsRoot)
            throw new ArgumentException("Snapshot comparison requires root nodes.");
    }

    private static bool CompatibleGroups(InspectionNode before, InspectionNode after)
        => before is InspectionNode.Group b && after is InspectionNode.Group a &&
            b.GetPolicyChanges(a) == CollectionPolicyChange.None;

    private static Change.Modified? CompareBoundary(InspectionNode before, InspectionNode after, InspectionPath path)
        => before.ContentEquals(after) ? null : new Change.Modified(path, before, after);

    private static IEnumerable<Change> DiffCore(InspectionNode before, InspectionNode after, InspectionPath path)
    {
        if (ReferenceEquals(before, after)) yield break;
        if (!CompatibleGroups(before, after))
        {
            if (CompareBoundary(before, after, path) is { } change) yield return change;
            yield break;
        }

        foreach (var match in MatchChildren((InspectionNode.Group)before, (InspectionNode.Group)after, path))
        {
            if (match.Reorder is { } reorder)
            {
                yield return reorder;
                continue;
            }
            if (match.Before is null)
            {
                var node = match.After!;
                yield return new Change.Added(path.Append(node.Segment), node, match.AfterIndex);
            }
            else if (match.After is null)
            {
                yield return new Change.Removed(path.Append(match.Before.Segment), match.Before, match.BeforeIndex);
            }
            else if (!ReferenceEquals(match.Before, match.After))
            {
                foreach (var change in DiffCore(match.Before, match.After, path.Append(match.After.Segment)))
                    yield return change;
            }
        }
    }

    // A complete comparison is deliberately eager initially. It retains the
    // existing snapshots and the single set of changes; no domain data is read.
    private static AlignmentNode Align(InspectionNode? before, InspectionNode? after,
        InspectionPath? beforePath, InspectionPath? afterPath, int? beforeIndex, int? afterIndex,
        ImmutableArray<Change>.Builder changes)
    {
        var path = afterPath ?? beforePath!;
        Change? direct = null;
        bool boundary = false;
        ImmutableArray<AlignmentNode> children = [];
        if (before is null)
            direct = new Change.Added(path, after!, afterIndex);
        else if (after is null)
            direct = new Change.Removed(path, before, beforeIndex);
        else if (!CompatibleGroups(before, after))
        {
            direct = CompareBoundary(before, after, path);
            boundary = before is InspectionNode.Group || after is InspectionNode.Group;
        }
        else
        {
            var rows = ImmutableArray.CreateBuilder<AlignmentNode>();
            foreach (var match in MatchChildren((InspectionNode.Group)before, (InspectionNode.Group)after, path))
            {
                if (match.Reorder is { } reorder)
                {
                    direct = reorder;
                    continue;
                }
                rows.Add(Align(match.Before, match.After,
                    match.Before is null ? null : beforePath!.Append(match.Before.Segment),
                    match.After is null ? null : afterPath!.Append(match.After.Segment),
                    match.BeforeIndex, match.AfterIndex, changes));
            }
            children = rows.ToImmutable();
        }
        if (direct is not null) changes.Add(direct);
        return new(before, after, beforePath, afterPath, beforeIndex, afterIndex, boundary, direct, children);
    }

    // Indices are semantic positions, not display row numbers.
    // Emit relative reorder after the child changes.
    private readonly record struct Match(InspectionNode? Before, InspectionNode? After,
        int? BeforeIndex = null, int? AfterIndex = null, Change.Reordered? Reorder = null);

    private static IEnumerable<Match> MatchChildren(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
        => before.Kind switch
        {
            GroupKind.Object => MatchObject(before, after),
            GroupKind.Sequence => MatchSequence(before, after),
            GroupKind.KeyedSequence or GroupKind.Map or GroupKind.Set => MatchKeyed(before, after, path),
            _ => throw new InvalidOperationException("Unknown group kind.")
        };

    private static IEnumerable<Match> MatchObject(InspectionNode.Group before, InspectionNode.Group after)
    {
        var b = before.Children.ToDictionary(x => ((PathSegment.Member)x.Segment).Id, StringComparer.Ordinal);
        var a = after.Children.ToDictionary(x => ((PathSegment.Member)x.Segment).Id, StringComparer.Ordinal);
        foreach (var id in b.Keys.Union(a.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            b.TryGetValue(id, out var old);
            a.TryGetValue(id, out var current);
            yield return new(old, current);
        }
    }

    private static IEnumerable<(int Before, int After)> MatchSelectedPositions(InspectionNode.Group before, InspectionNode.Group after)
    {
        int b = 0, a = 0;
        while (b < before.Children.Count || a < after.Children.Count)
        {
            if (a == after.Children.Count || b < before.Children.Count &&
                before.OriginalPosition(b) < after.OriginalPosition(a))
                yield return (b++, -1);
            else if (b == before.Children.Count || after.OriginalPosition(a) < before.OriginalPosition(b))
                yield return (-1, a++);
            else
                yield return (b++, a++);
        }
    }

    private static Match PositionMatch(InspectionNode.Group before, InspectionNode.Group after, int b, int a)
        => new(b < 0 ? null : before.Children[b], a < 0 ? null : after.Children[a],
            b < 0 ? null : before.OriginalPosition(b), a < 0 ? null : after.OriginalPosition(a));

    private static IEnumerable<Match> MatchSequence(InspectionNode.Group before, InspectionNode.Group after)
    {
        if (before.HasSelectedPositions || after.HasSelectedPositions)
        {
            foreach (var pair in MatchSelectedPositions(before, after))
                yield return PositionMatch(before, after, pair.Before, pair.After);
            yield break;
        }
        int common = Math.Min(before.Children.Length, after.Children.Length);
        for (int i = 0; i < common; i++)
            yield return new(before.Children[i], after.Children[i], i, i);
        for (int i = common; i < before.Children.Length; i++)
            yield return new(before.Children[i], null, i);
        for (int i = common; i < after.Children.Length; i++)
            yield return new(null, after.Children[i], null, i);
    }

    private static IEnumerable<Match> MatchKeyed(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
    {
        bool ordered = before.Kind == GroupKind.KeyedSequence;
        var comparer = EqualityComparer<PathSegment.Key>.Default;
        var b = KeyedIndex<PathSegment.Key, InspectionNode>.Create(before.Children, x => (PathSegment.Key)x.Segment, comparer);
        var a = KeyedIndex<PathSegment.Key, InspectionNode>.Create(after.Children, x => (PathSegment.Key)x.Segment, comparer);
        foreach (var match in b.MatchWith(a))
            yield return new(match.Before?.Value, match.After?.Value,
                ordered && match.Before is { } old ? before.OriginalPosition(old.Position) : null,
                ordered && match.After is { } current ? after.OriginalPosition(current.Position) : null);
        if (ordered && b.HasRelativeReorder(a))
            yield return new(null, null, Reorder: new Change.Reordered(path,
                b.SurvivingKeys(a).ToImmutableArray(), a.SurvivingKeys(b).ToImmutableArray()));
    }

    // Spike: comparison state is memoized per alignment node, not by
    // retaining a partially consumed IEnumerator. Reuse existing matching
    // and change semantics. Positional children are addressed individually.
    internal static DeferredComparisonProbe CompareDeferredForProbe(InspectionNode before, InspectionNode after)
    {
        ValidateRoots(before, after);
        return new(before, after);
    }

    internal sealed class DeferredComparisonProbe
    {
        private readonly DeferredAlignment root;
        private IEnumerable<Change>? completedChanges;
        internal DeferredComparisonProbe(InspectionNode before, InspectionNode after)
        {
            Before = before;
            After = after;
            root = new(before, after, InspectionPath.Root, InspectionPath.Root, null, null);
        }

        internal InspectionNode Before { get; }
        internal InspectionNode After { get; }
        internal IEnumerable<Change> Changes => Volatile.Read(ref completedChanges) ?? EnumerateAndCache();
        internal IProjectionAlignment ProjectionRoot => root;

        private IEnumerable<Change> EnumerateAndCache()
        {
            // A sequence captured before completion can also reuse the
            // published immutable result when enumerated later.
            if (Volatile.Read(ref completedChanges) is { } completed)
            {
                foreach (var change in completed) yield return change;
                yield break;
            }

            ImmutableArray<Change>.Builder? collected = null;
            foreach (var change in root.EnumerateChanges())
            {
                yield return change;
                // Any()/early disposal does not allocate a result buffer for
                // the first event or retain a suspended source enumerator.
                (collected ??= ImmutableArray.CreateBuilder<Change>()).Add(change);
            }
            Publish(collected is null ? ImmutableArray<Change>.Empty
                : collected.Count == collected.Capacity ? collected.MoveToImmutable() : collected.ToImmutable());
        }

        private void Publish(ImmutableArray<Change> changes)
            => Interlocked.CompareExchange(ref completedChanges, changes, null);

        // Bridge to existing projection for the experiment. This forces
        // complete alignment; pruned projection is a subsequent spike.
        internal Comparison Materialize()
        {
            var changes = ImmutableArray.CreateBuilder<Change>();
            var alignment = root.Materialize(changes);
            var result = changes.ToImmutable();
            Publish(result);
            return new(Before, After, alignment, result);
        }
    }

    private sealed class DeferredAlignment : IProjectionAlignment
    {
        private readonly InspectionNode? before, after;
        private readonly InspectionPath? beforePath, afterPath;
        private readonly int? beforeIndex, afterIndex;
        private Expansion? expansion;
        private System.Runtime.ExceptionServices.ExceptionDispatchInfo? expansionFailure;
        private IIntegratedRowComparison? rowComparison;
        private int rowIndex;

        private sealed record Expansion(bool Boundary, Change? Direct,
            IReadOnlyList<DeferredAlignment> Children, IIntegratedRowComparison? FastRows = null);

        internal DeferredAlignment(InspectionNode? before, InspectionNode? after,
            InspectionPath? beforePath, InspectionPath? afterPath,
            int? beforeIndex, int? afterIndex)
        {
            this.before = before;
            this.after = after;
            this.beforePath = beforePath;
            this.afterPath = afterPath;
            this.beforeIndex = beforeIndex;
            this.afterIndex = afterIndex;

        }

        public InspectionNode? Before=>before;
        public InspectionNode? After=>after;
        public InspectionPath? BeforePath=>beforePath;
        public InspectionPath? AfterPath=>afterPath;
        public int? BeforeIndex=>beforeIndex;
        public int? AfterIndex=>afterIndex;
        public bool IsBoundary=>GetExpansion().Boundary;
        public Change? DirectChange=>GetExpansion().Direct;
        private bool? hasChanges;

        public bool HasChanges
        {
            get
            {
                // Same semantic result for either access order; no repeated
                // getter evaluation. Use the existing node monitor.
                lock(this)
                {
                    return hasChanges ??= EnumerateChanges().Any();
                }
            }
        }

        public IEnumerable<IProjectionAlignment> EnumerateChildren(bool changesOnly)
        {
            var state=GetExpansion();
            bool filter=changesOnly && state.Direct is not Change.Reordered;
            for(int i=0;i<state.Children.Count;i++)
            {
                if (filter && state.FastRows is { } fast && fast.SupportsRow(i)
                    && !HasRowChanges(fast, i)) continue;
                var child=state.Children[i];
                if(!filter || child.HasChanges)yield return child;
            }
        }

        private static bool HasRowChanges(IIntegratedRowComparison rows, int index)
        {
            for (int member = 0; member < rows.MemberCount; member++)
                if (rows.GetChange(index, member) is not null) return true;
            return false;
        }

        private DeferredAlignment Child(Match match)
            => new(match.Before, match.After,
                match.Before is null ? null : beforePath!.Append(match.Before.Segment),
                match.After is null ? null : afterPath!.Append(match.After.Segment),
                match.BeforeIndex, match.AfterIndex);

        // Avoid a separate Lazy/delegate/monitor allocation per alignment.
        // This private node is never exposed to callers.
        private Expansion GetExpansion()
        {
            var state = Volatile.Read(ref expansion);
            if (state is not null) return state;
            Volatile.Read(ref expansionFailure)?.Throw();
            lock (this)
            {
                state = expansion;
                if (state is not null) return state;
                expansionFailure?.Throw();
                try
                {
                    state = Expand();
                    Volatile.Write(ref expansion,state);
                    return state;
                }
                catch (Exception ex)
                {
                    Volatile.Write(ref expansionFailure,
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex));
                    throw;
                }
            }
        }

        private Expansion Expand()
        {
            var path = afterPath ?? beforePath!;
            if (before is null)
                return new(false, new Change.Added(path, after!, afterIndex), []);
            if (after is null)
                return new(false, new Change.Removed(path, before, beforeIndex), []);
            if (!CompatibleGroups(before, after))
                return new(before is InspectionNode.Group || after is InspectionNode.Group,
                    CompareBoundary(before, after, path), []);

            var b = (InspectionNode.Group)before;
            var a = (InspectionNode.Group)after;
            if (rowComparison is { } row)
            {
                return new(false, null, new DeferredInspectionList<DeferredAlignment>(row.MemberCount, member =>
                {
                    int index = row.MemberIndex(member);
                    var child = Child(new(b.Children[index], a.Children[index]));
                    // The scalar decision/event is shared with direct enumeration,
                    // even when projection or materialization reaches it first.
                    child.expansion = new(false, row.GetChange(rowIndex, member), []);
                    return child;
                }));
            }

            if (b.Kind == GroupKind.Sequence)
            {
                if (b.HasSelectedPositions || a.HasSelectedPositions)
                {
                    var positions = MatchSelectedPositions(b, a).ToArray();
                    return new(false, null, new DeferredInspectionList<DeferredAlignment>(positions.Length, i =>
                        Child(PositionMatch(b, a, positions[i].Before, positions[i].After))));
                }
                int count = Math.Max(b.Children.Count, a.Children.Count);
                var oldRows = b.IntegratedRowsForProbe;
                var currentRows = a.IntegratedRowsForProbe;
                var fast = oldRows is not null && currentRows is not null
                    ? oldRows.BindComparison(currentRows, path, Math.Min(b.Children.Count, a.Children.Count))
                    : null;
                return new(false, null, new DeferredInspectionList<DeferredAlignment>(count, i =>
                {
                    bool hasBefore = i < b.Children.Count;
                    bool hasAfter = i < a.Children.Count;
                    var child = Child(new(hasBefore ? b.Children[i] : null,
                        hasAfter ? a.Children[i] : null,
                        hasBefore ? i : null, hasAfter ? i : null));
                    if (fast is not null && fast.SupportsRow(i))
                    {
                        child.rowComparison = fast;
                        child.rowIndex = i;
                    }
                    return child;
                }), fast);
            }

            if(b.Kind==GroupKind.Object)
            {
                var bi=Enumerable.Range(0,b.Children.Count).ToDictionary(i=>b.MemberIdentityForProbe(i).Id,
                    StringComparer.Ordinal);
                var ai=Enumerable.Range(0,a.Children.Count).ToDictionary(i=>a.MemberIdentityForProbe(i).Id,
                    StringComparer.Ordinal);
                var ids=bi.Keys.Union(ai.Keys,StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
                return new(false,null,new DeferredInspectionList<DeferredAlignment>(ids.Length,i=>
                    Child(new(bi.TryGetValue(ids[i],out int old)?b.Children[old]:null,
                        ai.TryGetValue(ids[i],out int current)?a.Children[current]:null))));
            }

            // Index identity without touching the corresponding child value.
            bool ordered=b.Kind==GroupKind.KeyedSequence;
            var bk=b.KeyIndexForProbe();
            var ak=a.KeyIndexForProbe();
            var pairs=bk.MatchWith(ak).ToArray();
            Change? reorder=ordered && bk.HasRelativeReorder(ak)
                ? new Change.Reordered(path,bk.SurvivingKeys(ak).ToImmutableArray(),
                    ak.SurvivingKeys(bk).ToImmutableArray()):null;
            var keyedFast = b.IntegratedRowsForProbe is { } oldKeyed && a.IntegratedRowsForProbe is { } currentKeyed
                ? oldKeyed.BindComparison(currentKeyed, path, pairs.Length,
                    i => (pairs[i].Before?.Value ?? -1, pairs[i].After?.Value ?? -1))
                : null;
            return new(false,reorder,new DeferredInspectionList<DeferredAlignment>(pairs.Length,i=>
            {
                var pair=pairs[i];
                var child = Child(new(pair.Before is {} old?b.Children[old.Value]:null,
                    pair.After is {} current?a.Children[current.Value]:null,
                    ordered && pair.Before is { } bp ? b.OriginalPosition(bp.Position) : null,
                    ordered && pair.After is { } ap ? a.OriginalPosition(ap.Position) : null));
                if (keyedFast is not null && keyedFast.SupportsRow(i))
                {
                    child.rowComparison = keyedFast;
                    child.rowIndex = i;
                }
                return child;
            }), keyedFast);
        }

        internal IEnumerable<Change> EnumerateChanges()
        {
            var state = GetExpansion();
            for(int i=0;i<state.Children.Count;i++)
            {
                // Flat scalar rows need neither their parent group nor their
                // alignment nodes to enumerate changes, including dense changes.
                if (state.FastRows is { } fast && fast.SupportsRow(i))
                {
                    for (int member = 0; member < fast.MemberCount; member++)
                        if (fast.GetChange(i, member) is { } direct) yield return direct;
                }
                else
                {
                    foreach (var change in state.Children[i].EnumerateChanges())
                        yield return change;
                }
            }
            if (state.Direct is not null) yield return state.Direct;
        }

        internal AlignmentNode Materialize(ImmutableArray<Change>.Builder changes)
        {
            var state = GetExpansion();
            var children = state.Children.Select(child=>child.Materialize(changes)).ToImmutableArray();
            if (state.Direct is not null) changes.Add(state.Direct);
            return new(before, after, beforePath, afterPath, beforeIndex, afterIndex,
                state.Boundary, state.Direct, children);
        }
    }
}
