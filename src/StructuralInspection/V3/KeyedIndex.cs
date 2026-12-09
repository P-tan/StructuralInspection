namespace StructuralInspection;

// One typed identity index and matching algorithm for the direct and snapshot
// paths. No InspectionNode, Path, Change, boxing of keys, or payload creation
// is required by the index. Both original key spellings remain accessible.
internal sealed class KeyedIndex<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, int> items;
    private readonly List<Entry> order;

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
            if (identity is null || !result.items.TryAdd(identity, result.order.Count))
                throw new ArgumentException("Inspection keys must be non-null and unique.");
            result.order.Add(new(identity, value, result.order.Count));
        }
        return result;
    }

    internal readonly record struct Entry(TKey Key, TValue Value, int Position);
    internal readonly record struct Match(Entry? Before, Entry? After);

    // Removed entries first, then additions and matches in after order.
    // The callers decide when to materialize payloads and paths.
    internal IEnumerable<Match> MatchWith(KeyedIndex<TKey, TValue> after)
    {
        foreach (var old in order)
            if (!after.items.ContainsKey(old.Key))
                yield return new(old, null);
        foreach (var current in after.order)
        {
            if (items.TryGetValue(current.Key, out int position))
                yield return new(order[position], current);
            else
                yield return new(null, current);
        }
    }

    internal bool HasRelativeReorder(KeyedIndex<TKey, TValue> after)
    {
        int previous = -1;
        foreach (var current in after.order)
        {
            if (!items.TryGetValue(current.Key, out int position)) continue;
            if (position < previous) return true;
            previous = position;
        }
        return false;
    }

    internal IEnumerable<TKey> SurvivingKeys(KeyedIndex<TKey, TValue> other)
    {
        foreach (var entry in order)
            if (other.items.ContainsKey(entry.Key))
                yield return entry.Key;
    }
}
