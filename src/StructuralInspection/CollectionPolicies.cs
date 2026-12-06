using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using ValueCollections;

namespace StructuralInspection;

public static partial class InspectionRuntime
{
    private static bool IsDefault<T>(IEqualityComparer<T> comparer) => ReferenceEquals(comparer,EqualityComparer<T>.Default);

    // Native sorted structures expose order, not a hash equality policy. Accept
    // only known string ordinal policies or the default non-string ordering
    // under the documented order/equality coherence contract.
    private static IEqualityComparer<T> FromOrdering<T>(IComparer<T> ordering)
    {
        if (typeof(T)==typeof(string))
        {
            if (ReferenceEquals(ordering,StringComparer.Ordinal) || ReferenceEquals(ordering,StringComparer.OrdinalIgnoreCase))
                return (IEqualityComparer<T>)ordering;
        }
        else if (ReferenceEquals(ordering,Comparer<T>.Default)) return EqualityComparer<T>.Default;
        throw new NotSupportedException("Sorted collection ordering has no known compatible hash equality policy. Use ValueCollections or InspectionAtomic.");
    }

    private static (IEqualityComparer<K> Key,IEqualityComparer<V> Value,bool Ordered) MapPolicy<K,V>(IReadOnlyDictionary<K,V> map) where K:notnull
        => map switch
        {
            IValueOrderedDictionary<K,V> x => (x.KeyComparer,x.ValueComparer,true),
            IValueDictionary<K,V> x => (x.KeyComparer,x.ValueComparer,false),
            OrderedDictionary<K,V> x => (x.Comparer,EqualityComparer<V>.Default,true),
            Dictionary<K,V> x => (x.Comparer,EqualityComparer<V>.Default,false),
            ImmutableDictionary<K,V> x => (x.KeyComparer,x.ValueComparer,false),
            FrozenDictionary<K,V> x => (x.Comparer,EqualityComparer<V>.Default,false),
            SortedDictionary<K,V> x => (FromOrdering(x.Comparer),EqualityComparer<V>.Default,false),
            SortedList<K,V> x => (FromOrdering(x.Comparer),EqualityComparer<V>.Default,false),
            ImmutableSortedDictionary<K,V> x => (FromOrdering(x.KeyComparer),x.ValueComparer,false),
            _ => throw new NotSupportedException("Dictionary equality policy is unknown. Use a supported map or InspectionAtomic.")
        };
    private static IEqualityComparer<T> SetPolicy<T>(IReadOnlySet<T> set) => set switch
    {
        IValueSet<T> x => x.ElementComparer,
        HashSet<T> x => x.Comparer,
        ImmutableHashSet<T> x => x.KeyComparer,
        FrozenSet<T> x => x.Comparer,
        SortedSet<T> x => FromOrdering(x.Comparer),
        ImmutableSortedSet<T> x => FromOrdering(x.KeyComparer),
        _ => throw new NotSupportedException("Set equality policy is unknown. Use a supported set or InspectionAtomic.")
    };

    private static IEqualityComparer<T> SequencePolicy<T>(IEnumerable<T> source)
        => (source as IValueSequence<T>)?.ElementComparer ?? EqualityComparer<T>.Default;

    // Preserve known ordered value domains even through a read-only interface.
    // Unknown value domains and erased sets cannot safely use sequence semantics.
    private static GroupKind SequenceKind<T>(IEnumerable<T> source) => source switch
    {
        IValueStack<T> => GroupKind.Stack,
        IValueQueue<T> => GroupKind.Queue,
        IValueDeque<T> => GroupKind.Deque,
        IValueList<T> => GroupKind.Sequence,
        IValueCollection<T> or IReadOnlySet<T> =>
            throw new NotSupportedException("Collection domain erased or unsupported. Declare its semantic interface or use InspectionAtomic."),
        _ => GroupKind.Sequence
    };
    private static bool NeedsSequencePolicy<T>(IEnumerable<T> source)
        => source is IValueCollection<T> or IReadOnlySet<T>;

    // Explicit nondefault equality applies to the whole value. Preserve scalar
    // presentation if the generator's usual shape is scalar; otherwise use the
    // raw value as an atomic node instead of inventing a member-level equality.
    private static ValueTree PolicyValue<T>(T value,Func<T,ValueTree> inspect,bool scalar,IInspectionEquality? policy)
        => policy is null ? inspect(value) :
            (scalar && inspect(value) is Scalar s ? s : new Scalar(value)).WithEquality(policy);

    public static Group InspectCollection<T>(IReadOnlyCollection<T> values,Func<T,ValueTree> inspect,bool scalar)
    {
        var kind=SequenceKind(values);
        var policy=InspectionIdentity.Create(SequencePolicy(values));
        return policy is null ? InspectSequenceCore(values,inspect,null,kind) :
            InspectSequenceCore(values,x=>PolicyValue(x,inspect,scalar,policy),policy,kind);
    }
    public static IEnumerable<Change> DiffCollection<T>(IReadOnlyCollection<T> before,IReadOnlyCollection<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        bool scalar,bool directScalar)
    {
        // BCL/non-policy collections need no policy lookup or intermediary iterator.
        // This dispatch only checks type/identity; enumeration remains deferred.
        if (!NeedsSequencePolicy(before) && !NeedsSequencePolicy(after))
            return directScalar ? DiffScalarSequence(before,after,path,inspect) : DiffSequence(before,after,path,inspect,diff);
        return DiffCollectionWithPolicy(before,after,path,inspect,diff,scalar,directScalar);
    }

    private static IEnumerable<Change> DiffCollectionWithPolicy<T>(IReadOnlyCollection<T> before,IReadOnlyCollection<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        bool scalar,bool directScalar)
    {
        if (ReferenceEquals(before,after)) yield break;
        var bk=SequenceKind(before);var ak=SequenceKind(after);
        var bc=SequencePolicy(before);var ac=SequencePolicy(after);
        if (bk!=ak || !ReferenceEquals(bc,ac))
        {
            yield return new(ChangeKind.Modified,path,InspectCollection(before,inspect,scalar),InspectCollection(after,inspect,scalar));
            yield break;
        }
        if (IsDefault(ac))
        {
            foreach(var change in directScalar?DiffScalarSequence(before,after,path,inspect):DiffSequence(before,after,path,inspect,diff))
                yield return change;
            yield break;
        }
        var policy=InspectionIdentity.Create(ac)!;
        ValueTree Inspect(T value)=>PolicyValue(value,inspect,scalar,policy);
        foreach(var change in DiffScalarSequenceCore(before,after,path,Inspect,ac)) yield return change;
    }

    private static IEnumerable<Change> DiffPolicyValue<T>(T before,T after,ValueStack<PathSegment> path,
        Func<T,ValueTree> inspect,IEqualityComparer<T> comparer)
    {
        if (!comparer.Equals(before,after)) yield return new(ChangeKind.Modified,path,inspect(before),inspect(after));
    }

    public static Group InspectMap<K,V>(IReadOnlyDictionary<K,V> map,Func<V,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
    {
        var (key,value,ordered)=MapPolicy(map);
        return InspectMapCore(map,inspect,scalar,keyFormatter,customKeyFormatter,key,value,ordered);
    }
    private static Group InspectMapCore<K,V>(IReadOnlyDictionary<K,V> map,Func<V,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,
        IEqualityComparer<K> key,IEqualityComparer<V> value,bool ordered) where K:notnull
    {
        var kp=InspectionIdentity.Create(key);var vp=InspectionIdentity.Create(value);
        return InspectKeyedCore(map,x=>x.Key,x=>PolicyValue(x.Value,inspect,scalar,vp),ordered?GroupKind.OrderedMap:GroupKind.Map,
            keyFormatter,customKeyFormatter,key,kp,vp);
    }
    public static IEnumerable<Change> DiffMap<K,V>(IReadOnlyDictionary<K,V> before,IReadOnlyDictionary<K,V> after,
        ValueStack<PathSegment> path,Func<V,ValueTree> inspect,Func<V,V,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
    {
        if (ReferenceEquals(before,after)) yield break;
        var (bk,bv,bo)=MapPolicy(before);var (ak,av,ao)=MapPolicy(after);
        if (bo!=ao || !ReferenceEquals(bk,ak)||!ReferenceEquals(bv,av))
        {
            yield return new(ChangeKind.Modified,path,InspectMapCore(before,inspect,scalar,keyFormatter,customKeyFormatter,bk,bv,bo),
                InspectMapCore(after,inspect,scalar,keyFormatter,customKeyFormatter,ak,av,ao));
            yield break;
        }
        var kp=InspectionIdentity.Create(ak);var vp=InspectionIdentity.Create(av);
        ValueTree Inspect(V v)=>PolicyValue(v,inspect,scalar,vp);
        foreach(var c in DiffKeyedCore(before,after,x=>x.Key,path,x=>Inspect(x.Value),
            (a,b,p)=>vp is null?diff(a.Value,b.Value,p):DiffPolicyValue(a.Value,b.Value,p,Inspect,av),
            ao,keyFormatter,customKeyFormatter,ak,kp)) yield return c;
    }

    public static Group InspectSet<T>(IReadOnlySet<T> set,Func<T,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where T:notnull
    {
        var c=SetPolicy(set);var p=InspectionIdentity.Create(c);
        return InspectKeyedCore(set,x=>x,x=>PolicyValue(x,inspect,scalar,p),GroupKind.Set,keyFormatter,customKeyFormatter,c,p,p);
    }
    public static IEnumerable<Change> DiffSet<T>(IReadOnlySet<T> before,IReadOnlySet<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where T:notnull
    {
        if (ReferenceEquals(before,after)) yield break;
        var bc=SetPolicy(before);var ac=SetPolicy(after);
        if (!ReferenceEquals(bc,ac))
        {
            yield return new(ChangeKind.Modified,path,InspectSet(before,inspect,scalar,keyFormatter,customKeyFormatter),
                InspectSet(after,inspect,scalar,keyFormatter,customKeyFormatter));
            yield break;
        }
        var p=InspectionIdentity.Create(ac);
        ValueTree Inspect(T v)=>PolicyValue(v,inspect,scalar,p);
        foreach(var c in DiffKeyedCore(before,after,x=>x,path,Inspect,
            (a,b,q)=>p is null?diff(a,b,q):DiffPolicyValue(a,b,q,Inspect,ac),false,keyFormatter,customKeyFormatter,ac,p)) yield return c;
    }

    // An InspectionKey already defines a different matching domain. Do not
    // silently combine it with a custom whole-element equality policy.
    public static void RequireDefaultSequencePolicy<T>(IEnumerable<T> values)
    {
        _=SequenceKind(values);
        if (!IsDefault(SequencePolicy(values)))
            throw new NotSupportedException("InspectionKey and a custom sequence element comparer cannot be combined. Use InspectionAtomic or a default sequence policy.");
    }

    public static Group InspectKeyedSequence<T,K>(IEnumerable<T> values,Func<T,K> key,Func<T,ValueTree> inspect,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
    {
        RequireDefaultSequencePolicy(values);
        return InspectKeyed(values,key,inspect,SequenceKind(values),keyFormatter,customKeyFormatter);
    }
    public static IEnumerable<Change> DiffKeyedSequence<T,K>(IEnumerable<T> before,IEnumerable<T> after,
        Func<T,K> key,ValueStack<PathSegment> path,Func<T,ValueTree> inspect,
        Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
    {
        if(ReferenceEquals(before,after))yield break;
        RequireDefaultSequencePolicy(before);RequireDefaultSequencePolicy(after);
        if(SequenceKind(before)!=SequenceKind(after))
        {
            yield return new(ChangeKind.Modified,path,InspectKeyedSequence(before,key,inspect,keyFormatter,customKeyFormatter),
                InspectKeyedSequence(after,key,inspect,keyFormatter,customKeyFormatter));
            yield break;
        }
        foreach(var change in DiffKeyed(before,after,key,path,inspect,diff,true,keyFormatter,customKeyFormatter))yield return change;
    }

    // These types require dedicated traversal semantics. An erased multimap is
    // rejected by MapPolicy; a statically recognized one is handled explicitly.
    public static Group InspectMultiMap<K,V>(IValueMultiMap<K,V> map,
        Func<IValueSet<V>,ValueTree> inspect,Func<object?,CultureInfo,string?>? keyFormatter,
        Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
        => InspectKeyedCore(map,x=>x.Key,x=>inspect(x.Value),GroupKind.MultiMap,keyFormatter,customKeyFormatter,
            map.KeyComparer,InspectionIdentity.Create(map.KeyComparer),InspectionIdentity.Create(map.ValueComparer));

    public static IEnumerable<Change> DiffMultiMap<K,V>(IValueMultiMap<K,V> before,IValueMultiMap<K,V> after,
        ValueStack<PathSegment> path,Func<IValueSet<V>,ValueTree> inspect,
        Func<IValueSet<V>,IValueSet<V>,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
    {
        if (ReferenceEquals(before,after)) yield break;
        if (!ReferenceEquals(before.KeyComparer,after.KeyComparer)||!ReferenceEquals(before.ValueComparer,after.ValueComparer))
        {
            yield return new(ChangeKind.Modified,path,InspectMultiMap(before,inspect,keyFormatter,customKeyFormatter),
                InspectMultiMap(after,inspect,keyFormatter,customKeyFormatter));
            yield break;
        }
        foreach(var c in DiffKeyedCore(before,after,x=>x.Key,path,x=>inspect(x.Value),(a,b,p)=>diff(a.Value,b.Value,p),
            false,keyFormatter,customKeyFormatter,after.KeyComparer,InspectionIdentity.Create(after.KeyComparer))) yield return c;
    }

    // Priority queues are compared in dequeue order. Index is positional; ties
    // are FIFO and duplicate entries are legal. No move detection is implied.
    private static readonly Member QueueElement = new("Element");
    private static readonly Member QueuePriority = new("Priority");

    public static Group InspectPriorityQueue<E,P>(IValuePriorityQueue<E,P> queue,
        Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        bool scalarElement,bool scalarPriority) where P:notnull
    {
        var ep=InspectionIdentity.Create(queue.ElementComparer);
        var pp=InspectionIdentity.Create(queue.PriorityComparer);
        ValueTree Inspect((E Element,P Priority) item)=>new Group(GroupKind.Record,[
            new NamedValue(QueueElement,PolicyValue(item.Element,inspectElement,scalarElement,ep)),
            new NamedValue(QueuePriority,PolicyValue(item.Priority,inspectPriority,scalarPriority,pp))]);
        var items=ImmutableArray.CreateBuilder<NamedValue>(queue.Count);
        int i=0;
        foreach(var entry in queue)items.Add(new(new Index(i++),Inspect(entry)));
        return new(GroupKind.PriorityQueue,(items.Count==items.Capacity?items.MoveToImmutable():items.ToImmutable()).ToValueArray(),
            pp,ep,queue.OrderingComparer);
    }

    public static IEnumerable<Change> DiffPriorityQueue<E,P>(IValuePriorityQueue<E,P> before,IValuePriorityQueue<E,P> after,
        ValueStack<PathSegment> path,Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        Func<E,E,ValueStack<PathSegment>,IEnumerable<Change>> diffElement,
        Func<P,P,ValueStack<PathSegment>,IEnumerable<Change>> diffPriority,
        bool scalarElement,bool scalarPriority) where P:notnull
    {
        if(ReferenceEquals(before,after))yield break;
        if(!ReferenceEquals(before.OrderingComparer,after.OrderingComparer)||
            !ReferenceEquals(before.PriorityComparer,after.PriorityComparer)||
            !ReferenceEquals(before.ElementComparer,after.ElementComparer))
        {
            yield return new(ChangeKind.Modified,path,
                InspectPriorityQueue(before,inspectElement,inspectPriority,scalarElement,scalarPriority),
                InspectPriorityQueue(after,inspectElement,inspectPriority,scalarElement,scalarPriority));
            yield break;
        }
        var ep=InspectionIdentity.Create(after.ElementComparer);
        var pp=InspectionIdentity.Create(after.PriorityComparer);
        ValueTree Element(E v)=>PolicyValue(v,inspectElement,scalarElement,ep);
        ValueTree Priority(P v)=>PolicyValue(v,inspectPriority,scalarPriority,pp);
        ValueTree Inspect((E Element,P Priority) item)=>new Group(GroupKind.Record,[
            new NamedValue(QueueElement,Element(item.Element)),new NamedValue(QueuePriority,Priority(item.Priority))]);
        IEnumerable<Change> Diff((E Element,P Priority) a,(E Element,P Priority) b,ValueStack<PathSegment> p)
        {
            foreach(var c in ep is null?diffElement(a.Element,b.Element,p.Push(QueueElement)):
                DiffPolicyValue(a.Element,b.Element,p.Push(QueueElement),Element,after.ElementComparer))yield return c;
            foreach(var c in pp is null?diffPriority(a.Priority,b.Priority,p.Push(QueuePriority)):
                DiffPolicyValue(a.Priority,b.Priority,p.Push(QueuePriority),Priority,after.PriorityComparer))yield return c;
        }
        foreach(var c in DiffSequence(before,after,path,Inspect,Diff))yield return c;
    }
}
