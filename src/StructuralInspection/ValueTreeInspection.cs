using ValueCollections;

namespace StructuralInspection;

/// <summary>Compares already projected immutable value trees without inspecting domain objects.</summary>
public static class ValueTreeInspection
{
    /// <summary>Returns a deferred sequence of semantic changes. Inputs must remain stable.</summary>
    public static IEnumerable<Change> Diff(this ValueTree before, ValueTree after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return Compare(before, after, ValueStack<PathSegment>.Empty);
    }

    private static IEnumerable<Change> Compare(ValueTree before, ValueTree after,
        ValueStack<PathSegment> path)
    {
        if (ReferenceEquals(before, after)) yield break;
        if (before is not Group b || after is not Group a)
        {
            if (!before.Equals(after)) yield return new Modified(path, before, after);
            yield break;
        }

        if (!b.SamePolicy(a))
        {
            yield return new Modified(path, b, a);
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

    private static IEnumerable<Change> CompareObject(Group before, Group after,
        ValueStack<PathSegment> path)
    {
        var b = before.Children.ToDictionary(x => ((Member)x.Name).Id, StringComparer.Ordinal);
        var a = after.Children.ToDictionary(x => ((Member)x.Name).Id, StringComparer.Ordinal);
        foreach (var id in b.Keys.Union(a.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (!b.TryGetValue(id, out var old))
            {
                var current = a[id];
                yield return new Added(path.Push(current.Name), current.Value);
            }
            else if (!a.TryGetValue(id, out var current))
                yield return new Removed(path.Push(old.Name), old.Value);
            else
                foreach (var change in Compare(old.Value, current.Value, path.Push(current.Name)))
                    yield return change;
        }
    }

    private static IEnumerable<Change> CompareSequence(Group before, Group after,
        ValueStack<PathSegment> path)
    {
        // Children are ValueArray, whose ImmutableArray enumerator owns no disposable resources.
        var b = before.Children.GetEnumerator();
        var a = after.Children.GetEnumerator();
        int i = 0;
        while (true)
        {
            bool hasBefore = b.MoveNext();
            bool hasAfter = a.MoveNext();
            if (!hasBefore && !hasAfter) yield break;
            if (hasBefore && hasAfter)
            {
                foreach (var change in Compare(b.Current.Value, a.Current.Value, path.Push(a.Current.Name)))
                    yield return change;
            }
            else if (hasBefore)
                yield return new Removed(path.Push(b.Current.Name), b.Current.Value, i);
            else
                yield return new Added(path.Push(a.Current.Name), a.Current.Value, i);
            i++;
        }
    }

    private static Dictionary<Element, (NamedValue Child, int Position)> Index(Group group)
    {
        var index = new Dictionary<Element, (NamedValue, int)>(group.Children.Count);
        int position = 0;
        foreach (var child in group.Children)
            index.Add((Element)child.Name, (child, position++));
        return index;
    }

    private static IEnumerable<Change> CompareKeyed(Group before, Group after,
        ValueStack<PathSegment> path)
    {
        bool ordered = before.Kind == GroupKind.KeyedSequence;
        var b = Index(before);
        var a = Index(after);

        foreach (var child in before.Children)
        {
            var key = (Element)child.Name;
            if (!a.ContainsKey(key))
                yield return new Removed(path.Push(key), child.Value, ordered ? b[key].Position : null);
        }

        int previous = -1;
        bool reordered = false;
        foreach (var child in after.Children)
        {
            var key = (Element)child.Name;
            if (!b.TryGetValue(key, out var old))
                yield return new Added(path.Push(key), child.Value, ordered ? a[key].Position : null);
            else
            {
                if (ordered)
                {
                    reordered |= old.Position < previous;
                    previous = old.Position;
                }
                foreach (var change in Compare(old.Child.Value, child.Value, path.Push(key)))
                    yield return change;
            }
        }

        if (reordered)
        {
            var beforeOrder = before.Children.Select(x => (Element)x.Name).Where(a.ContainsKey).ToValueArray();
            var afterOrder = after.Children.Select(x => (Element)x.Name).Where(b.ContainsKey).ToValueArray();
            yield return new Reordered(path, beforeOrder, afterOrder);
        }
    }
}
