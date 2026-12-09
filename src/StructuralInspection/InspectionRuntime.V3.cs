using System.Collections.Immutable;
using System.Globalization;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;
using Path = StructuralInspection.V3.InspectionPath;

namespace StructuralInspection;

public static partial class InspectionRuntime
{
    // Transitional producer entrypoints share the existing collection policy
    // resolver until the optional ValueCollections integration is separated.
    private static Node ApplyScalarPolicy(Node node, IInspectionEquality? policy)
        => policy is null ? node : node is Node.Scalar scalar
            ? new Node.Scalar(scalar.Segment, scalar.Value, policy, scalar.Formatter, scalar.StandardFormatter)
            : throw new InvalidOperationException("Scalar policy requires a scalar node.");

    internal static Node.Group InspectSequenceV3<T>(BclCollectionPolicies policies, IReadOnlyCollection<T> values, Segment segment, Type declaredType,
        Func<T,Segment,Node> inspect, bool nativeScalar, IInspectionEquality? explicitPolicy)
    {
        var kind = policies.SequenceKind(values);
        var policy = InspectionIdentity.Create(EffectiveValueComparer(policies.SequencePolicy(values), nativeScalar));
        var children = ImmutableArray.CreateBuilder<Node>(values.Count);
        foreach (var value in values)
            children.Add(ApplyScalarPolicy(inspect(value, new Segment.Index(children.Count)), policy));
        return new(segment, kind,
            children.Count == children.Capacity ? children.MoveToImmutable() : children.ToImmutable(),
            valuePolicy: policy ?? explicitPolicy, declaredType: declaredType);
    }

    internal static IEnumerable<Delta> DiffSequenceV3<T>(BclCollectionPolicies policies, IReadOnlyCollection<T> before, IReadOnlyCollection<T> after,
        Path path, Type declaredType, Func<T,Segment,Node> inspectBefore, Func<T,Segment,Node> inspectAfter,
        Func<T,T,Path,IEnumerable<Delta>> diff, bool nativeScalar, IInspectionEquality? explicitPolicy)
    {
        if (ReferenceEquals(before, after)) yield break;
        var bk = policies.SequenceKind(before);
        var ak = policies.SequenceKind(after);
        var bc = EffectiveValueComparer(policies.SequencePolicy(before), nativeScalar);
        var ac = EffectiveValueComparer(policies.SequencePolicy(after), nativeScalar);
        if (bk != ak || !SameComparer(bc, ac))
        {
            var segment = path.LastSegment ?? Segment.Root.Instance;
            yield return new Delta.Modified(path,
                InspectSequenceV3(policies,before, segment, declaredType, inspectBefore, nativeScalar, explicitPolicy),
                InspectSequenceV3(policies,after, segment, declaredType, inspectAfter, nativeScalar, explicitPolicy));
            yield break;
        }

        if (nativeScalar)
        {
            var bp = InspectionIdentity.Create(bc);
            var ap = InspectionIdentity.Create(ac);
            foreach (var row in V3.ScalarSequenceKernel.Compare(before, after, ac))
            {
                var segment = new Segment.Index(row.Index);
                var child = path.Append(segment);
                if (!row.HasBefore)
                    yield return new Delta.Added(child, ApplyScalarPolicy(inspectAfter(row.After, segment), ap));
                else if (!row.HasAfter)
                    yield return new Delta.Removed(child, ApplyScalarPolicy(inspectBefore(row.Before, segment), bp));
                else
                    yield return new Delta.Modified(child,
                        ApplyScalarPolicy(inspectBefore(row.Before, segment), bp),
                        ApplyScalarPolicy(inspectAfter(row.After, segment), ap));
            }
            yield break;
        }

        using var b = before.GetEnumerator();
        using var a = after.GetEnumerator();
        int i = 0;
        while (true)
        {
            bool hasB = b.MoveNext(), hasA = a.MoveNext();
            if (!hasB && !hasA) yield break;
            var segment = new Segment.Index(i++);
            if (!hasB) yield return new Delta.Added(path.Append(segment), inspectAfter(a.Current, segment));
            else if (!hasA) yield return new Delta.Removed(path.Append(segment), inspectBefore(b.Current, segment));
            else
            {
                var old = b.Current;
                var current = a.Current;
                if (typeof(T).IsValueType || !ReferenceEquals(old, current))
                    foreach (var change in diff(old, current, path.Append(segment))) yield return change;
            }
        }
    }

    private static Node.Group InspectKeyedV3<T,K>(IEnumerable<T> values, Segment segment, Type declaredType,
        GroupKind kind, Func<T,K> key, Func<K,Segment.Key> identity, Func<T,Segment,Node> inspect,
        IInspectionEquality keyPolicy, IInspectionEquality? valuePolicy) where K:notnull
    {
        int capacity = values.TryGetNonEnumeratedCount(out int count) ? count : 0;
        var children = ImmutableArray.CreateBuilder<Node>(capacity);
        foreach (var value in values)
            children.Add(inspect(value, identity(key(value))));
        // Group validates unique identities and matching key policy.
        return new(segment, kind, children.Count == children.Capacity ? children.MoveToImmutable() : children.ToImmutable(),
            keyPolicy, valuePolicy, declaredType: declaredType);
    }

    private static IEnumerable<Delta> DiffKeyedV3<T,K>(IEnumerable<T> before, IEnumerable<T> after,
        Func<T,K> key, IEqualityComparer<K> comparer, Func<K,Segment.Key> beforeIdentity,
        Func<K,Segment.Key> afterIdentity, Path path, bool ordered,
        Func<T,Segment,Node> inspectBefore, Func<T,Segment,Node> inspectAfter,
        Func<T,T,Path,IEnumerable<Delta>> diff) where K:notnull
    {
        if (ReferenceEquals(before, after)) yield break;
        var b = V3.KeyedIndex<K,T>.Create(before, key, comparer);
        var a = V3.KeyedIndex<K,T>.Create(after, key, comparer);
        foreach (var row in b.MatchWith(a))
        {
            if (row.After is not { } current)
            {
                var old = row.Before!.Value;
                var segment = beforeIdentity(old.Key);
                yield return new Delta.Removed(path.Append(segment), inspectBefore(old.Value, segment), ordered ? old.Position : null);
            }
            else if (row.Before is not { } old)
            {
                var segment = afterIdentity(current.Key);
                yield return new Delta.Added(path.Append(segment), inspectAfter(current.Value, segment), ordered ? current.Position : null);
            }
            else if (typeof(T).IsValueType || !ReferenceEquals(old.Value, current.Value))
            {
                var segment = afterIdentity(current.Key);
                var child = path.Append(segment);
                foreach (var change in diff(old.Value, current.Value, child))
                {
                    // For a change at the matched element itself, preserve the
                    // actual before key on its payload rather than the after spelling.
                    if (change is Delta.Modified modified && modified.Path.Equals(child))
                        yield return new Delta.Modified(child,
                            modified.Before.WithEquivalentSegment(beforeIdentity(old.Key)), modified.After);
                    else yield return change;
                }
            }
        }
        if (ordered && b.HasRelativeReorder(a))
            yield return new Delta.Reordered(path, b.SurvivingKeys(a).Select(beforeIdentity).ToImmutableArray(),
                a.SurvivingKeys(b).Select(afterIdentity).ToImmutableArray());
    }

    private static Segment.Key KeyV3<K>(K key, IInspectionEquality policy,
        Func<object?,CultureInfo,string?>? formatter, Func<object?,CultureInfo,string?>? standard) where K:notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        return new(key, policy, formatter, standard);
    }

    internal static Node.Group InspectConfiguredKeyedSequenceV3<T,K>(BclCollectionPolicies policies, IEnumerable<T> values, Segment segment, Type declaredType,
        Func<T,K> key, IEqualityComparer<K> comparer, string? policyId, Func<T,Segment,Node> inspect,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter,
        IInspectionEquality? valuePolicy) where K:notnull
    {
        policies.RequireDefaultSequencePolicy(values);
        var policy = InspectionIdentity.CreateTyped(comparer, policyId);
        return InspectKeyedV3(values, segment, declaredType, GroupKind.KeyedSequence, key,
            k => KeyV3(k, policy, formatter, standard), inspect, policy, valuePolicy);
    }

    internal static IEnumerable<Delta> DiffConfiguredKeyedSequenceV3<T,K>(BclCollectionPolicies policies, IEnumerable<T> before, IEnumerable<T> after,
        Path path, Func<T,K> key, IEqualityComparer<K> comparer, string? policyId,
        Func<T,Segment,Node> inspectBefore, Func<T,Segment,Node> inspectAfter, Func<T,T,Path,IEnumerable<Delta>> diff,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter) where K:notnull
    {
        if (ReferenceEquals(before, after)) yield break;
        policies.RequireDefaultSequencePolicy(before);
        policies.RequireDefaultSequencePolicy(after);
        var policy = InspectionIdentity.CreateTyped(comparer, policyId);
        Segment.Key Identity(K k) => KeyV3(k, policy, formatter, standard);
        foreach (var change in DiffKeyedV3(before, after, key, comparer, Identity, Identity, path, true,
            inspectBefore, inspectAfter, diff)) yield return change;
    }

    internal static Node.Group InspectMapV3<K,V>(BclCollectionPolicies policies, IReadOnlyDictionary<K,V> map, Segment segment, Type declaredType,
        Func<V,Segment,Node> inspect, bool nativeScalar, IInspectionEquality? explicitPolicy,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter) where K:notnull
    {
        var (key, value, ordered) = policies.MapPolicy(map);
        var kp = InspectionIdentity.CreateTyped(key);
        var vp = InspectionIdentity.Create(EffectiveValueComparer(value, nativeScalar));
        return InspectKeyedV3(map, segment, declaredType, ordered ? GroupKind.KeyedSequence : GroupKind.Map,
            x => x.Key, k => KeyV3(k, kp, formatter, standard),
            (x,s) => ApplyScalarPolicy(inspect(x.Value,s),vp), kp, explicitPolicy ?? vp);
    }

    internal static IEnumerable<Delta> DiffMapV3<K,V>(BclCollectionPolicies policies, IReadOnlyDictionary<K,V> before, IReadOnlyDictionary<K,V> after,
        Path path, Type declaredType, Func<V,Segment,Node> inspectBefore, Func<V,Segment,Node> inspectAfter,
        Func<V,V,Path,IEnumerable<Delta>> diff, bool nativeScalar, IInspectionEquality? explicitPolicy,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter) where K:notnull
    {
        if (ReferenceEquals(before, after)) yield break;
        var (bk,bv,bo) = policies.MapPolicy(before);
        var (ak,av,ao) = policies.MapPolicy(after);
        bv = EffectiveValueComparer(bv,nativeScalar);
        av = EffectiveValueComparer(av,nativeScalar);
        if (bo != ao || !SameComparer(bk,ak) || !SameComparer(bv,av))
        {
            var segment = path.LastSegment ?? Segment.Root.Instance;
            yield return new Delta.Modified(path,
                InspectMapV3(policies,before,segment,declaredType,inspectBefore,nativeScalar,explicitPolicy,standard,formatter),
                InspectMapV3(policies,after,segment,declaredType,inspectAfter,nativeScalar,explicitPolicy,standard,formatter));
            yield break;
        }
        var bkp = InspectionIdentity.CreateTyped(bk);
        var akp = InspectionIdentity.CreateTyped(ak);
        var bvp = InspectionIdentity.Create(bv);
        var avp = InspectionIdentity.Create(av);
        Node Before(V v,Segment s) => ApplyScalarPolicy(inspectBefore(v,s),bvp);
        Node After(V v,Segment s) => ApplyScalarPolicy(inspectAfter(v,s),avp);
        IEnumerable<Delta> Diff(KeyValuePair<K,V> b, KeyValuePair<K,V> a, Path p)
        {
            if (!nativeScalar)
            {
                foreach (var change in diff(b.Value,a.Value,p)) yield return change;
            }
            else if (!PolicyEquals(b.Value,a.Value,av))
                yield return new Delta.Modified(p, Before(b.Value,p.LastSegment!), After(a.Value,p.LastSegment!));
        }
        foreach (var change in DiffKeyedV3(before,after,x=>x.Key,ak,
            k=>KeyV3(k,bkp,formatter,standard),k=>KeyV3(k,akp,formatter,standard),path,ao,
            (x,s)=>Before(x.Value,s),(x,s)=>After(x.Value,s),Diff)) yield return change;
    }

    internal static Node.Group InspectSetV3<T>(BclCollectionPolicies policies, IReadOnlySet<T> values, Segment segment, Type declaredType,
        Func<T,Segment,Node> inspect, IInspectionEquality? explicitPolicy,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter)
    {
        var comparer = policies.SetPolicy(values);
        var policy = InspectionIdentity.CreateTyped(comparer);
        return InspectKeyedV3(values,segment,declaredType,GroupKind.Set,x=>new SetKey<T>(x),
            k=>new Segment.Key(k.Value,policy,formatter,standard),inspect,policy,explicitPolicy);
    }

    internal static IEnumerable<Delta> DiffSetV3<T>(BclCollectionPolicies policies, IReadOnlySet<T> before, IReadOnlySet<T> after, Path path,
        Type declaredType, Func<T,Segment,Node> inspectBefore, Func<T,Segment,Node> inspectAfter,
        Func<T,T,Path,IEnumerable<Delta>> diff, IInspectionEquality? explicitPolicy,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter)
    {
        if (ReferenceEquals(before,after)) yield break;
        var bc = policies.SetPolicy(before);
        var ac = policies.SetPolicy(after);
        if (!SameComparer(bc,ac))
        {
            var segment = path.LastSegment ?? Segment.Root.Instance;
            yield return new Delta.Modified(path,InspectSetV3(policies,before,segment,declaredType,inspectBefore,explicitPolicy,standard,formatter),
                InspectSetV3(policies,after,segment,declaredType,inspectAfter,explicitPolicy,standard,formatter));
            yield break;
        }
        var bp = InspectionIdentity.CreateTyped(bc);
        var ap = InspectionIdentity.CreateTyped(ac);
        foreach (var change in DiffKeyedV3(before,after,x=>new SetKey<T>(x),new SetKeyComparer<T>(ac),
            k=>new Segment.Key(k.Value,bp,formatter,standard),k=>new Segment.Key(k.Value,ap,formatter,standard),
            path,false,inspectBefore,inspectAfter,diff)) yield return change;
    }

    internal static Node.Group InspectFlagsV3<T>(ulong bits, Func<ulong,T> fromBits,
        Func<object?,CultureInfo,string?>? formatter, Segment segment) where T:struct,Enum
    {
        var children = ImmutableArray.CreateBuilder<Node>();
        var policy = InspectionEquality<T>.Default;
        while (bits != 0)
        {
            var value = fromBits(TakeLowestBit(ref bits));
            children.Add(new Node.Scalar(new Segment.Key(value,policy,standardFormatter:formatter),
                value,policy,standardFormatter:formatter));
        }
        return new(segment,GroupKind.Set,children.ToImmutable(),policy,declaredType:typeof(T));
    }

    internal static IEnumerable<Delta> DiffFlagsV3<T>(ulong before, ulong after, Func<ulong,T> fromBits,
        Func<object?,CultureInfo,string?>? formatter, Path path) where T:struct,Enum
    {
        var policy = InspectionEquality<T>.Default;
        var removed = before & ~after;
        var added = after & ~before;
        while (removed != 0)
        {
            var value = fromBits(TakeLowestBit(ref removed));
            var segment = new Segment.Key(value,policy,standardFormatter:formatter);
            yield return new Delta.Removed(path.Append(segment),new Node.Scalar(segment,value,policy,standardFormatter:formatter));
        }
        while (added != 0)
        {
            var value = fromBits(TakeLowestBit(ref added));
            var segment = new Segment.Key(value,policy,standardFormatter:formatter);
            yield return new Delta.Added(path.Append(segment),new Node.Scalar(segment,value,policy,standardFormatter:formatter));
        }
    }

    internal static Node.Group InspectMultiMapV3<K,V,TSet>(MultiMapInput<K,V,TSet> map, Segment segment, Type declaredType,
        Func<TSet,Segment,Node> inspect, Func<object?,CultureInfo,string?>? standard,
        Func<object?,CultureInfo,string?>? formatter) where K:notnull
    {
        var kp = InspectionIdentity.CreateTyped(map.KeyComparer);
        return InspectKeyedV3(map.Entries,segment,declaredType,GroupKind.Map,x=>x.Key,
            k=>KeyV3(k,kp,formatter,standard),(x,s)=>inspect(x.Value,s),
            kp,InspectionIdentity.Create(map.ValueComparer));
    }

    internal static IEnumerable<Delta> DiffMultiMapV3<K,V,TSet>(MultiMapInput<K,V,TSet> before,MultiMapInput<K,V,TSet> after,
        Path path,Type declaredType,Func<TSet,Segment,Node> inspectBefore,Func<TSet,Segment,Node> inspectAfter,
        Func<TSet,TSet,Path,IEnumerable<Delta>> diff,
        Func<object?,CultureInfo,string?>? standard,Func<object?,CultureInfo,string?>? formatter) where K:notnull
    {
        if (ReferenceEquals(before.Entries,after.Entries)) yield break;
        if (!SameComparer(before.KeyComparer,after.KeyComparer) || !SameComparer(before.ValueComparer,after.ValueComparer))
        {
            var segment=path.LastSegment ?? Segment.Root.Instance;
            yield return new Delta.Modified(path,InspectMultiMapV3(before,segment,declaredType,inspectBefore,standard,formatter),
                InspectMultiMapV3(after,segment,declaredType,inspectAfter,standard,formatter));
            yield break;
        }
        var bp=InspectionIdentity.CreateTyped(before.KeyComparer);
        var ap=InspectionIdentity.CreateTyped(after.KeyComparer);
        foreach(var change in DiffKeyedV3(before.Entries,after.Entries,x=>x.Key,after.KeyComparer,
            k=>KeyV3(k,bp,formatter,standard),k=>KeyV3(k,ap,formatter,standard),path,false,
            (x,s)=>inspectBefore(x.Value,s),(x,s)=>inspectAfter(x.Value,s),(b,a,p)=>diff(b.Value,a.Value,p)))
            yield return change;
    }

    private static readonly Segment.Member QueueElementV3 = new("Element");
    private static readonly Segment.Member QueuePriorityV3 = new("Priority");

    private static Node.Group QueueEntryV3<E,P>((E Element,P Priority) entry,Segment segment,
        Func<E,Segment,Node> element,Func<P,Segment,Node> priority,
        IInspectionEquality? ep,IInspectionEquality? pp)
        => new(segment,GroupKind.Object,[
            ApplyScalarPolicy(element(entry.Element,QueueElementV3),ep),
            ApplyScalarPolicy(priority(entry.Priority,QueuePriorityV3),pp)]);

    internal static Node.Group InspectPriorityQueueV3<E,P>(PriorityInput<E,P> queue,Segment segment,Type declaredType,
        Func<E,Segment,Node> element,Func<P,Segment,Node> priority,bool scalarElement,bool scalarPriority,
        IInspectionEquality? elementPolicy,IInspectionEquality? priorityPolicy) where P:notnull
    {
        var ep=InspectionIdentity.Create(EffectiveValueComparer(queue.ElementComparer,scalarElement));
        var pp=InspectionIdentity.Create(EffectiveValueComparer(queue.PriorityComparer,scalarPriority));
        var children=ImmutableArray.CreateBuilder<Node>(queue.Count);
        foreach(var entry in queue.Entries)
            children.Add(QueueEntryV3(entry,new Segment.Index(children.Count),element,priority,ep,pp));
        return new(segment,GroupKind.Sequence,children.Count==children.Capacity?children.MoveToImmutable():children.ToImmutable(),
            priorityPolicy??pp??InspectionEquality<P>.Default,elementPolicy??ep,queue.OrderingComparer,declaredType);
    }

    internal static IEnumerable<Delta> DiffPriorityQueueV3<E,P>(PriorityInput<E,P> before,PriorityInput<E,P> after,
        Path path,Type declaredType,Func<E,Segment,Node> elementBefore,Func<P,Segment,Node> priorityBefore,
        Func<E,Segment,Node> elementAfter,Func<P,Segment,Node> priorityAfter,
        Func<E,E,Path,IEnumerable<Delta>> diffElement,Func<P,P,Path,IEnumerable<Delta>> diffPriority,
        bool scalarElement,bool scalarPriority,IInspectionEquality? elementPolicy,IInspectionEquality? priorityPolicy) where P:notnull
    {
        if(ReferenceEquals(before.Entries,after.Entries)) yield break;
        var bec=EffectiveValueComparer(before.ElementComparer,scalarElement);
        var aec=EffectiveValueComparer(after.ElementComparer,scalarElement);
        var bpc=EffectiveValueComparer(before.PriorityComparer,scalarPriority);
        var apc=EffectiveValueComparer(after.PriorityComparer,scalarPriority);
        if(!ReferenceEquals(before.OrderingComparer,after.OrderingComparer)||!SameComparer(bec,aec)||!SameComparer(bpc,apc))
        {
            var segment=path.LastSegment??Segment.Root.Instance;
            yield return new Delta.Modified(path,InspectPriorityQueueV3(before,segment,declaredType,elementBefore,priorityBefore,
                scalarElement,scalarPriority,elementPolicy,priorityPolicy),InspectPriorityQueueV3(after,segment,declaredType,
                elementAfter,priorityAfter,scalarElement,scalarPriority,elementPolicy,priorityPolicy));
            yield break;
        }
        var bep=InspectionIdentity.Create(bec);
        var aep=InspectionIdentity.Create(aec);
        var bpp=InspectionIdentity.Create(bpc);
        var app=InspectionIdentity.Create(apc);
        using var b=before.Entries.GetEnumerator();
        using var a=after.Entries.GetEnumerator();
        int i=0;
        while(true)
        {
            bool hb=b.MoveNext(),ha=a.MoveNext();
            if(!hb&&!ha) yield break;
            var segment=new Segment.Index(i++);
            var child=path.Append(segment);
            if(!hb) yield return new Delta.Added(child,QueueEntryV3(a.Current,segment,elementAfter,priorityAfter,aep,app));
            else if(!ha) yield return new Delta.Removed(child,QueueEntryV3(b.Current,segment,elementBefore,priorityBefore,bep,bpp));
            else
            {
                var old=b.Current;
                var current=a.Current;
                foreach(var change in CompareQueueField(old.Element,current.Element,child.Append(QueueElementV3),
                    elementBefore,elementAfter,diffElement,aec,bep,aep,scalarElement)) yield return change;
                foreach(var change in CompareQueueField(old.Priority,current.Priority,child.Append(QueuePriorityV3),
                    priorityBefore,priorityAfter,diffPriority,apc,bpp,app,scalarPriority)) yield return change;
            }
        }
    }

    private static IEnumerable<Delta> CompareQueueField<T>(T before,T after,Path path,
        Func<T,Segment,Node> inspectBefore,Func<T,Segment,Node> inspectAfter,Func<T,T,Path,IEnumerable<Delta>> diff,
        IEqualityComparer<T> comparer,IInspectionEquality? bp,IInspectionEquality? ap,bool nativeScalar)
    {
        if(!nativeScalar)
        {
            foreach(var change in diff(before,after,path)) yield return change;
        }
        else if(!PolicyEquals(before,after,comparer))
            yield return new Delta.Modified(path,ApplyScalarPolicy(inspectBefore(before,path.LastSegment!),bp),
                ApplyScalarPolicy(inspectAfter(after,path.LastSegment!),ap));
    }
}
