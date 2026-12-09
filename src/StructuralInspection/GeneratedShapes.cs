using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection.Generated;

/// <summary>Typed shape factories used by generated descriptors.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedShapes
{
    public static PathSegment.Member Member(string id, string name, Type declaringType,
        Func<CultureInfo,string?>? label = null, bool projectionIgnore = false,
        bool projectionFlatten = false, bool composeName = false, string separator = ".",
        bool projectionAsList = false, int? projectionOrder = null)
        => new(id,name,declaringType,label,
            ProjectionDefaults(projectionIgnore,projectionFlatten,composeName,separator,projectionAsList,projectionOrder));

    internal static ProjectionOverride? ProjectionDefaults(bool ignore,bool flatten,bool composeName,
        string separator,bool asList,int? order)
        => !ignore && !flatten && !asList && order is null ? null
            : new(Ignore:ignore ? true : null,Order:order,Flatten:flatten ? true : null,
                ComposeName:flatten ? composeName : null,Separator:flatten ? separator : null,
                Shape:asList ? ProjectionShape.AsList : null);

    private static GeneratedPlan<C> Collection<C>(
        Func<C,TraversalState,PathSegment,InspectionNode> inspectV3,
        Func<C,C,InspectionPath,TraversalState,TraversalState,IEnumerable<Change>> diffV3)
    {
        bool track=!typeof(C).IsValueType;
        InspectionNode InspectNode(C value, TraversalState state, PathSegment segment)
        {
            if (value is null) return InspectionNode.Scalar.Create(segment, value);
            state.Enter(value, track);
            try { return inspectV3!(value, state, segment); }
            finally { state.Exit(value, track); }
        }
        IEnumerable<Change> DiffNodes(C a, C b, InspectionPath path, TraversalState bs, TraversalState as_)
        {
            if (track && ReferenceEquals(a, b)) yield break;
            if (a is null || b is null)
            {
                if (a is not null || b is not null)
                {
                    var segment = path.LastSegment ?? PathSegment.Root.Instance;
                    yield return new Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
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
        return new(InspectNode,DiffNodes);
    }

    public static GeneratedSchema<T> Flags<T>(Func<T,ulong> bits, Func<ulong,T> fromBits,
        Func<object?,CultureInfo,string?>? formatter) where T:struct,Enum
        => GeneratedSchema<T>.FromBinder((_,_)=>new(
            (v,_,s)=>InspectionRuntime.InspectFlagsV3(bits(v),fromBits,formatter,s),
            (a,b,p,_,_)=>InspectionRuntime.DiffFlagsV3(bits(a),bits(b),fromBits,formatter,p)));

    public static GeneratedSchema<T?> Nullable<T>(Func<GeneratedSchema<T>> schema) where T:struct
        => GeneratedSchema<T?>.FromBinder((context,address)=>
        {
            var plan=schema().Bind(context,default);
            InspectionNode InspectNode(T? v, TraversalState state, PathSegment segment)
                => v.HasValue ? plan.InspectNode(v.Value, state, segment) : InspectionNode.Scalar.Create(segment, v);
            IEnumerable<Change> DiffNodes(T? a, T? b, InspectionPath path, TraversalState bs, TraversalState as_)
            {
                if (a.HasValue && b.HasValue)
                {
                    foreach (var change in plan.DiffNodes(a.Value, b.Value, path, bs, as_)) yield return change;
                }
                else if (a.HasValue != b.HasValue)
                {
                    var segment = path.LastSegment ?? PathSegment.Root.Instance;
                    yield return new Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                }
            }
            return new(InspectNode,DiffNodes);
        });

    private sealed class SequenceFactory<C,T>(Func<C,IReadOnlyCollection<T>> convert,GeneratedPlan<T> item,
        Type? declaredKeyType,Func<object?,CultureInfo,string?>? declaredKeyFormatter)
        : IKeyPlanFactory<T,GeneratedPlan<C>>
    {
        public GeneratedPlan<C> Positional()=>Collection<C>(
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
                (v,s,segment)=>InspectionRuntime.InspectMapV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s,q),
                    item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMapV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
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
                (v,s,segment)=>InspectionRuntime.InspectSetV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s,q),
                    item.ExplicitScalarPolicy,formatter,customFormatter),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffSetV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.ExplicitScalarPolicy,formatter,customFormatter));
        });

}
