using System.Collections.Immutable;
using System.Globalization;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Delta = StructuralInspection.Change;
using Path = StructuralInspection.InspectionPath;

namespace StructuralInspection;

public static partial class InspectionRuntime
{
    private static Node ApplyScalarPolicy(Node node, IInspectionEquality? policy)
        => policy is null ? node : node is Node.Scalar scalar
            ? new Node.Scalar(scalar.Segment, scalar.Value, policy, scalar.Formatter, scalar.StandardFormatter)
            : throw new InvalidOperationException("Scalar policy requires a scalar node.");

    internal static Node.Group InspectSequenceV3<T>(BclCollectionPolicies policies, IReadOnlyCollection<T> values, Segment segment, Type declaredType,
        Func<T,Segment,Node> inspect, bool nativeScalar, IInspectionEquality? explicitPolicy,
        bool deferChildren=false, Func<T,T,bool?>? scalarEquals=null,object? scalarPlan=null)
    {
        var kind = policies.SequenceKind(values);
        var policy = InspectionIdentity.Create(EffectiveValueComparer(policies.SequencePolicy(values), nativeScalar));
        if(deferChildren && kind==GroupKind.Sequence)
        {
            // Non-indexable sources are enumerated once, not retained as
            // a suspended iterator. The payload getters still remain lazy.
            var indexed=values as IReadOnlyList<T> ?? values.ToArray();
            if(scalarEquals is not null && scalarPlan is not null)
            {
                var comparer=EffectiveValueComparer(policies.SequencePolicy(values),nativeScalar);
                Func<T,T,bool?> equal=nativeScalar ? (x,y)=>PolicyEquals(x,y,comparer) : scalarEquals;
                var typed=new TypedScalarSequence<T>(indexed,scalarPlan,equal,
                    (value,i)=>ApplyScalarPolicy(inspect(value,new Segment.Index(i)),policy));
                return Node.Group.DeferredSequence(segment,indexed.Count,typed.Node,declaredType,
                    policy??explicitPolicy,typed);
            }
            return Node.Group.DeferredSequence(segment,indexed.Count,
                i=>ApplyScalarPolicy(inspect(indexed[i],new Segment.Index(i)),policy),
                declaredType,policy??explicitPolicy);
        }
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
            foreach (var row in ScalarSequenceKernel.Compare(before, after, ac))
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
        IInspectionEquality keyPolicy, IInspectionEquality? valuePolicy,
        bool deferChildren=false) where K:notnull
    {
        if(deferChildren)
        {
            var payloads=new List<T>();
            var keys=ImmutableArray.CreateBuilder<Segment.Key>();
            foreach(var value in values)
            {
                keys.Add(identity(key(value)));
                payloads.Add(value);
            }
            var identities=keys.ToImmutable();
            return Node.Group.DeferredKeyed(segment,kind,identities,keyPolicy,
                i=>inspect(payloads[i],identities[i]),declaredType,valuePolicy);
        }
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
        var b = KeyedIndex<K,T>.Create(before, key, comparer);
        var a = KeyedIndex<K,T>.Create(after, key, comparer);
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
        IInspectionEquality? valuePolicy,bool deferChildren=false) where K:notnull
    {
        policies.RequireDefaultSequencePolicy(values);
        var policy = InspectionIdentity.CreateTyped(comparer, policyId);
        return InspectKeyedV3(values, segment, declaredType, GroupKind.KeyedSequence, key,
            k => KeyV3(k, policy, formatter, standard), inspect, policy, valuePolicy,deferChildren);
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
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter,
        bool deferChildren=false) where K:notnull
    {
        var (key, value, ordered) = policies.MapPolicy(map);
        var kp = InspectionIdentity.CreateTyped(key);
        var vp = InspectionIdentity.Create(EffectiveValueComparer(value, nativeScalar));
        return InspectKeyedV3(map, segment, declaredType, ordered ? GroupKind.KeyedSequence : GroupKind.Map,
            x => x.Key, k => KeyV3(k, kp, formatter, standard),
            (x,s) => ApplyScalarPolicy(inspect(x.Value,s),vp), kp, explicitPolicy ?? vp,deferChildren);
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
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter,
        bool deferChildren=false)
    {
        var comparer = policies.SetPolicy(values);
        var policy = InspectionIdentity.CreateTyped(comparer);
        return InspectKeyedV3(values,segment,declaredType,GroupKind.Set,x=>new SetKey<T>(x),
            k=>new Segment.Key(k.Value,policy,formatter,standard),inspect,policy,explicitPolicy,deferChildren);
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

}
