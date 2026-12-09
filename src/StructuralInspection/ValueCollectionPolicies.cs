using ValueCollections;

namespace StructuralInspection;

internal sealed class ValueCollectionPolicies : BclCollectionPolicies
{
    internal static readonly ValueCollectionPolicies Legacy = new();

    internal override (IEqualityComparer<K> Key,IEqualityComparer<V> Value,bool Ordered) MapPolicy<K,V>(IReadOnlyDictionary<K,V> map)
        => map switch
        {
            IValueOrderedDictionary<K,V> x => (x.KeyComparer,x.ValueComparer,true),
            IValueDictionary<K,V> x => (x.KeyComparer,x.ValueComparer,false),
            _ => base.MapPolicy(map)
        };
    internal override IEqualityComparer<T> SetPolicy<T>(IReadOnlySet<T> set) =>
        set is IValueSet<T> x ? x.ElementComparer : base.SetPolicy(set);

    internal override IEqualityComparer<T> SequencePolicy<T>(IEnumerable<T> source)
        => (source as IValueSequence<T>)?.ElementComparer ?? EqualityComparer<T>.Default;

    // Normalize ordered value sequences to positional semantics. Unknown value
    // domains and erased sets cannot safely use sequence semantics.
    internal override GroupKind SequenceKind<T>(IEnumerable<T> source) => source switch
    {
        IValueStack<T> => GroupKind.Sequence,
        IValueQueue<T> => GroupKind.Sequence,
        IValueDeque<T> => GroupKind.Sequence,
        IValueList<T> => GroupKind.Sequence,
        IValueCollection<T> or IReadOnlySet<T> or System.Collections.IDictionary =>
            throw new NotSupportedException("Collection domain erased or unsupported. Declare its semantic interface or use InspectionAtomic."),
        _ => GroupKind.Sequence
    };
}
