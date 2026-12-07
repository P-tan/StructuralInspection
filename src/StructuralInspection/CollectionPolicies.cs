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

    // Normalize ordered value sequences to positional semantics. Unknown value
    // domains and erased sets cannot safely use sequence semantics.
    private static GroupKind SequenceKind<T>(IEnumerable<T> source) => source switch
    {
        IValueStack<T> => GroupKind.Sequence,
        IValueQueue<T> => GroupKind.Sequence,
        IValueDeque<T> => GroupKind.Sequence,
        IValueList<T> => GroupKind.Sequence,
        IValueCollection<T> or IReadOnlySet<T> or System.Collections.IDictionary =>
            throw new NotSupportedException("Collection domain erased or unsupported. Declare its semantic interface or use InspectionAtomic."),
        _ => GroupKind.Sequence
    };
    private static bool NeedsSequencePolicy<T>(IEnumerable<T> source)
        => source is IValueCollection<T> or IReadOnlySet<T> or System.Collections.IDictionary;

    // Native value comparers supply defaults for scalar projection only.
    // A native collection policy never changes the declared decomposition.
    private static IEqualityComparer<T> EffectiveValueComparer<T>(IEqualityComparer<T> comparer, bool scalar)
        => scalar ? comparer : EqualityComparer<T>.Default;

    private static bool SameComparer<T>(IEqualityComparer<T> before, IEqualityComparer<T> after)
        => ReferenceEquals(before, after) ||
           InspectionIdentity.SamePolicy(InspectionIdentity.CreateTyped(before), InspectionIdentity.CreateTyped(after));

    private static bool PolicyEquals<T>(T before, T after, IEqualityComparer<T> comparer)
        => before is null || after is null ? before is null && after is null : comparer.Equals(before, after);

    private static ValueTree PolicyValue<T>(T value, Func<T,ValueTree> inspect, bool scalar, IInspectionEquality? policy)
    {
        var projected = inspect(value);
        if (policy is null || !scalar) return projected;
        if (projected is not Scalar node)
            throw new InvalidOperationException("Scalar comparison policy requires a scalar projection.");
        return node.WithEquality(policy);
    }

    public static Group InspectCollection<T>(IReadOnlyCollection<T> values,Func<T,ValueTree> inspect,bool scalar)
        => InspectCollection(values,inspect,scalar,null);

    internal static Group InspectCollection<T>(IReadOnlyCollection<T> values,Func<T,ValueTree> inspect,bool scalar,
        IInspectionEquality? explicitPolicy)
    {
        var kind=SequenceKind(values);
        var policy=InspectionIdentity.Create(EffectiveValueComparer(SequencePolicy(values),scalar));
        return policy is null ? InspectSequenceCore(values,inspect,explicitPolicy,kind) :
            InspectSequenceCore(values,x=>PolicyValue(x,inspect,scalar,policy),policy,kind);
    }
    public static IEnumerable<Change> DiffCollection<T>(IReadOnlyCollection<T> before,IReadOnlyCollection<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        bool scalar,bool directScalar,Func<T,ValueTree>? inspectAfter=null)
        => DiffCollection(before,after,path,inspect,diff,scalar,directScalar,inspectAfter,null);

    internal static IEnumerable<Change> DiffCollection<T>(IReadOnlyCollection<T> before,IReadOnlyCollection<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        bool scalar,bool directScalar,Func<T,ValueTree>? inspectAfter,IInspectionEquality? explicitPolicy)
    {
        // BCL/non-policy collections need no policy lookup or intermediary iterator.
        // This dispatch only checks type/identity; enumeration remains deferred.
        if (!NeedsSequencePolicy(before) && !NeedsSequencePolicy(after))
            return directScalar ? DiffScalarSequence(before,after,path,inspect,inspectAfter) : DiffSequence(before,after,path,inspect,diff,inspectAfter);
        return DiffCollectionWithPolicy(before,after,path,inspect,diff,scalar,directScalar,inspectAfter,explicitPolicy);
    }

    private static IEnumerable<Change> DiffCollectionWithPolicy<T>(IReadOnlyCollection<T> before,IReadOnlyCollection<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        bool scalar,bool directScalar,Func<T,ValueTree>? inspectAfter,IInspectionEquality? explicitPolicy)
    {
        if (ReferenceEquals(before,after)) yield break;
        inspectAfter??=inspect;
        var bk=SequenceKind(before);var ak=SequenceKind(after);
        var bc=EffectiveValueComparer(SequencePolicy(before),scalar);var ac=EffectiveValueComparer(SequencePolicy(after),scalar);
        if (bk!=ak || !SameComparer(bc,ac))
        {
            yield return new Modified(path,InspectCollection(before,inspect,scalar,explicitPolicy),InspectCollection(after,inspectAfter,scalar,explicitPolicy));
            yield break;
        }
        if (IsDefault(ac))
        {
            foreach(var change in directScalar?DiffScalarSequence(before,after,path,inspect,inspectAfter):DiffSequence(before,after,path,inspect,diff,inspectAfter))
                yield return change;
            yield break;
        }
        var policy=InspectionIdentity.Create(ac)!;
        ValueTree Inspect(T value)=>PolicyValue(value,inspect,scalar,policy);
        foreach(var change in DiffScalarSequenceCore(before,after,path,Inspect,ac,x=>PolicyValue(x,inspectAfter,scalar,policy))) yield return change;
    }

    private static IEnumerable<Change> DiffPolicyValue<T>(T before,T after,ValueStack<PathSegment> path,
        Func<T,ValueTree> inspect,IEqualityComparer<T> comparer,Func<T,ValueTree>? inspectAfter=null)
    {
        if (!PolicyEquals(before,after,comparer)) yield return new Modified(path,inspect(before),(inspectAfter??inspect)(after));
    }

    public static Group InspectMap<K,V>(IReadOnlyDictionary<K,V> map,Func<V,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
        => InspectMap(map,inspect,scalar,keyFormatter,customKeyFormatter,null);

    internal static Group InspectMap<K,V>(IReadOnlyDictionary<K,V> map,Func<V,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,
        IInspectionEquality? explicitPolicy) where K:notnull
    {
        var (key,value,ordered)=MapPolicy(map);
        return InspectMapCore(map,inspect,scalar,keyFormatter,customKeyFormatter,key,value,ordered,explicitPolicy);
    }
    private static Group InspectMapCore<K,V>(IReadOnlyDictionary<K,V> map,Func<V,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,
        IEqualityComparer<K> key,IEqualityComparer<V> value,bool ordered,IInspectionEquality? explicitPolicy=null) where K:notnull
    {
        var kp=InspectionIdentity.Create(key);var vp=InspectionIdentity.Create(EffectiveValueComparer(value,scalar));
        return InspectKeyedCore(map,x=>x.Key,x=>PolicyValue(x.Value,inspect,scalar,vp),ordered?GroupKind.KeyedSequence:GroupKind.Map,
            keyFormatter,customKeyFormatter,key,kp,explicitPolicy??vp);
    }
    public static IEnumerable<Change> DiffMap<K,V>(IReadOnlyDictionary<K,V> before,IReadOnlyDictionary<K,V> after,
        ValueStack<PathSegment> path,Func<V,ValueTree> inspect,Func<V,V,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,Func<V,ValueTree>? inspectAfter=null) where K:notnull
        => DiffMap(before,after,path,inspect,diff,scalar,keyFormatter,customKeyFormatter,inspectAfter,null);

    internal static IEnumerable<Change> DiffMap<K,V>(IReadOnlyDictionary<K,V> before,IReadOnlyDictionary<K,V> after,
        ValueStack<PathSegment> path,Func<V,ValueTree> inspect,Func<V,V,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,Func<V,ValueTree>? inspectAfter,
        IInspectionEquality? explicitPolicy) where K:notnull
    {
        if (ReferenceEquals(before,after)) yield break;
        inspectAfter??=inspect;
        var (bk,bv,bo)=MapPolicy(before);var (ak,av,ao)=MapPolicy(after);
        bv=EffectiveValueComparer(bv,scalar);av=EffectiveValueComparer(av,scalar);
        if (bo!=ao || !SameComparer(bk,ak)||!SameComparer(bv,av))
        {
            yield return new Modified(path,InspectMapCore(before,inspect,scalar,keyFormatter,customKeyFormatter,bk,bv,bo,explicitPolicy),
                InspectMapCore(after,inspectAfter,scalar,keyFormatter,customKeyFormatter,ak,av,ao,explicitPolicy));
            yield break;
        }
        var kp=InspectionIdentity.Create(ak);var vp=InspectionIdentity.Create(av);
        ValueTree Inspect(V v)=>PolicyValue(v,inspect,scalar,vp);
        ValueTree InspectAfter(V v)=>PolicyValue(v,inspectAfter,scalar,vp);
        foreach(var c in DiffKeyedCore(before,after,x=>x.Key,path,x=>Inspect(x.Value),
            (a,b,p)=>vp is null?diff(a.Value,b.Value,p):DiffPolicyValue(a.Value,b.Value,p,Inspect,av,InspectAfter),
            ao,keyFormatter,customKeyFormatter,ak,kp,inspectAfter:x=>InspectAfter(x.Value))) yield return c;
    }

    // Dictionary cannot accept null keys, even when a native set can. A typed
    // value wrapper preserves native comparer semantics without boxing keys or
    // reserving an out-of-band key that could collide with a real element.
    private readonly record struct SetKey<T>(T Value);
    private sealed class SetKeyComparer<T>(IEqualityComparer<T> comparer) : IEqualityComparer<SetKey<T>>
    {
        public bool Equals(SetKey<T> a, SetKey<T> b) => comparer.Equals(a.Value,b.Value);
        public int GetHashCode(SetKey<T> key) => key.Value is null ? 0 : comparer.GetHashCode(key.Value);
    }

    public static Group InspectSet<T>(IReadOnlySet<T> set,Func<T,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter)
        => InspectSet(set,inspect,scalar,keyFormatter,customKeyFormatter,null);

    internal static Group InspectSet<T>(IReadOnlySet<T> set,Func<T,ValueTree> inspect,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,IInspectionEquality? explicitPolicy)
    {
        var c=SetPolicy(set);
        var p=InspectionIdentity.CreateTyped(c);
        return InspectKeyedCore(set,static x=>new SetKey<T>(x),inspect,GroupKind.Set,
            keyFormatter,customKeyFormatter,new SetKeyComparer<T>(c),p,explicitPolicy,
            k=>Element.CreateSetIdentity(k.Value,customKeyFormatter,keyFormatter,p));
    }

    public static IEnumerable<Change> DiffSet<T>(IReadOnlySet<T> before,IReadOnlySet<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,Func<T,ValueTree>? inspectAfter=null)
        => DiffSet(before,after,path,inspect,diff,scalar,keyFormatter,customKeyFormatter,inspectAfter,null);

    internal static IEnumerable<Change> DiffSet<T>(IReadOnlySet<T> before,IReadOnlySet<T> after,
        ValueStack<PathSegment> path,Func<T,ValueTree> inspect,Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,bool scalar,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,Func<T,ValueTree>? inspectAfter,
        IInspectionEquality? explicitPolicy)
    {
        if (ReferenceEquals(before,after)) yield break;
        inspectAfter??=inspect;
        var bc=SetPolicy(before);var ac=SetPolicy(after);
        if (!SameComparer(bc,ac))
        {
            yield return new Modified(path,InspectSet(before,inspect,scalar,keyFormatter,customKeyFormatter,explicitPolicy),
                InspectSet(after,inspectAfter,scalar,keyFormatter,customKeyFormatter,explicitPolicy));
            yield break;
        }
        var p=InspectionIdentity.CreateTyped(ac);
        foreach(var c in DiffKeyedCore(before,after,static x=>new SetKey<T>(x),path,inspect,
            diff,false,keyFormatter,customKeyFormatter,new SetKeyComparer<T>(ac),p,
            k=>Element.CreateSetIdentity(k.Value,customKeyFormatter,keyFormatter,p),inspectAfter)) yield return c;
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
        return InspectKeyed(values,key,inspect,GroupKind.KeyedSequence,keyFormatter,customKeyFormatter);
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
            yield return new Modified(path,InspectKeyedSequence(before,key,inspect,keyFormatter,customKeyFormatter),
                InspectKeyedSequence(after,key,inspect,keyFormatter,customKeyFormatter));
            yield break;
        }
        foreach(var change in DiffKeyed(before,after,key,path,inspect,diff,true,keyFormatter,customKeyFormatter))yield return change;
    }

    // Options specify a separate typed identity policy. Preserve the existing
    // allocation-minimal default generator entrypoints above.
    internal static Group InspectConfiguredKeyedSequence<T,K>(IEnumerable<T> values,
        Func<T,K> key,Func<T,ValueTree> inspect,IEqualityComparer<K> comparer,string? policyId,Func<object?,CultureInfo,string?>? keyFormatter=null,
        Func<object?,CultureInfo,string?>? customKeyFormatter=null,IInspectionEquality? explicitPolicy=null) where K:notnull
    {
        RequireDefaultSequencePolicy(values);
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        return InspectKeyedCore(values,key,inspect,GroupKind.KeyedSequence,keyFormatter,customKeyFormatter,comparer,policy,explicitPolicy);
    }

    internal static IEnumerable<Change> DiffConfiguredKeyedSequence<T,K>(IEnumerable<T> before,IEnumerable<T> after,
        Func<T,K> key,ValueStack<PathSegment> path,Func<T,ValueTree> inspect,
        Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        IEqualityComparer<K> comparer,string? policyId,Func<T,ValueTree>? inspectAfter=null,
        Func<object?,CultureInfo,string?>? keyFormatter=null,Func<object?,CultureInfo,string?>? customKeyFormatter=null) where K:notnull
    {
        if(ReferenceEquals(before,after))yield break;
        RequireDefaultSequencePolicy(before);
        RequireDefaultSequencePolicy(after);
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        foreach(var change in DiffKeyedCore(before,after,key,path,inspect,diff,true,keyFormatter,customKeyFormatter,comparer,policy,inspectAfter:inspectAfter))
            yield return change;
    }

    // These types require dedicated traversal semantics. An erased multimap is
    // rejected by MapPolicy; a statically recognized one is handled explicitly.
    public static Group InspectMultiMap<K,V>(IValueMultiMap<K,V> map,
        Func<IValueSet<V>,ValueTree> inspect,Func<object?,CultureInfo,string?>? keyFormatter,
        Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
        => InspectKeyedCore(map,x=>x.Key,x=>inspect(x.Value),GroupKind.Map,keyFormatter,customKeyFormatter,
            map.KeyComparer,InspectionIdentity.Create(map.KeyComparer),InspectionIdentity.Create(map.ValueComparer));

    public static IEnumerable<Change> DiffMultiMap<K,V>(IValueMultiMap<K,V> before,IValueMultiMap<K,V> after,
        ValueStack<PathSegment> path,Func<IValueSet<V>,ValueTree> inspect,
        Func<IValueSet<V>,IValueSet<V>,ValueStack<PathSegment>,IEnumerable<Change>> diff,
        Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,Func<IValueSet<V>,ValueTree>? inspectAfter=null) where K:notnull
    {
        if (ReferenceEquals(before,after)) yield break;
        inspectAfter??=inspect;
        if (!SameComparer(before.KeyComparer,after.KeyComparer)||!SameComparer(before.ValueComparer,after.ValueComparer))
        {
            yield return new Modified(path,InspectMultiMap(before,inspect,keyFormatter,customKeyFormatter),
                InspectMultiMap(after,inspectAfter,keyFormatter,customKeyFormatter));
            yield break;
        }
        foreach(var c in DiffKeyedCore(before,after,x=>x.Key,path,x=>inspect(x.Value),(a,b,p)=>diff(a.Value,b.Value,p),
            false,keyFormatter,customKeyFormatter,after.KeyComparer,InspectionIdentity.Create(after.KeyComparer),inspectAfter:x=>inspectAfter(x.Value))) yield return c;
    }

    // Priority queues are compared in dequeue order. Index is positional; ties
    // are FIFO and duplicate entries are legal. No move detection is implied.
    private static readonly Member QueueElement = new("Element");
    private static readonly Member QueuePriority = new("Priority");

    public static Group InspectPriorityQueue<E,P>(IValuePriorityQueue<E,P> queue,
        Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        bool scalarElement,bool scalarPriority) where P:notnull
        => InspectPriorityQueue(queue,inspectElement,inspectPriority,scalarElement,scalarPriority,null,null);

    internal static Group InspectPriorityQueue<E,P>(IValuePriorityQueue<E,P> queue,
        Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        bool scalarElement,bool scalarPriority,IInspectionEquality? elementPolicy,IInspectionEquality? priorityPolicy) where P:notnull
    {
        var ep=InspectionIdentity.Create(EffectiveValueComparer(queue.ElementComparer,scalarElement));
        var pp=InspectionIdentity.Create(EffectiveValueComparer(queue.PriorityComparer,scalarPriority));
        ValueTree Inspect((E Element,P Priority) item)=>new Group(GroupKind.Object,[
            new NamedValue(QueueElement,PolicyValue(item.Element,inspectElement,scalarElement,ep)),
            new NamedValue(QueuePriority,PolicyValue(item.Priority,inspectPriority,scalarPriority,pp))]);
        var items=ImmutableArray.CreateBuilder<NamedValue>(queue.Count);
        int i=0;
        foreach(var entry in queue)items.Add(new(new Index(i++),Inspect(entry)));
        return new(GroupKind.Sequence,(items.Count==items.Capacity?items.MoveToImmutable():items.ToImmutable()).ToValueArray(),
            priorityPolicy??pp,elementPolicy??ep,queue.OrderingComparer);
    }

    public static IEnumerable<Change> DiffPriorityQueue<E,P>(IValuePriorityQueue<E,P> before,IValuePriorityQueue<E,P> after,
        ValueStack<PathSegment> path,Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        Func<E,E,ValueStack<PathSegment>,IEnumerable<Change>> diffElement,
        Func<P,P,ValueStack<PathSegment>,IEnumerable<Change>> diffPriority,
        bool scalarElement,bool scalarPriority,Func<E,ValueTree>? inspectElementAfter=null,
        Func<P,ValueTree>? inspectPriorityAfter=null) where P:notnull
        => DiffPriorityQueue(before,after,path,inspectElement,inspectPriority,diffElement,diffPriority,scalarElement,scalarPriority,inspectElementAfter,inspectPriorityAfter,null,null);

    internal static IEnumerable<Change> DiffPriorityQueue<E,P>(IValuePriorityQueue<E,P> before,IValuePriorityQueue<E,P> after,
        ValueStack<PathSegment> path,Func<E,ValueTree> inspectElement,Func<P,ValueTree> inspectPriority,
        Func<E,E,ValueStack<PathSegment>,IEnumerable<Change>> diffElement,Func<P,P,ValueStack<PathSegment>,IEnumerable<Change>> diffPriority,
        bool scalarElement,bool scalarPriority,Func<E,ValueTree>? inspectElementAfter,Func<P,ValueTree>? inspectPriorityAfter,
        IInspectionEquality? elementPolicy,IInspectionEquality? priorityPolicy) where P:notnull
    {
        if(ReferenceEquals(before,after))yield break;
        inspectElementAfter??=inspectElement;
        inspectPriorityAfter??=inspectPriority;
        if(!ReferenceEquals(before.OrderingComparer,after.OrderingComparer)||
            !SameComparer(EffectiveValueComparer(before.PriorityComparer,scalarPriority),EffectiveValueComparer(after.PriorityComparer,scalarPriority))||
            !SameComparer(EffectiveValueComparer(before.ElementComparer,scalarElement),EffectiveValueComparer(after.ElementComparer,scalarElement)))
        {
            yield return new Modified(path,
                InspectPriorityQueue(before,inspectElement,inspectPriority,scalarElement,scalarPriority,elementPolicy,priorityPolicy),
                InspectPriorityQueue(after,inspectElementAfter,inspectPriorityAfter,scalarElement,scalarPriority,elementPolicy,priorityPolicy));
            yield break;
        }
        var ep=InspectionIdentity.Create(EffectiveValueComparer(after.ElementComparer,scalarElement));
        var pp=InspectionIdentity.Create(EffectiveValueComparer(after.PriorityComparer,scalarPriority));
        ValueTree Element(E v)=>PolicyValue(v,inspectElement,scalarElement,ep);
        ValueTree Priority(P v)=>PolicyValue(v,inspectPriority,scalarPriority,pp);
        ValueTree ElementAfter(E v)=>PolicyValue(v,inspectElementAfter,scalarElement,ep);
        ValueTree PriorityAfter(P v)=>PolicyValue(v,inspectPriorityAfter,scalarPriority,pp);
        ValueTree InspectAfter((E Element,P Priority) item)=>new Group(GroupKind.Object,[
            new NamedValue(QueueElement,ElementAfter(item.Element)),new NamedValue(QueuePriority,PriorityAfter(item.Priority))]);
        ValueTree Inspect((E Element,P Priority) item)=>new Group(GroupKind.Object,[
            new NamedValue(QueueElement,Element(item.Element)),new NamedValue(QueuePriority,Priority(item.Priority))]);
        IEnumerable<Change> Diff((E Element,P Priority) a,(E Element,P Priority) b,ValueStack<PathSegment> p)
        {
            foreach(var c in ep is null?diffElement(a.Element,b.Element,p.Push(QueueElement)):
                DiffPolicyValue(a.Element,b.Element,p.Push(QueueElement),Element,after.ElementComparer,ElementAfter))yield return c;
            foreach(var c in pp is null?diffPriority(a.Priority,b.Priority,p.Push(QueuePriority)):
                DiffPolicyValue(a.Priority,b.Priority,p.Push(QueuePriority),Priority,after.PriorityComparer,PriorityAfter))yield return c;
        }
        foreach(var c in DiffSequence(before,after,path,Inspect,Diff,InspectAfter))yield return c;
    }
}
