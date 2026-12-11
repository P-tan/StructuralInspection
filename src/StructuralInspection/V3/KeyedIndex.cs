namespace StructuralInspection;

// One typed identity index and matching algorithm for inspection and comparison. No InspectionNode, Path, Change, boxing of keys, or payload creation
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

    // A compact position-only alignment. For the common same-order case,
    // the identity mapping is implicit: no pair array or key rehashing.
    internal sealed class SlotAlignment(int afterCount,int[]? beforeForAfter,int[] removed,bool reordered)
    {
        internal int Count=>checked(removed.Length+afterCount);
        internal bool Reordered=>reordered;
        internal bool IsIdentity=>beforeForAfter is null && removed.Length==0;
        internal (int Before,int After) this[int slot]
        {
            get
            {
                if((uint)slot>=(uint)Count)throw new ArgumentOutOfRangeException(nameof(slot));
                if(slot<removed.Length)return(removed[slot],-1);
                int current=slot-removed.Length;
                return(beforeForAfter is null?current:beforeForAfter[current],current);
            }
        }
    }

    internal SlotAlignment AlignSlots(KeyedIndex<TKey,TValue> after)
    {
        int[]? mapping=null;
        int matched=0,previous=-1;
        bool reordered=false;
        for(int i=0;i<after.order.Count;i++)
        {
            var key=after.order[i];
            int old=i<order.Count && items.Comparer.Equals(order[i],key)
                ? i : items.TryGetValue(key,out var entry)?entry.Position:-1;
            if(old!=i && mapping is null)
            {
                mapping=new int[after.order.Count];
                for(int j=0;j<i;j++)mapping[j]=j;
            }
            if(mapping is not null)mapping[i]=old;
            if(old<0)continue;
            matched++;
            if(old<previous)reordered=true;
            previous=old;
        }
        int[] removed=matched==order.Count?[]:new int[order.Count-matched];
        if(removed.Length!=0)
        {
            int next=0;
            for(int i=0;i<order.Count;i++)
                if(!after.items.ContainsKey(order[i]))removed[next++]=i;
        }
        return new(after.order.Count,mapping,removed,reordered);
    }

    // Preserve both original spellings and payloads for generic consumers.
    internal IEnumerable<Match> MatchWith(KeyedIndex<TKey, TValue> after)
    {
        var alignment=AlignSlots(after);
        for(int i=0;i<alignment.Count;i++)
        {
            var (old,current)=alignment[i];
            yield return new(old<0?null:GetEntry(order[old]),current<0?null:after.GetEntry(after.order[current]));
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
