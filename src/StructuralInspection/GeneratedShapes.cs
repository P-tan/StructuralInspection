using System.ComponentModel;
using System.Globalization;
using ValueCollections;

namespace StructuralInspection;

/// <summary>Typed shape factories used by generated descriptors.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedShapes
{
    private static GeneratedPlan<C> Collection<C>(
        Func<C,TraversalState,ValueTree> inspect,
        Func<C,C,ValueStack<PathSegment>,TraversalState,TraversalState,IEnumerable<Change>> diff,
        Func<C,TraversalState,V3.PathSegment,V3.InspectionNode>? inspectV3 = null,
        Func<C,C,V3.InspectionPath,TraversalState,TraversalState,IEnumerable<V3.Change>>? diffV3 = null)
    {
        bool track=!typeof(C).IsValueType;
        ValueTree Inspect(C value,TraversalState state)
        {
            if(value is null)return Scalar.Create(value);
            state.Enter(value,track);
            try{return inspect(value,state);}
            finally{state.Exit(value,track);}
        }
        IEnumerable<Change> Diff(C a,C b,ValueStack<PathSegment> path,TraversalState bs,TraversalState as_)
        {
            if(track&&ReferenceEquals(a,b))yield break;
            if(a is null||b is null)
            {
                if(a is not null||b is not null)yield return new Modified(path,Inspect(a,bs),Inspect(b,as_));
                yield break;
            }
            bs.Enter(a,track);
            try
            {
                as_.Enter(b,track);
                try
                {
                    foreach(var change in diff(a,b,path,bs,as_))yield return change;
                }
                finally{as_.Exit(b,track);}
            }
            finally{bs.Exit(a,track);}
        }
        V3.InspectionNode InspectNode(C value, TraversalState state, V3.PathSegment segment)
        {
            if (value is null) return V3.InspectionNode.Scalar.Create(segment, value);
            state.Enter(value, track);
            try { return inspectV3!(value, state, segment); }
            finally { state.Exit(value, track); }
        }
        IEnumerable<V3.Change> DiffNodes(C a, C b, V3.InspectionPath path, TraversalState bs, TraversalState as_)
        {
            if (track && ReferenceEquals(a, b)) yield break;
            if (a is null || b is null)
            {
                if (a is not null || b is not null)
                {
                    var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
                    yield return new V3.Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                }
                yield break;
            }
            bs.Enter(a, track);
            try
            {
                as_.Enter(b, track);
                try { foreach (var change in diffV3!(a, b, path, bs, as_)) yield return change; }
                finally { as_.Exit(b, track); }
            }
            finally { bs.Exit(a, track); }
        }
        return new(Inspect,Diff,V3Inspect: inspectV3 is null ? null : InspectNode,
            V3Diff: diffV3 is null ? null : DiffNodes);
    }

    public static GeneratedSchema<T> Flags<T>(Func<T,ValueTree> inspect,
        Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff) where T:struct,Enum
        => GeneratedSchema<T>.FromBinder((_,_)=>new((v,_)=>inspect(v),(a,b,p,_,_)=>diff(a,b,p)));

    public static GeneratedSchema<T> Flags<T>(Func<T,ValueTree> inspect,
        Func<T,T,ValueStack<PathSegment>,IEnumerable<Change>> diff,Func<T,ulong> bits,
        Func<ulong,T> fromBits,Func<object?,CultureInfo,string?>? formatter) where T:struct,Enum
        => GeneratedSchema<T>.FromBinder((_,_)=>new((v,_)=>inspect(v),(a,b,p,_,_)=>diff(a,b,p),
            V3Inspect:(v,_,s)=>InspectionRuntime.InspectFlagsV3(bits(v),fromBits,formatter,s),
            V3Diff:(a,b,p,_,_)=>InspectionRuntime.DiffFlagsV3(bits(a),bits(b),fromBits,formatter,p)));

    public static GeneratedSchema<T?> Nullable<T>(Func<GeneratedSchema<T>> schema) where T:struct
        => GeneratedSchema<T?>.FromBinder((context,address)=>
        {
            var plan=schema().Bind(context,default);
            ValueTree Inspect(T? v,TraversalState state)=>v.HasValue?plan.Inspect(v.Value,state):Scalar.Create(v);
            IEnumerable<Change> Diff(T? a,T? b,ValueStack<PathSegment> p,TraversalState bs,TraversalState as_)
            {
                if(a.HasValue&&b.HasValue)
                {
                    foreach(var c in plan.Diff(a.Value,b.Value,p,bs,as_))yield return c;
                }
                else if(a.HasValue!=b.HasValue)yield return new Modified(p,Inspect(a,bs),Inspect(b,as_));
            }
            V3.InspectionNode InspectNode(T? v, TraversalState state, V3.PathSegment segment)
                => v.HasValue ? plan.InspectNode(v.Value, state, segment) : V3.InspectionNode.Scalar.Create(segment, v);
            IEnumerable<V3.Change> DiffNodes(T? a, T? b, V3.InspectionPath path, TraversalState bs, TraversalState as_)
            {
                if (a.HasValue && b.HasValue)
                {
                    foreach (var change in plan.DiffNodes(a.Value, b.Value, path, bs, as_)) yield return change;
                }
                else if (a.HasValue != b.HasValue)
                {
                    var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
                    yield return new V3.Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                }
            }
            return new(Inspect,Diff,V3Inspect: InspectNode,V3Diff: DiffNodes);
        });

    private sealed class SequenceFactory<C,T>(Func<C,IReadOnlyCollection<T>> convert,GeneratedPlan<T> item,
        Type? declaredKeyType,Func<object?,CultureInfo,string?>? declaredKeyFormatter)
        : IKeyPlanFactory<T,GeneratedPlan<C>>
    {
        public GeneratedPlan<C> Positional()=>Collection<C>(
            (v,s)=>InspectionRuntime.InspectCollection(convert(v),x=>item.Inspect(x,s),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffCollection(convert(a),convert(b),p,
                x=>item.Inspect(x,bs),(x,y,q)=>item.Diff(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.UsesNativeScalarEquality,
                x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
            (v,s,segment)=>InspectionRuntime.InspectSequenceV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),
                (x,p)=>item.InspectNode(x,s,p),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSequenceV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy));
        public GeneratedPlan<C> Keyed<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? standardFormatter) where K:notnull
        {
            if(declaredKeyFormatter is not null&&declaredKeyType!=typeof(K))
                throw new InvalidOperationException("Collection key formatter requires the exact configured key domain.");
            return KeyedFormatted(key,comparer,policyId,standardFormatter,declaredKeyFormatter);
        }
        internal GeneratedPlan<C> KeyedFormatted<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter) where K:notnull
            =>Collection<C>(
                (v,s)=>InspectionRuntime.InspectConfiguredKeyedSequence(convert(v),key,x=>item.Inspect(x,s),comparer,policyId,keyFormatter,customKeyFormatter,item.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequence(convert(a),convert(b),key,p,
                    x=>item.Inspect(x,bs),(x,y,q)=>item.Diff(x,y,q,bs,as_),comparer,policyId,x=>item.Inspect(x,as_),keyFormatter,customKeyFormatter),
                (v,s,segment)=>InspectionRuntime.InspectConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,s,q),keyFormatter,customKeyFormatter,item.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),keyFormatter,customKeyFormatter));
    }

    public static GeneratedSchema<C> Sequence<C,T>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema)
        => SequenceCore(convert,schema,static factory=>factory.Positional());

    public static GeneratedSchema<C> KeyedSequence<C,T,K>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<T,K> key,
        Func<object?,CultureInfo,string?>? keyFormatter=null,
        Func<object?,CultureInfo,string?>? customKeyFormatter=null) where K:notnull
        =>SequenceCore(convert,schema,factory=>factory.KeyedFormatted(v=>
        {
            if(v is null)throw new ArgumentException("A keyed sequence element cannot be null.");
            return key(v);
        },EqualityComparer<K>.Default,null,keyFormatter,customKeyFormatter),typeof(K),customKeyFormatter);

    private static GeneratedSchema<C> SequenceCore<C,T>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<SequenceFactory<C,T>,GeneratedPlan<C>> defaultPlan,
        Type? declaredKeyType=null,Func<object?,CultureInfo,string?>? declaredKeyFormatter=null)
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var descriptor=schema();
            var item=descriptor.Bind(context,default);
            var factory=new SequenceFactory<C,T>(convert,item,declaredKeyType,declaredKeyFormatter);
            var rule=context.Rule(typeof(T),address,OptionAxis.Identity);
            return rule is null?defaultPlan(factory):
                rule is IKeyRule<T> typed?typed.Bind(descriptor.KeyAccessors(),factory):
                throw new InvalidOperationException("Sequence identity rule has an incompatible element domain.");
        });

    public static GeneratedSchema<C> Map<C,K,V>(Func<C,IReadOnlyDictionary<K,V>> convert,
        Func<GeneratedSchema<V>> schema,Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? customFormatter) where K:notnull
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var item=schema().Bind(context,default);
            return Collection<C>(
                (v,s)=>InspectionRuntime.InspectMap(convert(v),x=>item.Inspect(x,s),item.UsesNativeScalarEquality,formatter,customFormatter,item.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMap(convert(a),convert(b),p,
                    x=>item.Inspect(x,bs),(x,y,q)=>item.Diff(x,y,q,bs,as_),item.UsesNativeScalarEquality,
                    formatter,customFormatter,x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
                (v,s,segment)=>InspectionRuntime.InspectMapV3(ValueCollectionPolicies.Legacy,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s,q),
                    item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMapV3(ValueCollectionPolicies.Legacy,convert(a),convert(b),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,formatter,customFormatter));
        });

    public static GeneratedSchema<C> Set<C,T>(Func<C,IReadOnlySet<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? customFormatter)
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var item=schema().Bind(context,default);
            return Collection<C>(
                (v,s)=>InspectionRuntime.InspectSet(convert(v),x=>item.Inspect(x,s),false,formatter,customFormatter,item.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffSet(convert(a),convert(b),p,
                    x=>item.Inspect(x,bs),(x,y,q)=>item.Diff(x,y,q,bs,as_),false,
                    formatter,customFormatter,x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
                (v,s,segment)=>InspectionRuntime.InspectSetV3(ValueCollectionPolicies.Legacy,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s,q),
                    item.ExplicitScalarPolicy,formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffSetV3(ValueCollectionPolicies.Legacy,convert(a),convert(b),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.ExplicitScalarPolicy,formatter,customFormatter));
        });

    public static GeneratedSchema<C> MultiMap<C,K,V>(Func<C,IValueMultiMap<K,V>> convert,
        Func<GeneratedSchema<IValueSet<V>>> schema,Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? customFormatter) where K:notnull
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var item=schema().Bind(context,default);
            return Collection<C>(
                (v,s)=>InspectionRuntime.InspectMultiMap(convert(v),x=>item.Inspect(x,s),formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMultiMap(convert(a),convert(b),p,
                    x=>item.Inspect(x,bs),(x,y,q)=>item.Diff(x,y,q,bs,as_),formatter,customFormatter,
                    x=>item.Inspect(x,as_)),
                (v,s,segment)=>InspectionRuntime.InspectMultiMapV3(ValueCollectionInputs.View(convert(v)),segment,typeof(C),(x,q)=>item.InspectNode(x,s,q),formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMultiMapV3(ValueCollectionInputs.View(convert(a)),ValueCollectionInputs.View(convert(b)),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),formatter,customFormatter));
        });

    public static GeneratedSchema<C> PriorityQueue<C,E,P>(Func<C,IValuePriorityQueue<E,P>> convert,
        Func<GeneratedSchema<E>> elementSchema,Func<GeneratedSchema<P>> prioritySchema) where P:notnull
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var element=elementSchema().Bind(context,default);
            var priority=prioritySchema().Bind(context,default);
            return Collection<C>(
                (v,s)=>InspectionRuntime.InspectPriorityQueue(convert(v),x=>element.Inspect(x,s),x=>priority.Inspect(x,s),
                    element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffPriorityQueue(convert(a),convert(b),p,
                    x=>element.Inspect(x,bs),x=>priority.Inspect(x,bs),
                    (x,y,q)=>element.Diff(x,y,q,bs,as_),(x,y,q)=>priority.Diff(x,y,q,bs,as_),
                    element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,
                    x=>element.Inspect(x,as_),x=>priority.Inspect(x,as_),element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
                (v,s,segment)=>InspectionRuntime.InspectPriorityQueueV3(ValueCollectionInputs.View(convert(v)),segment,typeof(C),
                    (x,q)=>element.InspectNode(x,s,q),(x,q)=>priority.InspectNode(x,s,q),
                    element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffPriorityQueueV3(ValueCollectionInputs.View(convert(a)),ValueCollectionInputs.View(convert(b)),p,typeof(C),
                    (x,q)=>element.InspectNode(x,bs,q),(x,q)=>priority.InspectNode(x,bs,q),
                    (x,q)=>element.InspectNode(x,as_,q),(x,q)=>priority.InspectNode(x,as_,q),
                    (x,y,q)=>element.DiffNodes(x,y,q,bs,as_),(x,y,q)=>priority.DiffNodes(x,y,q,bs,as_),
                    element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy));
        });
}
