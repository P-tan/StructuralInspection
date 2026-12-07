using System.Globalization;
using System.Reflection;
using ValueCollections;

namespace StructuralInspection;

// Bind only typed delegates to the existing collection engine. No domain
// enumeration or getter execution occurs while constructing this plan.
internal sealed class ReflectionCollectionPlan<TCollection>(
    Type declaredType, Func<ValueTree> nullNode,
    Func<TCollection,TraversalState,ValueTree> inspect,
    Func<TCollection,TCollection,ValueStack<PathSegment>,TraversalState,TraversalState,IEnumerable<Change>> diff)
    : ReflectionPlan
{
    private readonly bool trackReference=!declaredType.IsValueType;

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
    private static ulong Bits(T value)=>Code switch
    {
        TypeCode.SByte=>unchecked((byte)Convert.ToSByte(value,CultureInfo.InvariantCulture)),
        TypeCode.Int16=>unchecked((ushort)Convert.ToInt16(value,CultureInfo.InvariantCulture)),
        TypeCode.Int32=>unchecked((uint)Convert.ToInt32(value,CultureInfo.InvariantCulture)),
        TypeCode.Int64=>unchecked((ulong)Convert.ToInt64(value,CultureInfo.InvariantCulture)),
        _=>Convert.ToUInt64(value,CultureInfo.InvariantCulture)
    };
    private static T FromBits(ulong bits)=>(T)Enum.ToObject(typeof(T),bits);
    internal override ValueTree Inspect(object? value,TraversalState state)
        => InspectionRuntime.InspectFlags(Bits((T)value!),FromBits,null);
    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)
        => InspectionRuntime.DiffFlags(Bits((T)before!),Bits((T)after!),path,FromBits,null);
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
                // Configured typed keys will be bound in the next integration
                // step; never silently ignore a requested identity policy.
                if(rule is not null && rule.GetType()!=typeof(PositionalRule<>).MakeGenericType(element))
                    throw new NotSupportedException("Configured sequence key binding is not implemented yet.");
                var itemPlan=Build(element);
                if(rule is null)
                {
                    var keys=ReflectionSchema.Get(element).Members
                        .Where(x=>x.Member.IsDefined(typeof(InspectionKeyAttribute),false)).ToArray();
                    if(keys.Length>1)
                        throw new NotSupportedException("Multiple attribute key components are not implemented yet.");
                    if(keys.Length==1)
                        return (ReflectionPlan)Create(nameof(AttributeKeyedPlan),[element,keys[0].ValueType],
                            type,nullNode,itemPlan,keys[0].Member);
                }
                return (ReflectionPlan)Create(nameof(SequencePlan),args,type,nullNode,itemPlan);
            }
            case SchemaShape.Map:
                return (ReflectionPlan)Create(nameof(MapPlan),args,type,nullNode,Build(args[1]));
            case SchemaShape.Set:
                return (ReflectionPlan)Create(nameof(SetPlan),args,type,nullNode,Build(args[0]));
            case SchemaShape.MultiMap:
                return (ReflectionPlan)Create(nameof(MultiMapPlan),args,type,nullNode,
                    Build(typeof(IValueSet<>).MakeGenericType(args[1])));
            case SchemaShape.PriorityQueue:
                return (ReflectionPlan)Create(nameof(PriorityPlan),args,type,nullNode,Build(args[0]),Build(args[1]));
            default:
                throw new NotSupportedException($"Unsupported collection shape: {schema.Shape}.");
        }
    }

    // Shared matching helpers take one snapshot delegate for both operands.
    // A fresh snapshot traversal preserves the remaining depth budget and
    // detects cycles within the requested subtree, without mixing operand
    // active-reference sets. Ordinary paired traversal retains both states.
    private static ValueTree Snapshot<T>(ReflectionPlan plan,T value,TraversalState before,TraversalState after)
        => plan.Inspect(value,new TraversalState(Math.Max(before.Depth,after.Depth)));

    private static ReflectionPlan FlagsPlan<T>() where T:struct,Enum => new ReflectionFlagsPlan<T>();

    private static ReflectionPlan SequencePlan<T>(Type type,Func<ValueTree> nullNode,ReflectionPlan item)
        => new ReflectionCollectionPlan<IReadOnlyCollection<T>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectCollection(values,x=>item.Inspect(x,state),item.UsesNativeScalarEquality),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffCollection(before,after,path,
                x=>Snapshot(item,x,bs,as_),(a,b,p)=>item.Diff(a,b,p,bs,as_),
                item.UsesNativeScalarEquality,false));

    private static ReflectionPlan AttributeKeyedPlan<T,K>(Type type,Func<ValueTree> nullNode,
        ReflectionPlan item,MemberInfo member) where K:notnull
    {
        var read=ReflectionAccessors.Create<T,K>(member);
        K Key(T value)
        {
            if(value is null)throw new ArgumentException("A keyed sequence element cannot be null.");
            return (K)read(value)!;
        }
        return new ReflectionCollectionPlan<IEnumerable<T>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectKeyedSequence(values,Key,x=>item.Inspect(x,state),null,null),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffKeyedSequence(before,after,Key,path,
                x=>Snapshot(item,x,bs,as_),(a,b,p)=>item.Diff(a,b,p,bs,as_),null,null));
    }

    private static ReflectionPlan MapPlan<K,V>(Type type,Func<ValueTree> nullNode,ReflectionPlan item) where K:notnull
        => new ReflectionCollectionPlan<IReadOnlyDictionary<K,V>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectMap(values,x=>item.Inspect(x,state),item.UsesNativeScalarEquality,null,null),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffMap(before,after,path,
                x=>Snapshot(item,x,bs,as_),(a,b,p)=>item.Diff(a,b,p,bs,as_),item.UsesNativeScalarEquality,null,null));

    private static ReflectionPlan SetPlan<T>(Type type,Func<ValueTree> nullNode,ReflectionPlan item)
        => new ReflectionCollectionPlan<IReadOnlySet<T>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectSet(values,x=>item.Inspect(x,state),false,null,null),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffSet(before,after,path,
                x=>Snapshot(item,x,bs,as_),(a,b,p)=>item.Diff(a,b,p,bs,as_),false,null,null));

    private static ReflectionPlan MultiMapPlan<K,V>(Type type,Func<ValueTree> nullNode,ReflectionPlan item) where K:notnull
        => new ReflectionCollectionPlan<IValueMultiMap<K,V>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectMultiMap(values,x=>item.Inspect(x,state),null,null),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffMultiMap(before,after,path,
                x=>Snapshot(item,x,bs,as_),(a,b,p)=>item.Diff(a,b,p,bs,as_),null,null));

    private static ReflectionPlan PriorityPlan<E,P>(Type type,Func<ValueTree> nullNode,
        ReflectionPlan element,ReflectionPlan priority) where P:notnull
        => new ReflectionCollectionPlan<IValuePriorityQueue<E,P>>(type,nullNode,
            (values,state)=>InspectionRuntime.InspectPriorityQueue(values,x=>element.Inspect(x,state),
                x=>priority.Inspect(x,state),element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality),
            (before,after,path,bs,as_)=>InspectionRuntime.DiffPriorityQueue(before,after,path,
                x=>Snapshot(element,x,bs,as_),x=>Snapshot(priority,x,bs,as_),
                (a,b,p)=>element.Diff(a,b,p,bs,as_),(a,b,p)=>priority.Diff(a,b,p,bs,as_),
                element.UsesNativeScalarEquality,priority.UsesNativeScalarEquality));
}
