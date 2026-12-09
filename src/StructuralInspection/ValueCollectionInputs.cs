using ValueCollections;

namespace StructuralInspection;

internal static class ValueCollectionInputs
{
    internal static MultiMapInput<K,V,IValueSet<V>> View<K,V>(IValueMultiMap<K,V> source) where K : notnull =>
        new(source, source.KeyComparer, source.ValueComparer);

    internal static PriorityInput<E,P> View<E,P>(IValuePriorityQueue<E,P> source) where P : notnull =>
        new(source, source.Count, source.ElementComparer, source.PriorityComparer, source.OrderingComparer);
}
