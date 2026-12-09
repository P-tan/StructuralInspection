using System.Collections.Immutable;

namespace StructuralInspection.V3;

// Snapshot Diff and full comparison share identity matching, policy boundaries
// and change creation. Diff does not build an alignment tree.
internal static class SnapshotComparison
{
    public static IEnumerable<Change> Diff(this InspectionNode before, InspectionNode after)
    {
        ValidateRoots(before, after);
        return DiffCore(before, after, InspectionPath.Root);
    }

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
    // A reorder is emitted after child changes, as in the v2 comparison.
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

    private static IEnumerable<Match> MatchSequence(InspectionNode.Group before, InspectionNode.Group after)
    {
        int common = Math.Min(before.Children.Length, after.Children.Length);
        for (int i = 0; i < common; i++)
            yield return new(before.Children[i], after.Children[i], i, i);
        for (int i = common; i < before.Children.Length; i++)
            yield return new(before.Children[i], null, i);
        for (int i = common; i < after.Children.Length; i++)
            yield return new(null, after.Children[i], null, i);
    }

    private static Dictionary<PathSegment.Key, (InspectionNode Child, int Position)> Index(InspectionNode.Group group)
    {
        var index = new Dictionary<PathSegment.Key, (InspectionNode, int)>(group.Children.Length);
        int position = 0;
        foreach (var child in group.Children)
            index.Add((PathSegment.Key)child.Segment, (child, position++));
        return index;
    }

    private static IEnumerable<Match> MatchKeyed(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
    {
        bool ordered = before.Kind == GroupKind.KeyedSequence;
        var b = Index(before);
        var a = Index(after);
        foreach (var child in before.Children)
        {
            var key = (PathSegment.Key)child.Segment;
            if (!a.ContainsKey(key))
                yield return new(child, null, ordered ? b[key].Position : null);
        }
        int previous = -1;
        bool reordered = false;
        foreach (var child in after.Children)
        {
            var key = (PathSegment.Key)child.Segment;
            if (!b.TryGetValue(key, out var old))
                yield return new(null, child, null, ordered ? a[key].Position : null);
            else
            {
                if (ordered)
                {
                    reordered |= old.Position < previous;
                    previous = old.Position;
                }
                yield return new(old.Child, child, ordered ? old.Position : null, ordered ? a[key].Position : null);
            }
        }
        if (reordered)
        {
            var beforeOrder = before.Children.Select(x => (PathSegment.Key)x.Segment).Where(a.ContainsKey).ToImmutableArray();
            var afterOrder = after.Children.Select(x => (PathSegment.Key)x.Segment).Where(b.ContainsKey).ToImmutableArray();
            yield return new(null, null, Reorder: new Change.Reordered(path, beforeOrder, afterOrder));
        }
    }
}
