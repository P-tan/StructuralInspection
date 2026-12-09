using CollectionIntegrationSpike;
using ValueCollections;

namespace CollectionIntegrationSpike.ValueCollectionsAdapter;

public sealed class Policies : ICollectionPolicies
{
    public static Policies Instance { get; } = new();

    public IEqualityComparer<T>? Sequence<T>(IReadOnlyCollection<T> source)
        => source switch
        {
            IValueStack<T> x => x.ElementComparer,
            IValueQueue<T> x => x.ElementComparer,
            IValueDeque<T> x => x.ElementComparer,
            IValueList<T> x => x.ElementComparer,
            IValueCollection<T> => throw new NotSupportedException("Erased or unsupported ValueCollections domain."),
            _ => null
        };

    public MapPolicy<K,V>? Map<K,V>(IReadOnlyDictionary<K,V> source) where K : notnull
        => source switch
        {
            IValueOrderedDictionary<K,V> x => new(x.KeyComparer, x.ValueComparer, true),
            IValueDictionary<K,V> x => new(x.KeyComparer, x.ValueComparer, false),
            _ => null
        };

    public IEqualityComparer<T>? Set<T>(IReadOnlySet<T> source)
        => (source as IValueSet<T>)?.ElementComparer;

    public static MultiMapView<K,V,IValueSet<V>> MultiMap<K,V>(IValueMultiMap<K,V> source) where K : notnull
        => new(source, source.Count, source.KeyComparer, source.ValueComparer);

    public static PriorityView<E,P> Priority<E,P>(IValuePriorityQueue<E,P> source) where P : notnull
        => new(source, source.Count, source.ElementComparer, source.PriorityComparer, source.OrderingComparer);
}
