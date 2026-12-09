using System.Globalization;
using System.Reflection;
using ValueCollections;

namespace StructuralInspection;

// Bind only typed delegates to the existing collection engine. No domain
// enumeration or getter execution occurs while constructing this plan.
internal sealed class ReflectionCollectionPlan<TCollection>(
    Type declaredType, Func<ValueTree> nullNode,
    Func<TCollection,TraversalState,ValueTree> inspect,
    Func<TCollection,TCollection,ValueStack<PathSegment>,TraversalState,TraversalState,IEnumerable<Change>> diff,
    Func<TCollection,TraversalState,V3.PathSegment,V3.InspectionNode>? inspectV3 = null,
    Func<TCollection,TCollection,V3.InspectionPath,TraversalState,TraversalState,IEnumerable<V3.Change>>? diffV3 = null)
    : ReflectionPlan
{
    private readonly bool trackReference=!declaredType.IsValueType;

    internal override V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
    {
        if (inspectV3 is null) throw new NotSupportedException("This collection shape has not been migrated to v3.");
        if (value is null) return ((Scalar)nullNode()).ToV3Node(segment);
        state.Enter(value, trackReference);
        try { return inspectV3((TCollection)value, state, segment); }
        finally { state.Exit(value, trackReference); }
    }

    internal override IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        if (diffV3 is null) throw new NotSupportedException("This collection shape has not been migrated to v3.");
        if (ReferenceEquals(before, after)) yield break;
        if (before is null || after is null)
        {
            var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
            yield return new V3.Change.Modified(path, InspectNode(before, bs, segment), InspectNode(after, as_, segment));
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

    internal override ValueTree Inspect(object? value,TraversalState state)
    {
        if(value is null)return nullNode();
        state.Enter(value,trackReference);
        try { return inspect((TCollection)value,state); }
        finally { state.Exit(value,trackReference); }
    }

    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)
    {
        if(ReferenceEquals(before,after))yield break;
        if(before is null||after is null)
        {
            yield return new Modified(path,Inspect(before,beforeState),Inspect(after,afterState));
            yield break;
        }
        beforeState.Enter(before,trackReference);
        try
        {
            afterState.Enter(after,trackReference);
            try
            {
                foreach(var change in diff((TCollection)before,(TCollection)after,path,beforeState,afterState))
                    yield return change;
            }
            finally { afterState.Exit(after,trackReference); }
        }
        finally { beforeState.Exit(before,trackReference); }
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
    internal override V3.InspectionNode InspectNode(object? value,TraversalState state,V3.PathSegment segment)
        => InspectionRuntime.InspectFlagsV3(Bits((T)value!),FromBits,formatter,segment);
    internal override IEnumerable<V3.Change> DiffNodes(object? before,object? after,V3.InspectionPath path,
        TraversalState bs,TraversalState as_)
        => InspectionRuntime.DiffFlagsV3(Bits((T)before!),Bits((T)after!),FromBits,formatter,path);
    internal override ValueTree Inspect(object? value,TraversalState state)
        => InspectionRuntime.InspectFlags(Bits((T)value!),FromBits,formatter);
    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)
        => InspectionRuntime.DiffFlags(Bits((T)before!),Bits((T)after!),path,FromBits,formatter);
}

internal sealed partial class ReflectionPlanBuilder
{
    private ReflectionPlan BindCollection(ReflectionTypeSchema schema,Func<ValueTree> nullNode,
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
                var itemPlan=Build(element,owner,member,InspectionFormatTarget.Element);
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
                return (ReflectionPlan)Create(nameof(MapPlan),args,type,nullNode,Build(args[1],owner,member,InspectionFormatTarget.Element),member);
            case SchemaShape.Set:
                return (ReflectionPlan)Create(nameof(SetPlan),args,type,nullNode,Build(args[0],owner,member,InspectionFormatTarget.Element),member);
            case SchemaShape.MultiMap:
            {
                var setType=typeof(IValueSet<>).MakeGenericType(args[1]);
                var setNull=(Func<ValueTree>)Create(nameof(NullFactory),[setType]);
                // Outer Key formatting belongs only to the outer Map. Element
                // formatting belongs to values inside each normalized Set.
                var value=Build(args[1],owner,member,InspectionFormatTarget.Element);
                var set=(ReflectionPlan)Create(nameof(SetPlan),[args[1]],setType,setNull,value,null);
                return (ReflectionPlan)Create(nameof(MultiMapPlan),args,type,nullNode,set,member);
            }
            case SchemaShape.PriorityQueue:
                return (ReflectionPlan)Create(nameof(PriorityPlan),args,type,nullNode,Build(args[0],owner,member,InspectionFormatTarget.Element),Build(args[1],owner,member,InspectionFormatTarget.Key));
            default:
                throw new NotSupportedException($"Unsupported collection shape: {schema.Shape}.");
        }
    }

    private static ReflectionPlan FlagsPlan<T>() where T:struct,Enum => new ReflectionFlagsPlan<T>();

    private static ReflectionPlan SequencePlan<T>(Type type,Func<ValueTree> nullNode,ReflectionPlan item)
        => new ReflectionCollectionPlan<IReadOnlyCollection<T>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectCollection(values,x=>item.Inspect(x,state),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffCollection(before,after,path,
                x=>item.Inspect(x,bs),(a,b,p)=>item.Diff(a,b,p,bs,as_),
                item.UsesNativeScalarEquality,item.UsesNativeScalarEquality,x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
            (v,s,segment)=>InspectionRuntime.InspectSequenceV3(ValueCollectionPolicies.Legacy,v,segment,type,
                (x,p)=>item.InspectNode(x,s,p),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSequenceV3(ValueCollectionPolicies.Legacy,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy));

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

    private sealed class ReflectionKeyPlanFactory<T>(Type type,Func<ValueTree> nullNode,ReflectionPlan item,MemberInfo? collectionMember=null)
        : IKeyPlanFactory<T,ReflectionPlan>
    {
        public ReflectionPlan Positional()=>SequencePlan<T>(type,nullNode,item);
        public ReflectionPlan Keyed<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? standardFormatter) where K:notnull
            {
                var standard=standardFormatter;
                var custom=ReflectionPresentation.Formatter(collectionMember,InspectionFormatTarget.Key,typeof(K));
                return new ReflectionCollectionPlan<IEnumerable<T>>(type,nullNode,
                (values,state)=>InspectionRuntime.InspectConfiguredKeyedSequence(values,key,
                    x=>item.Inspect(x,state),comparer,policyId,standard,custom,item.ExplicitScalarPolicy),
                (before,after,path,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequence(before,after,key,path,
                    x=>item.Inspect(x,bs),(a,b,p)=>item.Diff(a,b,p,bs,as_),comparer,policyId,x=>item.Inspect(x,as_),standard,custom),
                (v,s,segment)=>InspectionRuntime.InspectConfiguredKeyedSequenceV3(ValueCollectionPolicies.Legacy,v,segment,type,key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,s,q),standard,custom,item.ExplicitScalarPolicy),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequenceV3(ValueCollectionPolicies.Legacy,a,b,p,key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),standard,custom));
            }
    }

    private static ReflectionPlan ConfiguredSequencePlan<T>(Type type,Func<ValueTree> nullNode,
        ReflectionPlan item,object rule,MemberInfo? collectionMember)
        => rule is IKeyRule<T> typed
            ? typed.Bind(new ReflectionKeyAccessors<T>(),new ReflectionKeyPlanFactory<T>(type,nullNode,item,collectionMember))
            : throw new InvalidOperationException("Sequence identity rule has an incompatible element domain.");

    private static ReflectionPlan AttributeKeyedPlan<T,K>(Type type,Func<ValueTree> nullNode,
        ReflectionPlan item,MemberInfo member,MemberInfo? collectionMember) where K:notnull
        => KeyRules.Single<T,K>(member,null,null)
            .Bind(new ReflectionKeyAccessors<T>(),new ReflectionKeyPlanFactory<T>(type,nullNode,item,collectionMember));

    private static ReflectionPlan MapPlan<K,V>(Type type,Func<ValueTree> nullNode,ReflectionPlan item,MemberInfo? member) where K:notnull
    {
        var standard=ReflectionPresentation.EnumFormatter(typeof(K));
        var custom=ReflectionPresentation.Formatter(member,InspectionFormatTarget.Key,typeof(K));
        return new ReflectionCollectionPlan<IReadOnlyDictionary<K,V>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectMap(values,x=>item.Inspect(x,state),item.UsesNativeScalarEquality,standard,custom,item.ExplicitScalarPolicy),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffMap(before,after,path,
                x=>item.Inspect(x,bs),(a,b,p)=>item.Diff(a,b,p,bs,as_),item.UsesNativeScalarEquality,standard,custom,x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
            (v,s,segment)=>InspectionRuntime.InspectMapV3(ValueCollectionPolicies.Legacy,v,segment,type,(x,q)=>item.InspectNode(x,s,q),
                item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,standard,custom),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffMapV3(ValueCollectionPolicies.Legacy,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,standard,custom));
    }

    private static ReflectionPlan SetPlan<T>(Type type,Func<ValueTree> nullNode,ReflectionPlan item,MemberInfo? member)
    {
        var standard=ReflectionPresentation.EnumFormatter(typeof(T));
        var custom=ReflectionPresentation.Formatter(member,InspectionFormatTarget.Key,typeof(T));
        return new ReflectionCollectionPlan<IReadOnlySet<T>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectSet(values,x=>item.Inspect(x,state),false,standard,custom,item.ExplicitScalarPolicy),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffSet(before,after,path,
                x=>item.Inspect(x,bs),(a,b,p)=>item.Diff(a,b,p,bs,as_),false,standard,custom,x=>item.Inspect(x,as_),item.ExplicitScalarPolicy),
            (v,s,segment)=>InspectionRuntime.InspectSetV3(ValueCollectionPolicies.Legacy,v,segment,type,(x,q)=>item.InspectNode(x,s,q),
                item.ExplicitScalarPolicy,standard,custom),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSetV3(ValueCollectionPolicies.Legacy,a,b,p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.ExplicitScalarPolicy,standard,custom));
    }

    private static ReflectionPlan MultiMapPlan<K,V>(Type type,Func<ValueTree> nullNode,ReflectionPlan item,MemberInfo? member) where K:notnull
    {
        var standard=ReflectionPresentation.EnumFormatter(typeof(K));
        var custom=ReflectionPresentation.Formatter(member,InspectionFormatTarget.Key,typeof(K));
        return new ReflectionCollectionPlan<IValueMultiMap<K,V>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectMultiMap(values,x=>item.Inspect(x,state),standard,custom),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffMultiMap(before,after,path,
                x=>item.Inspect(x,bs),(a,b,p)=>item.Diff(a,b,p,bs,as_),standard,custom,x=>item.Inspect(x,as_)),
            (v,s,segment)=>InspectionRuntime.InspectMultiMapV3(ValueCollectionInputs.View(v),segment,type,(x,q)=>item.InspectNode(x,s,q),standard,custom),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffMultiMapV3(ValueCollectionInputs.View(a),ValueCollectionInputs.View(b),p,type,
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),standard,custom));
    }

    private static ReflectionPlan PriorityPlan<E,P>(Type type,Func<ValueTree> nullNode,
        ReflectionPlan element,ReflectionPlan priority) where P:notnull
        => new ReflectionCollectionPlan<IValuePriorityQueue<E,P>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectPriorityQueue(values,x=>element.Inspect(x,state),
                x=>priority.Inspect(x,state),element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffPriorityQueue(before,after,path,
                x=>element.Inspect(x,bs),x=>priority.Inspect(x,bs),
                (a,b,p)=>element.Diff(a,b,p,bs,as_),(a,b,p)=>priority.Diff(a,b,p,bs,as_),
                element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,
                x=>element.Inspect(x,as_),x=>priority.Inspect(x,as_),element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
            (v,s,segment)=>InspectionRuntime.InspectPriorityQueueV3(ValueCollectionInputs.View(v),segment,type,
                (x,q)=>element.InspectNode(x,s,q),(x,q)=>priority.InspectNode(x,s,q),
                element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy),
            (a,b,p,bs,as_)=>InspectionRuntime.DiffPriorityQueueV3(ValueCollectionInputs.View(a),ValueCollectionInputs.View(b),p,type,
                (x,q)=>element.InspectNode(x,bs,q),(x,q)=>priority.InspectNode(x,bs,q),
                (x,q)=>element.InspectNode(x,as_,q),(x,q)=>priority.InspectNode(x,as_,q),
                (x,y,q)=>element.DiffNodes(x,y,q,bs,as_),(x,y,q)=>priority.DiffNodes(x,y,q,bs,as_),
                element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality,element.ExplicitScalarPolicy,priority.ExplicitScalarPolicy));
}
