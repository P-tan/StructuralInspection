using System.Globalization;
using System.Reflection;

namespace StructuralInspection;

// Bind only typed delegates to the existing collection engine. No domain
// enumeration or getter execution occurs while constructing this plan.
internal sealed class ReflectionCollectionPlan<TCollection>(
    Type declaredType, Func<PathSegment,InspectionNode> nullNode,
    Func<TCollection,TraversalState,PathSegment,InspectionNode> inspectV3,
    Func<TCollection,TCollection,InspectionPath,TraversalState,TraversalState,IEnumerable<Change>> diffV3,
    Func<CatalogShape>? catalog = null)
    : ReflectionPlan
{
    private readonly bool trackReference=!declaredType.IsValueType;
    internal override CatalogShape DescribeCatalog() => catalog?.Invoke() ?? new(declaredType,CatalogKind.Unsupported);

    internal override InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
    {
        if (value is null) return nullNode(segment);
        state.Enter(value, trackReference);
        try { return inspectV3((TCollection)value, state.ForkForChild(), segment); }
        finally { state.Exit(value, trackReference); }
    }

    internal override IEnumerable<Change> DiffNodes(object? before, object? after, InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        if (ReferenceEquals(before, after)) yield break;
        if (before is null || after is null)
        {
            var segment = path.LastSegment ?? PathSegment.Root.Instance;
            yield return new Change.Modified(path, InspectNode(before, bs, segment), InspectNode(after, as_, segment));
            yield break;
        }
        bs.Enter(before, trackReference);
        try
        {
            as_.Enter(after, trackReference);
            try
            {
                foreach (var change in diffV3((TCollection)before, (TCollection)after, path, bs, as_))
                    yield return change;
            }
            finally { as_.Exit(after, trackReference); }
        }
        finally { bs.Exit(before, trackReference); }
    }


}

internal sealed class ReflectionFlagsPlan<T> : ReflectionPlan where T:struct,Enum
{
    private static readonly TypeCode Code=Type.GetTypeCode(Enum.GetUnderlyingType(typeof(T)));
    internal static ulong Bits(T value)=>Code switch
    {
        TypeCode.SByte=>unchecked((byte)Convert.ToSByte(value,CultureInfo.InvariantCulture)),
        TypeCode.Int16=>unchecked((ushort)Convert.ToInt16(value,CultureInfo.InvariantCulture)),
        TypeCode.Int32=>unchecked((uint)Convert.ToInt32(value,CultureInfo.InvariantCulture)),
        TypeCode.Int64=>unchecked((ulong)Convert.ToInt64(value,CultureInfo.InvariantCulture)),
        _=>Convert.ToUInt64(value,CultureInfo.InvariantCulture)
    };
    internal static T FromBits(ulong bits)=>(T)Enum.ToObject(typeof(T),bits);
    private readonly Func<object?,CultureInfo,string?>? formatter=ReflectionPresentation.EnumFormatter(typeof(T));
    internal override InspectionNode InspectNode(object? value,TraversalState state,PathSegment segment)
        => InspectionRuntime.InspectFlagsV3(Bits((T)value!),FromBits,formatter,segment);
    internal override IEnumerable<Change> DiffNodes(object? before,object? after,InspectionPath path,
        TraversalState bs,TraversalState as_)
        => InspectionRuntime.DiffFlagsV3(Bits((T)before!),Bits((T)after!),FromBits,formatter,path);

}

internal sealed partial class ReflectionPlanBuilder
{
    private ReflectionPlan BindCollection(ReflectionTypeSchema schema,Func<PathSegment,InspectionNode> nullNode,
        Type? owner,MemberInfo? member)
    {
        var type=schema.DeclaredType;
        var args=schema.Arguments.ToArray();
        switch(schema.Shape)
        {
            case SchemaShape.Flags:
                return (ReflectionPlan)Create(nameof(FlagsPlan),[type]);
            case SchemaShape.Sequence:
            {
                var element=args[0];
                var rule=Rule(element,owner,member,OptionAxis.Identity);
                var itemPlan=Build(element,owner,member,PresentationFormatTarget.Element);
                if(rule is not null)
                    return (ReflectionPlan)Create(nameof(ConfiguredSequencePlan),[element],
                        type,nullNode,itemPlan,rule,member);
                if(rule is null)
                {
                    var keys=ReflectionSchema.Get(element).Members
                        .Where(x=>x.Member.IsDefined(typeof(InspectionKeyAttribute),false)).ToArray();
                    if(keys.Length>1)
                        throw new NotSupportedException("Multiple attribute key components are not implemented yet.");
                    if(keys.Length==1)
                        return (ReflectionPlan)Create(nameof(AttributeKeyedPlan),[element,keys[0].ValueType],
                            type,nullNode,itemPlan,keys[0].Member,member);
                }
                ReflectionPresentation.ValidateTargets(member,true,false);
                return (ReflectionPlan)Create(nameof(SequencePlan),args,type,nullNode,itemPlan);
            }
            case SchemaShape.Map:
                return (ReflectionPlan)Create(nameof(MapPlan),args,type,nullNode,Build(args[1],owner,member,PresentationFormatTarget.Element),member);
            case SchemaShape.Set:
                return (ReflectionPlan)Create(nameof(SetPlan),args,type,nullNode,Build(args[0],owner,member,PresentationFormatTarget.Element),member);
            default:
                throw new NotSupportedException($"Unsupported collection shape: {schema.Shape}.");
        }
    }

    private static ReflectionPlan FlagsPlan<T>() where T:struct,Enum => new ReflectionFlagsPlan<T>();

    private static ReflectionPlan SequencePlan<T>(Type type,Func<PathSegment,InspectionNode> nullNode,ReflectionPlan item)
    {
        var rowPlan = new Lazy<IntegratedRowPlan<T>?>(item.CreateRowPlan<T>);
        return new ReflectionCollectionPlan<IReadOnlyCollection<T>>(type,nullNode,
            (v,s,segment)=>
            {
                if (s.Deferred && IntegratedRows<T>.TryCreate(rowPlan.Value,v,s,segment,type) is { } optimized)
                    return optimized;
                return InspectionRuntime.InspectSequenceV3(BclCollectionPolicies.Instance,v,segment,type,
                    (x,p)=>item.InspectNode(x,s.ForkForChild(),p),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,s.Deferred);
            },
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSequenceV3(BclCollectionPolicies.Instance,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy),
            ()=>new(type,CatalogKind.Sequence,Element:item.DescribeCatalog));
    }

    private sealed class ReflectionKeyAccessors<T> : IKeyAccessorSource<T>
    {
        public Func<object?,CultureInfo,string?>? GetKeyFormatter(MemberInfo member)
            => ReflectionPresentation.EnumFormatter(member is PropertyInfo p?p.PropertyType:((FieldInfo)member).FieldType);

        public Func<T,TValue> Get<TValue>(MemberInfo member)
        {
            // A selector must identify the effective declared member, not a
            // hidden base slot or a member outside the selected schema.
            if(!ReflectionSchema.Get(typeof(T)).Members.Any(m=>RuleAddress.SameMember(m.Member,member)&&m.ValueType==typeof(TValue)))
                throw new ArgumentException("Key selector does not identify an effective declared member.");
            return ReflectionAccessors.CreateTyped<T,TValue>(member);
        }
    }

    private sealed class ReflectionKeyPlanFactory<T>(Type type,Func<PathSegment,InspectionNode> nullNode,ReflectionPlan item,MemberInfo? collectionMember=null)
        : IKeyPlanFactory<T,ReflectionPlan>
    {
        public ReflectionPlan Positional()=>SequencePlan<T>(type,nullNode,item);
        public ReflectionPlan Keyed<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? standardFormatter, MemberInfo? directMember = null) where K:notnull
            {
                var standard=standardFormatter;
                var custom=ReflectionPresentation.Formatter(collectionMember,PresentationFormatTarget.Key,typeof(K));
                var rowPlan = new Lazy<IntegratedRowPlan<T>?>(item.CreateRowPlan<T>);
                return new ReflectionCollectionPlan<IEnumerable<T>>(type,nullNode,
                (v,s,segment)=>
                {
                    if (s.Deferred && v is IReadOnlyCollection<T> values &&
                        IntegratedRows<T>.TryCreateKeyed(rowPlan.Value,values,s,segment,type,
                            key,comparer,policyId,standard,custom,directMember,null) is { } optimized)
                        return optimized;
                    return InspectionRuntime.InspectConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,v,segment,type,key,comparer,policyId,
                        (x,q)=>item.InspectNode(x,s.ForkForChild(),q),standard,custom,item.ExplicitScalarPolicy,s.Deferred);
                },
                (a,b,p,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,a,b,p,key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),standard,custom),
                ()=>new(type,CatalogKind.KeyedSequence,KeyType:typeof(K),Element:item.DescribeCatalog));
            }
    }

    private static ReflectionPlan ConfiguredSequencePlan<T>(Type type,Func<PathSegment,InspectionNode> nullNode,
        ReflectionPlan item,object rule,MemberInfo? collectionMember)
        => rule is IKeyRule<T> typed
            ? typed.Bind(new ReflectionKeyAccessors<T>(),new ReflectionKeyPlanFactory<T>(type,nullNode,item,collectionMember))
            : throw new InvalidOperationException("Sequence identity rule has an incompatible element domain.");

    private static ReflectionPlan AttributeKeyedPlan<T,K>(Type type,Func<PathSegment,InspectionNode> nullNode,
        ReflectionPlan item,MemberInfo member,MemberInfo? collectionMember) where K:notnull
        => KeyRules.Single<T,K>(member,null,null)
            .Bind(new ReflectionKeyAccessors<T>(),new ReflectionKeyPlanFactory<T>(type,nullNode,item,collectionMember));

    private static ReflectionPlan MapPlan<K,V>(Type type,Func<PathSegment,InspectionNode> nullNode,ReflectionPlan item,MemberInfo? member) where K:notnull
    {
        var standard=ReflectionPresentation.EnumFormatter(typeof(K));
        var custom=ReflectionPresentation.Formatter(member,PresentationFormatTarget.Key,typeof(K));
        return new ReflectionCollectionPlan<IReadOnlyDictionary<K,V>>(type,nullNode,
            (v,s,segment)=>InspectionRuntime.InspectMapV3(BclCollectionPolicies.Instance,v,segment,type,(x,q)=>item.InspectNode(x,s.ForkForChild(),q),
                item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,standard,custom,s.Deferred),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffMapV3(BclCollectionPolicies.Instance,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,standard,custom),
            ()=>new(type,CatalogKind.Map,KeyType:typeof(K),Element:item.DescribeCatalog));
    }

    private static ReflectionPlan SetPlan<T>(Type type,Func<PathSegment,InspectionNode> nullNode,ReflectionPlan item,MemberInfo? member)
    {
        var standard=ReflectionPresentation.EnumFormatter(typeof(T));
        var custom=ReflectionPresentation.Formatter(member,PresentationFormatTarget.Key,typeof(T));
        return new ReflectionCollectionPlan<IReadOnlySet<T>>(type,nullNode,
            (v,s,segment)=>InspectionRuntime.InspectSetV3(BclCollectionPolicies.Instance,v,segment,type,(x,q)=>item.InspectNode(x,s.ForkForChild(),q),
                item.ExplicitScalarPolicy,standard,custom,s.Deferred),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSetV3(BclCollectionPolicies.Instance,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.ExplicitScalarPolicy,standard,custom),
            ()=>new(type,CatalogKind.Set,KeyType:typeof(T),Element:item.DescribeCatalog));
    }

}
