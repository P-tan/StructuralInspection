using ValueCollections;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection;

[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class InspectionRuntime
{
    public static IEnumerable<Change> DiffScalar<T>(T a, T b, ValueStack<PathSegment> path)
    {
        if (!EqualityComparer<T>.Default.Equals(a, b))
            yield return new Modified(path, Scalar.Create(a), Scalar.Create(b));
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
        return new(GroupKind.Set, items.ToImmutable().ToValueArray(), InspectionEquality<T>.Default, null);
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
            yield return new Removed(path.Push(MakeElement(flag, formatter)), MakeScalar(flag, formatter));
        }
        while (added != 0)
        {
            var flag = fromBits(TakeLowestBit(ref added));
            yield return new Added(path.Push(MakeElement(flag, formatter)), MakeScalar(flag, formatter));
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

    public static Scalar InspectScalar<T>(T value, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter)
        => Scalar.CreateFormatted(value, formatter, standardFormatter);

    private static Scalar MakeScalar<T>(T value, Func<object?, CultureInfo, string?>? formatter)
        => Scalar.CreateFormatted(value, null, formatter);

    public static Group InspectSequence<T>(IEnumerable<T> values, Func<T, ValueTree> inspect)
        => InspectSequenceCore(values,inspect,null);
    private static Group InspectSequenceCore<T>(IEnumerable<T> values,Func<T,ValueTree> inspect,IInspectionEquality? valuePolicy,GroupKind kind=GroupKind.Sequence)
    {
        var capacity=values is IReadOnlyCollection<T> c ? c.Count : 0;
        var items = ImmutableArray.CreateBuilder<NamedValue>(capacity);
        var i = 0;
        foreach (var value in values)
            items.Add(new(new Index(i++), inspect(value)));
        return new(kind, (items.Count==items.Capacity?items.MoveToImmutable():items.ToImmutable()).ToValueArray(),null,valuePolicy);
    }

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind) where TKey : notnull
        => InspectKeyed(values, key, inspect, kind, null);

    public static Group InspectKeyed<T, TKey>(IEnumerable<T> values, Func<T, TKey> key,
        Func<T, ValueTree> inspect, GroupKind kind, Func<object?, CultureInfo, string?>? keyFormatter, Func<object?, CultureInfo, string?>? customKeyFormatter = null) where TKey : notnull
        => InspectKeyedCore(values,key,inspect,kind,keyFormatter,customKeyFormatter,EqualityComparer<TKey>.Default,null,null);
    private static Group InspectKeyedCore<T,TKey>(IEnumerable<T> values,Func<T,TKey> key,
        Func<T,ValueTree> inspect,GroupKind kind,Func<object?,CultureInfo,string?>? keyFormatter,
        Func<object?,CultureInfo,string?>? customKeyFormatter,IEqualityComparer<TKey> comparer,
        IInspectionEquality? keyPolicy,IInspectionEquality? valuePolicy, Func<TKey,Element>? identity = null) where TKey:notnull
    {
        if(kind is not (GroupKind.KeyedSequence or GroupKind.Map or GroupKind.Set))
            throw new ArgumentException("A keyed group kind is required.",nameof(kind));
        var capacity=values is IReadOnlyCollection<T> c ? c.Count : 0;
        var items = ImmutableArray.CreateBuilder<NamedValue>(capacity);
        var keys = new HashSet<TKey>(capacity,comparer);
        foreach (var value in values)
        {
            var k = key(value);
            if (k is null || !keys.Add(k))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            items.Add(new(identity is null ? MakeElement(k, keyFormatter, customKeyFormatter,keyPolicy) : identity(k), inspect(value)));
        }
        return new(kind,(items.Count==items.Capacity?items.MoveToImmutable():items.ToImmutable()).ToValueArray(),keyPolicy ?? InspectionEquality<TKey>.Default,valuePolicy);
    }

    // Called by generated non-iterator dispatch methods for nullable collection
    // references. Snapshot construction remains deferred until enumeration.
    public static IEnumerable<Change> DiffNullable<T>(T before,T after,ValueStack<PathSegment> path,Func<T,ValueTree> inspect)
    {
        yield return new Modified(path,inspect(before),inspect(after));
    }

    public static IEnumerable<Change> DiffScalarSequence<T>(IEnumerable<T> before, IEnumerable<T> after,
        ValueStack<PathSegment> path, Func<T, ValueTree> inspect, Func<T,ValueTree>? inspectAfter=null)
    {
        if(ReferenceEquals(before,after))return Array.Empty<Change>();
        // Keep the default comparer in a separate array-specialized iterator
        // to permit JIT devirtualization for primitive value types.
        if(before is T[] b && after is T[] a)return DiffDefaultArray(b,a,path,inspect,inspectAfter??inspect);
        return DiffScalarSequenceCore(before,after,path,inspect,EqualityComparer<T>.Default,inspectAfter);
    }
    private static IEnumerable<Change> DiffDefaultArray<T>(T[] before,T[] after,ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,ValueTree> inspectAfter)
    {
        int common=Math.Min(before.Length,after.Length);
        for(int i=0;i<common;i++)
            if(!EqualityComparer<T>.Default.Equals(before[i],after[i]))
                yield return new Modified(path.Push(new Index(i)),inspect(before[i]),inspectAfter(after[i]));
        for(int i=common;i<before.Length;i++)
            yield return new Removed(path.Push(new Index(i)), inspect(before[i]), i);
        for(int i=common;i<after.Length;i++)
            yield return new Added(path.Push(new Index(i)), inspectAfter(after[i]), i);
    }
    private static IEnumerable<Change> DiffScalarSequenceCore<T>(IEnumerable<T> before,IEnumerable<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,IEqualityComparer<T> comparer,Func<T,ValueTree>? inspectAfter=null)
    {
        inspectAfter??=inspect;
        if (ReferenceEquals(before, after)) yield break;
        // Arrays have guaranteed O(1) indexing; do not assume that for IReadOnlyList.
        if (before is T[] ba && after is T[] aa)
        {
            int common = Math.Min(ba.Length, aa.Length);
            for (int j = 0; j < common; j++)
                if (!PolicyEquals(ba[j], aa[j], comparer))
                    yield return new Modified(path.Push(new Index(j)), inspect(ba[j]), inspectAfter(aa[j]));
            for (int j = common; j < ba.Length; j++)
                yield return new Removed(path.Push(new Index(j)), inspect(ba[j]), j);
            for (int j = common; j < aa.Length; j++)
                yield return new Added(path.Push(new Index(j)), inspectAfter(aa[j]), j);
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
                if (!PolicyEquals(x, y, comparer))
                    yield return new Modified(path.Push(new Index(i)), inspect(x), inspectAfter(y));
            }
            else if (hasB)
                yield return new Removed(path.Push(new Index(i)), inspect(b.Current), i);
            else
                yield return new Added(path.Push(new Index(i)), inspectAfter(a.Current), i);
            i++;
        }
    }

    public static IEnumerable<Change> DiffSequence<T>(IEnumerable<T> before, IEnumerable<T> after,
        ValueStack<PathSegment> path,
        Func<T, ValueTree> inspect,
        Func<T, T, ValueStack<PathSegment>, IEnumerable<Change>> diff, Func<T,ValueTree>? inspectAfter=null)
    {
        inspectAfter??=inspect;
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
            if (hasB && hasA)
            {
                var x=b.Current;var y=a.Current;
                // Only reference identity can bypass structural comparison: never
                // use whole-value Equals, which may hide ignored/expanded members.
                if (typeof(T).IsValueType || !ReferenceEquals(x,y))
                    foreach (var change in diff(x,y,path.Push(new Index(i)))) yield return change;
            }
            else if (hasB) yield return new Removed(path.Push(new Index(i)), inspect(b.Current), i);
            else yield return new Added(path.Push(new Index(i)), inspectAfter(a.Current), i);
            i++;
        }
    }

    public static IEnumerable<Change> DiffKeyed<T, TKey>(IEnumerable<T> before, IEnumerable<T> after,
        Func<T, TKey> key, ValueStack<PathSegment> path,
        Func<T, ValueTree> inspect,
        Func<T, T, ValueStack<PathSegment>, IEnumerable<Change>> diff,
        bool ordered, Func<object?, CultureInfo, string?>? keyFormatter, Func<object?, CultureInfo, string?>? customKeyFormatter = null) where TKey : notnull
        => DiffKeyedCore(before,after,key,path,inspect,diff,ordered,keyFormatter,customKeyFormatter,EqualityComparer<TKey>.Default,null);
    private static IEnumerable<Change> DiffKeyedCore<T,TKey>(IEnumerable<T> before,IEnumerable<T> after,
        Func<T,TKey> key,ValueStack<PathSegment> path,Func<T,ValueTree> inspect,
        Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool ordered,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,
        IEqualityComparer<TKey> comparer,IInspectionEquality? keyPolicy, Func<TKey,Element>? identity = null, Func<T,ValueTree>? inspectAfter=null) where TKey:notnull
    {
        inspectAfter??=inspect;
        if (ReferenceEquals(before, after)) yield break;
        Element MakeIdentity(TKey k) => identity is null ? MakeElement(k,keyFormatter,customKeyFormatter,keyPolicy) : identity(k);
        var b = IndexByKey(before, key,comparer);
        var a = IndexByKey(after, key,comparer);
        foreach (var k in b.Order)
            if (!a.Items.ContainsKey(k))
            {
                var entry = b.Items[k];
                yield return new Removed(path.Push(MakeIdentity(k)), inspect(entry.Value), ordered ? entry.Index : null);
            }
        foreach (var k in a.Order)
        {
            var entry = a.Items[k];
            if (b.Items.TryGetValue(k, out var old))
            {
                if (typeof(T).IsValueType || !ReferenceEquals(old.Value,entry.Value))
                    foreach (var change in diff(old.Value,entry.Value,path.Push(MakeIdentity(k)))) yield return change;
            }
            else
                yield return new Added(path.Push(MakeIdentity(k)), inspectAfter(entry.Value), ordered ? entry.Index : null);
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
                yield return new Reordered(path,
                    b.Order.Where(a.Items.ContainsKey).Select(x => MakeIdentity(x)).ToValueArray(),
                    a.Order.Where(b.Items.ContainsKey).Select(x => MakeIdentity(x)).ToValueArray());
        }
    }

    private static Element MakeElement<TKey>(TKey key, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? customFormatter = null,IInspectionEquality? equality=null) where TKey : notnull
        => Element.CreateFormatted(key, customFormatter, formatter, equality);

    private static (Dictionary<TKey, (T Value, int Index)> Items, List<TKey> Order) IndexByKey<T, TKey>(
        IEnumerable<T> source, Func<T, TKey> key,IEqualityComparer<TKey> comparer) where TKey : notnull
    {
        var capacity = source is IReadOnlyCollection<T> c ? c.Count : source.TryGetNonEnumeratedCount(out var count) ? count : 0;
        var items = new Dictionary<TKey, (T, int)>(capacity,comparer);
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
