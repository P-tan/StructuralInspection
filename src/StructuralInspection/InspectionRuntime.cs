using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class InspectionRuntime
{
    public static void DiffScalar<T>(T a, T b, ImmutableStack<PathSegment> path, List<Change> changes)
    {
        if (!EqualityComparer<T>.Default.Equals(a, b))
            changes.Add(new(ChangeKind.Modified, path, new Scalar(a), new Scalar(b)));
    }

    public static Group InspectSequence<T>(IEnumerable<T> values, Func<T, ValueTree> inspect)
    {
        var items = ImmutableArray.CreateBuilder<NamedValue>();
        var i = 0;
        foreach (var value in values)
            items.Add(new(new Index(i++), inspect(value)));
        return new(GroupKind.Sequence, items.ToImmutable());
    }

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind) where TKey : notnull
        => InspectKeyed(values, key, inspect, kind, null);

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind, Func<object?, CultureInfo, string?>? keyFormatter) where TKey : notnull
    {
        var items = ImmutableArray.CreateBuilder<NamedValue>();
        var keys = new HashSet<TKey>();
        foreach (var value in values)
        {
            var k = key(value);
            if (k is null || !keys.Add(k))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            items.Add(new(MakeElement(k, keyFormatter), inspect(value)));
        }
        return new(kind, items.ToImmutable());
    }

    public static void DiffSequence<T>(IEnumerable<T> before, IEnumerable<T> after,
        ImmutableStack<PathSegment> path, List<Change> changes,
        Func<T, ValueTree> inspect,
        Action<T, T, ImmutableStack<PathSegment>, List<Change>> diff)
    {
        if (ReferenceEquals(before, after)) return;
        // Enumerate rather than index: persistent lists may have nonconstant index access.
        using var b = before.GetEnumerator();
        using var a = after.GetEnumerator();
        var i = 0;
        while (true)
        {
            var hasB = b.MoveNext();
            var hasA = a.MoveNext();
            if (!hasB && !hasA) break;
            var p = path.Push(new Index(i));
            if (hasB && hasA) diff(b.Current, a.Current, p, changes);
            else if (hasB) changes.Add(new(ChangeKind.Removed, p, inspect(b.Current), null, i));
            else changes.Add(new(ChangeKind.Added, p, null, inspect(a.Current), AfterIndex: i));
            i++;
        }
    }

    public static void DiffKeyed<T, TKey>(IEnumerable<T> before, IEnumerable<T> after,
        Func<T, TKey> key, ImmutableStack<PathSegment> path, List<Change> changes,
        Func<T, ValueTree> inspect,
        Action<T, T, ImmutableStack<PathSegment>, List<Change>> diff,
        bool ordered) where TKey : notnull
        => DiffKeyed(before, after, key, path, changes, inspect, diff, ordered, null);

    public static void DiffKeyed<T, TKey>(IEnumerable<T> before, IEnumerable<T> after,
        Func<T, TKey> key, ImmutableStack<PathSegment> path, List<Change> changes,
        Func<T, ValueTree> inspect,
        Action<T, T, ImmutableStack<PathSegment>, List<Change>> diff,
        bool ordered, Func<object?, CultureInfo, string?>? keyFormatter) where TKey : notnull
    {
        if (ReferenceEquals(before, after)) return;
        var b = IndexByKey(before, key);
        var a = IndexByKey(after, key);
        foreach (var k in b.Order)
            if (!a.Items.ContainsKey(k))
            {
                var entry = b.Items[k];
                changes.Add(new(ChangeKind.Removed, path.Push(MakeElement(k, keyFormatter)), inspect(entry.Value), null,
                    ordered ? entry.Index : null));
            }
        foreach (var k in a.Order)
        {
            var entry = a.Items[k];
            if (b.Items.TryGetValue(k, out var old))
                diff(old.Value, entry.Value, path.Push(MakeElement(k, keyFormatter)), changes);
            else
                changes.Add(new(ChangeKind.Added, path.Push(MakeElement(k, keyFormatter)), null, inspect(entry.Value),
                    AfterIndex: ordered ? entry.Index : null));
        }
        if (ordered)
        {
            var oldCommon = b.Order.Where(a.Items.ContainsKey).ToArray();
            var newCommon = a.Order.Where(b.Items.ContainsKey).ToArray();
            if (!oldCommon.SequenceEqual(newCommon))
                changes.Add(new(ChangeKind.Reordered, path,
                    InspectSequence(oldCommon, x => keyFormatter is null ? new Scalar(x) : new Scalar(x, keyFormatter)),
                    InspectSequence(newCommon, x => keyFormatter is null ? new Scalar(x) : new Scalar(x, keyFormatter))));
        }
    }

    private static Element MakeElement(object key, Func<object?, CultureInfo, string?>? formatter)
        => formatter is null ? new Element(key) : new Element(key, formatter);

    private static (Dictionary<TKey, (T Value, int Index)> Items, List<TKey> Order) IndexByKey<T, TKey>(
        IEnumerable<T> source, Func<T, TKey> key) where TKey : notnull
    {
        var items = new Dictionary<TKey, (T, int)>();
        var order = new List<TKey>();
        foreach (var item in source)
        {
            var k = key(item);
            if (k is null || !items.TryAdd(k, (item, order.Count)))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            order.Add(k);
        }
        return (items, order);
    }
}
