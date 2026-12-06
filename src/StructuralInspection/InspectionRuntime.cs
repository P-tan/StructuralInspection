using ValueCollections;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class InspectionRuntime
{
    public static IEnumerable<Change> DiffScalar<T>(T a, T b, ValueStack<PathSegment> path)
    {
        if (!EqualityComparer<T>.Default.Equals(a, b))
            yield return new(ChangeKind.Modified, path, new Scalar(a), new Scalar(b));
    }

    public static string? FormatValue<TFormatter, T>(object? value, CultureInfo culture)
        where TFormatter : IInspectionFormatter<T>
        => value is null ? default(T) is null ? TFormatter.Format(default!, culture) : null
                         : TFormatter.Format((T)value, culture);

    // Enumerate set bits in ascending bit order, including unnamed bits.
    // The generator supplies width-normalized bits and a typed conversion.
    private static ulong TakeLowestBit(ref ulong bits)
    {
        var bit = bits & unchecked(0UL - bits);
        bits &= bits - 1;
        return bit;
    }

    public static Group InspectFlags<T>(ulong bits, Func<ulong, T> fromBits,
        Func<object?, CultureInfo, string?>? formatter) where T : struct, Enum
    {
        var items = ImmutableArray.CreateBuilder<NamedValue>();
        while (bits != 0)
        {
            var flag = fromBits(TakeLowestBit(ref bits));
            items.Add(new(MakeElement(flag, formatter), MakeScalar(flag, formatter)));
        }
        return new(GroupKind.Set, items.ToImmutable().ToValueArray());
    }

    public static IEnumerable<Change> DiffFlags<T>(ulong before, ulong after, ValueStack<PathSegment> path,
        Func<ulong, T> fromBits,
        Func<object?, CultureInfo, string?>? formatter) where T : struct, Enum
    {
        var removed = before & ~after;
        var added = after & ~before;
        while (removed != 0)
        {
            var flag = fromBits(TakeLowestBit(ref removed));
            yield return new(ChangeKind.Removed, path.Push(MakeElement(flag, formatter)),
                MakeScalar(flag, formatter), null);
        }
        while (added != 0)
        {
            var flag = fromBits(TakeLowestBit(ref added));
            yield return new(ChangeKind.Added, path.Push(MakeElement(flag, formatter)),
                null, MakeScalar(flag, formatter));
        }
    }

    // Scalar and key rendering uses the same per-bit labels as the set tree.
    // Zero is the only non-bit value for which an exact label is used.
    public static string FormatFlags<T>(T value, ulong bits, Func<ulong, T> fromBits,
        Func<object?, CultureInfo, string?>? exact, CultureInfo culture) where T : struct, Enum
    {
        if (bits == 0 || (bits & (bits - 1)) == 0)
            return exact?.Invoke(value, culture) ?? value.ToString();

        var labels = new List<string>();
        while (bits != 0)
        {
            var flag = fromBits(TakeLowestBit(ref bits));
            labels.Add(exact?.Invoke(flag, culture) ?? flag.ToString());
        }
        return string.Join(culture.TextInfo.ListSeparator + " ", labels);
    }

    private static Scalar MakeScalar(object value, Func<object?, CultureInfo, string?>? formatter)
        => formatter is null ? new Scalar(value) : new Scalar(value, null, formatter);

    public static Group InspectSequence<T>(IEnumerable<T> values, Func<T, ValueTree> inspect)
    {
        var items = ImmutableArray.CreateBuilder<NamedValue>();
        var i = 0;
        foreach (var value in values)
            items.Add(new(new Index(i++), inspect(value)));
        return new(GroupKind.Sequence, items.ToImmutable().ToValueArray());
    }

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind) where TKey : notnull
        => InspectKeyed(values, key, inspect, kind, null);

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind, Func<object?, CultureInfo, string?>? keyFormatter, Func<object?, CultureInfo, string?>? customKeyFormatter = null) where TKey : notnull
    {
        var items = ImmutableArray.CreateBuilder<NamedValue>();
        var keys = new HashSet<TKey>();
        foreach (var value in values)
        {
            var k = key(value);
            if (k is null || !keys.Add(k))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            items.Add(new(MakeElement(k, keyFormatter, customKeyFormatter), inspect(value)));
        }
        return new(kind, items.ToImmutable().ToValueArray());
    }

    public static IEnumerable<Change> DiffScalarSequence<T>(IEnumerable<T> before, IEnumerable<T> after,
        ValueStack<PathSegment> path, Func<T, ValueTree> inspect)
    {
        if (ReferenceEquals(before, after)) yield break;
        var comparer = EqualityComparer<T>.Default;
        // Arrays have guaranteed O(1) indexing; do not assume that for IReadOnlyList.
        if (before is T[] ba && after is T[] aa)
        {
            int common = Math.Min(ba.Length, aa.Length);
            for (int j = 0; j < common; j++)
                if (!comparer.Equals(ba[j], aa[j]))
                    yield return new(ChangeKind.Modified, path.Push(new Index(j)), inspect(ba[j]), inspect(aa[j]));
            for (int j = common; j < ba.Length; j++)
                yield return new(ChangeKind.Removed, path.Push(new Index(j)), inspect(ba[j]), null, j);
            for (int j = common; j < aa.Length; j++)
                yield return new(ChangeKind.Added, path.Push(new Index(j)), null, inspect(aa[j]), AfterIndex: j);
            yield break;
        }
        using var b = before.GetEnumerator();
        using var a = after.GetEnumerator();
        int i = 0;
        while (true)
        {
            var hasB = b.MoveNext();
            var hasA = a.MoveNext();
            if (!hasB && !hasA) yield break;
            if (hasB && hasA)
            {
                var x = b.Current;
                var y = a.Current;
                if (!comparer.Equals(x, y))
                    yield return new(ChangeKind.Modified, path.Push(new Index(i)), inspect(x), inspect(y));
            }
            else if (hasB)
                yield return new(ChangeKind.Removed, path.Push(new Index(i)), inspect(b.Current), null, i);
            else
                yield return new(ChangeKind.Added, path.Push(new Index(i)), null, inspect(a.Current), AfterIndex: i);
            i++;
        }
    }

    public static IEnumerable<Change> DiffSequence<T>(IEnumerable<T> before, IEnumerable<T> after,
        ValueStack<PathSegment> path,
        Func<T, ValueTree> inspect,
        Func<T, T, ValueStack<PathSegment>, IEnumerable<Change>> diff)
    {
        if (ReferenceEquals(before, after)) yield break;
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
            if (hasB && hasA) { foreach (var change in diff(b.Current, a.Current, p)) yield return change; }
            else if (hasB) yield return new(ChangeKind.Removed, p, inspect(b.Current), null, i);
            else yield return new(ChangeKind.Added, p, null, inspect(a.Current), AfterIndex: i);
            i++;
        }
    }

    public static IEnumerable<Change> DiffKeyed<T, TKey>(IEnumerable<T> before, IEnumerable<T> after,
        Func<T, TKey> key, ValueStack<PathSegment> path,
        Func<T, ValueTree> inspect,
        Func<T, T, ValueStack<PathSegment>, IEnumerable<Change>> diff,
        bool ordered, Func<object?, CultureInfo, string?>? keyFormatter, Func<object?, CultureInfo, string?>? customKeyFormatter = null) where TKey : notnull
    {
        if (ReferenceEquals(before, after)) yield break;
        var b = IndexByKey(before, key);
        var a = IndexByKey(after, key);
        foreach (var k in b.Order)
            if (!a.Items.ContainsKey(k))
            {
                var entry = b.Items[k];
                yield return new(ChangeKind.Removed, path.Push(MakeElement(k, keyFormatter, customKeyFormatter)), inspect(entry.Value), null,
                    ordered ? entry.Index : null);
            }
        foreach (var k in a.Order)
        {
            var entry = a.Items[k];
            if (b.Items.TryGetValue(k, out var old))
                { foreach (var change in diff(old.Value, entry.Value, path.Push(MakeElement(k, keyFormatter, customKeyFormatter)))) yield return change; }
            else
                yield return new(ChangeKind.Added, path.Push(MakeElement(k, keyFormatter, customKeyFormatter)), null, inspect(entry.Value),
                    AfterIndex: ordered ? entry.Index : null);
        }
        if (ordered)
        {
            // Relative order is unchanged iff the surviving old indices are increasing.
            int previous = -1;
            bool reordered = false;
            foreach (var keyValue in a.Order)
                if (b.Items.TryGetValue(keyValue, out var entry))
                {
                    if (entry.Index < previous) { reordered = true; break; }
                    previous = entry.Index;
                }
            if (reordered)
                yield return new(ChangeKind.Reordered, path,
                    InspectSequence(b.Order.Where(a.Items.ContainsKey), x => new Scalar(x, customKeyFormatter, keyFormatter)),
                    InspectSequence(a.Order.Where(b.Items.ContainsKey), x => new Scalar(x, customKeyFormatter, keyFormatter)));
        }
    }

    private static Element MakeElement(object key, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? customFormatter = null)
        => new Element(key, customFormatter, formatter);

    private static (Dictionary<TKey, (T Value, int Index)> Items, List<TKey> Order) IndexByKey<T, TKey>(
        IEnumerable<T> source, Func<T, TKey> key) where TKey : notnull
    {
        var capacity = source.TryGetNonEnumeratedCount(out var count) ? count : 0;
        var items = new Dictionary<TKey, (T, int)>(capacity);
        var order = new List<TKey>(capacity);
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
