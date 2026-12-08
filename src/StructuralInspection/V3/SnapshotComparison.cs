using System.Collections.Immutable;

namespace StructuralInspection.V3;

internal static class SnapshotComparison
{
    public static IEnumerable<Change> Diff(this InspectionNode before, InspectionNode after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (!before.Segment.IsRoot || !after.Segment.IsRoot)
            throw new ArgumentException("Snapshot comparison requires root nodes.");
        return Compare(before, after, InspectionPath.Root);
    }

    private static IEnumerable<Change> Compare(InspectionNode before, InspectionNode after, InspectionPath path)
    {
        if (ReferenceEquals(before, after)) yield break;
        if (before is not InspectionNode.Group b || after is not InspectionNode.Group a)
        {
            if (!before.ContentEquals(after)) yield return new Change.Modified(path, before, after);
            yield break;
        }
        if (b.GetPolicyChanges(a) != CollectionPolicyChange.None)
        {
            yield return new Change.Modified(path, before, after);
            yield break;
        }
        var changes = b.Kind switch
        {
            GroupKind.Object => CompareObject(b, a, path),
            GroupKind.Sequence => CompareSequence(b, a, path),
            GroupKind.KeyedSequence or GroupKind.Map or GroupKind.Set => CompareKeyed(b, a, path),
            _ => throw new InvalidOperationException("Unknown group kind.")
        };
        foreach (var change in changes) yield return change;
    }

    private static IEnumerable<Change> CompareObject(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
    {
        var b = before.Children.ToDictionary(x => ((PathSegment.Member)x.Segment).Id, StringComparer.Ordinal);
        var a = after.Children.ToDictionary(x => ((PathSegment.Member)x.Segment).Id, StringComparer.Ordinal);
        foreach (var id in b.Keys.Union(a.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (!b.TryGetValue(id, out var old))
            {
                var current = a[id];
                yield return new Change.Added(path.Append(current.Segment), current);
            }
            else if (!a.TryGetValue(id, out var current))
                yield return new Change.Removed(path.Append(old.Segment), old);
            else
                foreach (var change in Compare(old, current, path.Append(current.Segment)))
                    yield return change;
        }
    }

    private static IEnumerable<Change> CompareSequence(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
    {
        int common = Math.Min(before.Children.Length, after.Children.Length);
        for (int i = 0; i < common; i++)
        {
            var b = before.Children[i];
            var a = after.Children[i];
            if (ReferenceEquals(b, a)) continue;
            foreach (var change in Compare(b, a, path.Append(a.Segment))) yield return change;
        }
        for (int i = common; i < before.Children.Length; i++)
        {
            var child = before.Children[i];
            yield return new Change.Removed(path.Append(child.Segment), child);
        }
        for (int i = common; i < after.Children.Length; i++)
        {
            var child = after.Children[i];
            yield return new Change.Added(path.Append(child.Segment), child);
        }
    }

    private static Dictionary<PathSegment.Key, (InspectionNode Child, int Position)> Index(InspectionNode.Group group)
    {
        var index = new Dictionary<PathSegment.Key, (InspectionNode, int)>(group.Children.Length);
        int position = 0;
        foreach (var child in group.Children)
            index.Add((PathSegment.Key)child.Segment, (child, position++));
        return index;
    }

    private static IEnumerable<Change> CompareKeyed(InspectionNode.Group before, InspectionNode.Group after, InspectionPath path)
    {
        bool ordered = before.Kind == GroupKind.KeyedSequence;
        var b = Index(before);
        var a = Index(after);
        foreach (var child in before.Children)
        {
            var key = (PathSegment.Key)child.Segment;
            if (!a.ContainsKey(key))
                yield return new Change.Removed(path.Append(key), child, ordered ? b[key].Position : null);
        }
        int previous = -1;
        bool reordered = false;
        foreach (var child in after.Children)
        {
            var key = (PathSegment.Key)child.Segment;
            if (!b.TryGetValue(key, out var old))
                yield return new Change.Added(path.Append(key), child, ordered ? a[key].Position : null);
            else
            {
                if (ordered)
                {
                    reordered |= old.Position < previous;
                    previous = old.Position;
                }
                foreach (var change in Compare(old.Child, child, path.Append(key))) yield return change;
            }
        }
        if (reordered)
        {
            var beforeOrder = before.Children.Select(x => (PathSegment.Key)x.Segment).Where(a.ContainsKey).ToImmutableArray();
            var afterOrder = after.Children.Select(x => (PathSegment.Key)x.Segment).Where(b.ContainsKey).ToImmutableArray();
            yield return new Change.Reordered(path, beforeOrder, afterOrder);
        }
    }
}
