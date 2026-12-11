namespace StructuralInspection;

// One typed identity index and matching algorithm for the direct and snapshot
// paths. No InspectionNode, Path, Change, boxing of keys, or payload creation
// is required by the index. Both original key spellings remain accessible.
internal sealed class KeyedIndex<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, (TValue Value, int Position)> items;
    private readonly List<TKey> order;

    private KeyedIndex(int capacity, IEqualityComparer<TKey> comparer)
    {
        items = new(capacity, comparer);
        order = new(capacity);
    }

    internal static KeyedIndex<TKey, TValue> Create(IEnumerable<TValue> source,
        Func<TValue, TKey> key, IEqualityComparer<TKey> comparer)
    {
        int capacity = source is IReadOnlyCollection<TValue> collection ? collection.Count :
            source.TryGetNonEnumeratedCount(out int count) ? count : 0;
        var result = new KeyedIndex<TKey, TValue>(capacity, comparer);
        foreach (var value in source)
        {
            var identity = key(value);
            if (identity is null || !result.items.TryAdd(identity, (value, result.order.Count)))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            result.order.Add(identity);
        }
        return result;
    }

    internal bool TryGetValue(TKey key, out TValue value)
    {
        if (items.TryGetValue(key, out var entry))
        {
            value = entry.Value;
            return true;
        }
        value = default!;
        return false;
    }

    internal readonly record struct Entry(TKey Key, TValue Value, int Position);
    internal readonly record struct Match(Entry? Before, Entry? After);

    private Entry GetEntry(TKey key)
    {
        var (value, position) = items[key];
        return new(order[position], value, position);
    }

    // Removed entries first, then additions and matches in after order.
    // The callers decide when to materialize payloads and paths.
    internal IEnumerable<Match> MatchWith(KeyedIndex<TKey, TValue> after)
    {
        foreach (var key in order)
            if (!after.items.ContainsKey(key))
                yield return new(GetEntry(key), null);
        foreach (var key in after.order)
        {
            var current = after.GetEntry(key);
            if (items.TryGetValue(key, out var old))
                yield return new(new Entry(order[old.Position], old.Value, old.Position), current);
            else
                yield return new(null, current);
        }
    }

    internal bool HasRelativeReorder(KeyedIndex<TKey, TValue> after)
    {
        int previous = -1;
        foreach (var key in after.order)
        {
            if (!items.TryGetValue(key, out var entry)) continue;
            if (entry.Position < previous) return true;
            previous = entry.Position;
        }
        return false;
    }

    internal IEnumerable<TKey> SurvivingKeys(KeyedIndex<TKey, TValue> other)
    {
        foreach (var key in order)
            if (other.items.ContainsKey(key))
                yield return key;
    }
}
