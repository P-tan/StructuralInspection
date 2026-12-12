using System.Collections.Immutable;
using StructuralInspection;

namespace CollectionIntegrationSpike;

// Candidate boundary only. No registry, reflection, dynamic loading, or
// dependency on a concrete collection library. Policies are selected once
// per collection, not once per element.
public readonly record struct MapPolicy<K,V>(IEqualityComparer<K> Key, IEqualityComparer<V> Value, bool Ordered)
    where K : notnull;

public interface ICollectionPolicies
{
    IEqualityComparer<T>? Sequence<T>(IReadOnlyCollection<T> source);
    MapPolicy<K,V>? Map<K,V>(IReadOnlyDictionary<K,V> source) where K : notnull;
    IEqualityComparer<T>? Set<T>(IReadOnlySet<T> source);
}

public readonly record struct MultiMapView<K,V,TSet>(
    IEnumerable<KeyValuePair<K,TSet>> Entries, int Count,
    IEqualityComparer<K> KeyComparer, IEqualityComparer<V> ValueComparer)
    where K : notnull where TSet : IReadOnlySet<V>;

public readonly record struct PriorityView<E,P>(
    IEnumerable<(E Element,P Priority)> Entries, int Count,
    IEqualityComparer<E> ElementComparer, IEqualityComparer<P> PriorityComparer,
    IComparer<P> OrderingComparer) where P : notnull;

// Exercise the actual v3 snapshot model. These are probe-only entrypoints,
// not proposals to expose scalar-only inspection APIs.
public static class CoreProbe
{
    private static IEqualityComparer<T> SequencePolicy<T>(IReadOnlyCollection<T> source, ICollectionPolicies? policies)
    {
        if (source is IReadOnlySet<T> || source is System.Collections.IDictionary)
            throw new NotSupportedException("An erased set or map is not a sequence.");
        return policies?.Sequence(source) ?? EqualityComparer<T>.Default;
    }

    private static InspectionNode.Group Sequence<T>(IReadOnlyCollection<T> source, ICollectionPolicies? policies)
    {
        var comparer = SequencePolicy(source, policies);
        var children = source.Select((value, i) =>
            (InspectionNode)InspectionNode.Scalar.Create(new StructuralInspection.PathSegment.Index(i), value, comparer))
            .ToImmutableArray();
        return new(StructuralInspection.PathSegment.Root.Instance, GroupKind.Sequence, children,
            valuePolicy: InspectionIdentity.CreateTyped(comparer));
    }

    public static bool SequenceEqual<T>(IReadOnlyCollection<T> before, IReadOnlyCollection<T> after, ICollectionPolicies? policies)
    {
        var b = Sequence(before, policies);
        var a = Sequence(after, policies);
        return b.Equals(a) && b.GetHashCode() == a.GetHashCode() && !b.CompareStructure(a).HasChanges;
    }

    private static MapPolicy<K,V> ReadMap<K,V>(IReadOnlyDictionary<K,V> source, ICollectionPolicies? policies) where K : notnull
        => policies?.Map(source) ?? (source switch
        {
            Dictionary<K,V> map => new MapPolicy<K,V>(map.Comparer, EqualityComparer<V>.Default, false),
            OrderedDictionary<K,V> map => new MapPolicy<K,V>(map.Comparer, EqualityComparer<V>.Default, true),
            _ => throw new NotSupportedException("Unknown map equality policy.")
        });

    private static InspectionNode.Group Map<K,V>(IReadOnlyDictionary<K,V> source, ICollectionPolicies? policies) where K : notnull
    {
        var policy = ReadMap(source, policies);
        var children = source.Select(pair =>
            (InspectionNode)InspectionNode.Scalar.Create(StructuralInspection.PathSegment.Key.Create(pair.Key, policy.Key), pair.Value, policy.Value))
            .ToImmutableArray();
        return new(StructuralInspection.PathSegment.Root.Instance, policy.Ordered ? GroupKind.KeyedSequence : GroupKind.Map,
            children, InspectionIdentity.CreateTyped(policy.Key), InspectionIdentity.CreateTyped(policy.Value));
    }

    public static string[] MapChanges<K,V>(IReadOnlyDictionary<K,V> before, IReadOnlyDictionary<K,V> after, ICollectionPolicies? policies)
        where K : notnull
        => Map(before, policies).CompareStructure(Map(after, policies)).Changes.Select(c => c.GetType().Name).ToArray();

    private static InspectionNode.Group Set<T>(IReadOnlySet<T> source, StructuralInspection.PathSegment segment, ICollectionPolicies? policies)
    {
        var comparer = policies?.Set(source) ?? (source is HashSet<T> set
            ? set.Comparer : throw new NotSupportedException("Unknown set equality policy."));
        // The native set comparer controls membership, not scalar value equality.
        var children = source.Select(value =>
            (InspectionNode)InspectionNode.Scalar.Create(StructuralInspection.PathSegment.Key.CreateSetElement(value, comparer), value))
            .ToImmutableArray();
        return new(segment, GroupKind.Set, children, InspectionIdentity.CreateTyped(comparer));
    }

    public static string[] SetChanges<T>(IReadOnlySet<T> before, IReadOnlySet<T> after, ICollectionPolicies? policies)
        => Set(before, StructuralInspection.PathSegment.Root.Instance, policies)
            .CompareStructure(Set(after, StructuralInspection.PathSegment.Root.Instance, policies)).Changes.Select(c => c.GetType().Name).ToArray();

    private static InspectionNode.Group MultiMap<K,V,TSet>(MultiMapView<K,V,TSet> view, ICollectionPolicies? policies)
        where K : notnull where TSet : IReadOnlySet<V>
        => new(StructuralInspection.PathSegment.Root.Instance, GroupKind.Map,
            view.Entries.Select(pair => (InspectionNode)Set(pair.Value,
                StructuralInspection.PathSegment.Key.Create(pair.Key, view.KeyComparer), policies)).ToImmutableArray(),
            InspectionIdentity.CreateTyped(view.KeyComparer), InspectionIdentity.CreateTyped(view.ValueComparer));

    public static string[] MultiMapChanges<K,V,TSet>(MultiMapView<K,V,TSet> before, MultiMapView<K,V,TSet> after, ICollectionPolicies? policies)
        where K : notnull where TSet : IReadOnlySet<V>
        => MultiMap(before, policies).CompareStructure(MultiMap(after, policies)).Changes.Select(c => c.GetType().Name).ToArray();

    private static InspectionNode.Group Priority<E,P>(PriorityView<E,P> view) where P : notnull
    {
        var children = view.Entries.Select((entry, i) => (InspectionNode)new InspectionNode.Group(
            new StructuralInspection.PathSegment.Index(i), GroupKind.Object,
            [
                InspectionNode.Scalar.Create(new StructuralInspection.PathSegment.Member("Element"), entry.Element, view.ElementComparer),
                InspectionNode.Scalar.Create(new StructuralInspection.PathSegment.Member("Priority"), entry.Priority, view.PriorityComparer)
            ])).ToImmutableArray();
        return new(StructuralInspection.PathSegment.Root.Instance, GroupKind.Sequence, children,
            keyPolicy: InspectionIdentity.CreateTyped(view.PriorityComparer),
            valuePolicy: InspectionIdentity.CreateTyped(view.ElementComparer), orderingPolicy: view.OrderingComparer);
    }

    public static string[] PriorityChanges<E,P>(PriorityView<E,P> before, PriorityView<E,P> after) where P : notnull
        => Priority(before).CompareStructure(Priority(after)).Changes.Select(c => c.GetType().Name).ToArray();
}
