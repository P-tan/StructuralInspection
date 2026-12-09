namespace StructuralInspection;

// Internal views borrow the source. A collection adapter resolves policies
// once, without materializing elements or changing enumeration order.
internal readonly record struct MultiMapInput<K,V,TSet>(IEnumerable<KeyValuePair<K,TSet>> Entries,
    IEqualityComparer<K> KeyComparer, IEqualityComparer<V> ValueComparer) where K : notnull;

internal readonly record struct PriorityInput<E,P>(IEnumerable<(E Element,P Priority)> Entries,
    int Count, IEqualityComparer<E> ElementComparer, IEqualityComparer<P> PriorityComparer,
    IComparer<P> OrderingComparer) where P : notnull;
