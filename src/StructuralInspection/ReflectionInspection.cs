using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using ValueCollections;

namespace StructuralInspection;

/// <summary>Explicit declared-type reflection backend. It does not use generated inspection
/// or implicitly expand runtime subtypes. Native AOT and trimming are outside its guarantees.</summary>
public static class ReflectionInspection
{
    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    public static ValueTree Inspect<T>(T value, InspectionOptions? options = null)
        => GetPlan<T>(options ?? InspectionOptions.Empty)
            .Inspect(value,new TraversalState());

    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    public static IEnumerable<Change> Diff<T>(T before,T after,InspectionOptions? options=null)
    {
        // Resolve the schema before reading values; traversal state is per enumeration.
        var plan=GetPlan<T>(options??InspectionOptions.Empty);
        return Enumerate();
        IEnumerable<Change> Enumerate()
        {
            foreach(var change in plan.Diff(before,after,ValueStack<PathSegment>.Empty,
                new TraversalState(),new TraversalState()))yield return change;
        }
    }
    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    internal static V3.InspectionNode InspectV3<T>(T value, InspectionOptions? options = null)
        => GetPlan<T>(options ?? InspectionOptions.Empty)
            .InspectNode(value, new TraversalState(), V3.PathSegment.Root.Instance);

    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    internal static IEnumerable<V3.Change> DiffV3<T>(T before, T after, InspectionOptions? options = null)
    {
        var plan = GetPlan<T>(options ?? InspectionOptions.Empty);
        return EnumerateV3();
        IEnumerable<V3.Change> EnumerateV3()
        {
            foreach (var change in plan.DiffNodes(before, after, V3.InspectionPath.Root, new(), new()))
                yield return change;
        }
    }

    private static ReflectionPlan GetPlan<T>(InspectionOptions options)
        => options.GetPlan(typeof(T),()=>new ReflectionPlanBuilder(options).Build(typeof(T)));
}

internal sealed class TraversalState
{
    private const int MaxDepth=256;
    private readonly HashSet<object> active=new(ReferenceEqualityComparer.Instance);
    private int depth;
    internal void Enter(object value,bool trackReference)
    {
        if(depth>=MaxDepth)throw new InvalidOperationException("Inspection depth limit exceeded.");
        if(trackReference && !active.Add(value))throw new InvalidOperationException("Cycle in inspection input.");
        depth++;
    }
    internal void Exit(object value,bool trackReference)
    {
        depth--;
        if(trackReference)active.Remove(value);
    }
}

internal abstract class ReflectionPlan
{
    internal virtual bool UsesNativeScalarEquality => false;
    internal virtual IInspectionEquality? ExplicitScalarPolicy => null;
    internal virtual V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
        => throw new NotSupportedException("This reflection shape has not been migrated to v3.");
    internal virtual IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_)
        => throw new NotSupportedException("This reflection shape has not been migrated to v3.");
    internal abstract ValueTree Inspect(object? value,TraversalState state);
    internal abstract IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState);
}

internal sealed class DeferredReflectionPlan : ReflectionPlan
{
    internal ReflectionPlan Target { get; set; } = null!;
    internal override bool UsesNativeScalarEquality => Target.UsesNativeScalarEquality;
    internal override IInspectionEquality? ExplicitScalarPolicy => Target.ExplicitScalarPolicy;
    internal override V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
        => Target.InspectNode(value, state, segment);
    internal override IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_) => Target.DiffNodes(before, after, path, bs, as_);
    internal override ValueTree Inspect(object? value,TraversalState state)=>Target.Inspect(value,state);
    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)=>Target.Diff(before,after,path,beforeState,afterState);
}

internal sealed class ReflectionScalarPlan<T>(EqualityRule<T>? equality,FormatterRule<T>? formatter,
    Func<object?,CultureInfo,string?>? attributeFormatter) : ReflectionPlan
{
    internal override bool UsesNativeScalarEquality => policy is null;
    internal override IInspectionEquality? ExplicitScalarPolicy => policy is {Kind:not EqualityPolicyKind.Default}?policy:null;
    private readonly IEqualityComparer<T> comparer=equality?.Comparer??EqualityComparer<T>.Default;
    private readonly IInspectionEquality? policy=equality?.Policy;
    private readonly Func<object?,CultureInfo,string?>? format=formatter is null?attributeFormatter:
        (value,culture)=>formatter.Format((T)value!,culture);

    private readonly Func<object?,CultureInfo,string?>? standard=ReflectionPresentation.EnumFormatter(typeof(T));
    internal override V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
        => new V3.InspectionNode.Scalar(segment, value, policy ?? InspectionEquality<T>.Default, format, standard);

    internal override IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        bool equal = before is null || after is null ? before is null && after is null : comparer.Equals((T)before, (T)after);
        if (!equal)
        {
            var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
            yield return new V3.Change.Modified(path, InspectNode(before, bs, segment), InspectNode(after, as_, segment));
        }
    }

    internal override ValueTree Inspect(object? value,TraversalState state)
    {
        var scalar=Scalar.CreateFormatted((T)value!,format,standard);
        return policy is null?scalar:scalar.WithEquality(policy);
    }

    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)
    {
        bool equal=before is null || after is null?before is null && after is null:
            comparer.Equals((T)before,(T)after);
        return equal?Array.Empty<Change>():[new Modified(path,Inspect(before,beforeState),Inspect(after,afterState))];
    }
}

internal sealed record BoundReflectionMember(Member Name,Func<object,object?> Read,ReflectionPlan Plan);

internal sealed class ReflectionObjectPlan(Type type,Func<ValueTree> nullNode,
    ImmutableArray<BoundReflectionMember> members) : ReflectionPlan
{
    private readonly bool trackReference=!type.IsValueType;
    private readonly (BoundReflectionMember Member, V3.PathSegment.Member Segment)[] v3Members =
        members.Select(member => (member, member.Name.ToV3Segment())).ToArray();

    internal override V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
    {
        if (value is null) return ((Scalar)nullNode()).ToV3Node(segment);
        state.Enter(value, trackReference);
        try
        {
            var children = ImmutableArray.CreateBuilder<V3.InspectionNode>(v3Members.Length);
            foreach (var entry in v3Members)
                children.Add(entry.Member.Plan.InspectNode(entry.Member.Read(value), state, entry.Segment));
            return new V3.InspectionNode.Group(segment, GroupKind.Object, children.MoveToImmutable(), declaredType: type);
        }
        finally { state.Exit(value, trackReference); }
    }

    internal override IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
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
                foreach (var entry in v3Members)
                    foreach (var change in entry.Member.Plan.DiffNodes(entry.Member.Read(before), entry.Member.Read(after),
                        path.Append(entry.Segment), bs, as_))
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
        try
        {
            var children=ImmutableArray.CreateBuilder<NamedValue>(members.Length);
            foreach(var member in members)
                children.Add(new(member.Name,member.Plan.Inspect(member.Read(value),state)));
            return new Group(GroupKind.Object,children.MoveToImmutable().ToValueArray());
        }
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
                foreach(var member in members)
                {
                    var a=member.Read(before);
                    var b=member.Read(after);
                    foreach(var change in member.Plan.Diff(a,b,path.Push(member.Name),beforeState,afterState))
                        yield return change;
                }
            }
            finally { afterState.Exit(after,trackReference); }
        }
        finally { beforeState.Exit(before,trackReference); }
    }
}

internal sealed class ReflectionNullablePlan(ReflectionPlan underlying,Func<ValueTree> nullNode) : ReflectionPlan
{
    internal override V3.InspectionNode InspectNode(object? value, TraversalState state, V3.PathSegment segment)
        => value is null ? ((Scalar)nullNode()).ToV3Node(segment) : underlying.InspectNode(value, state, segment);
    internal override IEnumerable<V3.Change> DiffNodes(object? before, object? after, V3.InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        if (before is null || after is null)
        {
            if (before is not null || after is not null)
            {
                var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
                yield return new V3.Change.Modified(path, InspectNode(before, bs, segment), InspectNode(after, as_, segment));
            }
            yield break;
        }
        foreach (var change in underlying.DiffNodes(before, after, path, bs, as_)) yield return change;
    }

    internal override ValueTree Inspect(object? value,TraversalState state)
        => value is null?nullNode():underlying.Inspect(value,state);
    internal override IEnumerable<Change> Diff(object? before,object? after,ValueStack<PathSegment> path,
        TraversalState beforeState,TraversalState afterState)
    {
        if(before is null||after is null)
        {
            if(before is not null||after is not null)
                yield return new Modified(path,Inspect(before,beforeState),Inspect(after,afterState));
            yield break;
        }
        foreach(var change in underlying.Diff(before,after,path,beforeState,afterState))yield return change;
    }
}

internal static class ReflectionAccessors
{
    private delegate TValue StructGetter<T,TValue>(ref T receiver);
    internal static Func<object,object?> Create<T,TValue>(MemberInfo member)
    {
        var getter=CreateTyped<T,TValue>(member);
        return receiver=>getter((T)receiver);
    }

    internal static Func<T,TValue> CreateTyped<T,TValue>(MemberInfo member)
    {
        if(member is PropertyInfo p)
        {
            try
            {
                if(typeof(T).IsValueType)
                {
                    var getter=p.GetMethod!.CreateDelegate<StructGetter<T,TValue>>();
                    return receiver=>{var copy=receiver;return getter(ref copy);};
                }
                var referenceGetter=p.GetMethod!.CreateDelegate<Func<T,TValue>>();
                return referenceGetter;
            }
            catch(ArgumentException) { }
            catch(MemberAccessException) { }
            return receiver=>
            {
                try { return (TValue)p.GetValue(receiver)!; }
                catch(TargetInvocationException ex) when(ex.InnerException is not null)
                {
                    ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                    throw;
                }
            };
        }
        var field=(FieldInfo)member;
        return receiver=>(TValue)field.GetValue(receiver)!;
    }
}

// Plan graph belongs to one operation. Recursive schemas use deferred slots;
// traversal state is never retained by a resolved plan.
internal sealed partial class ReflectionPlanBuilder(InspectionOptions options)
{
    private readonly record struct Address(Type Type,Type? Owner,MemberInfo? Member,InspectionFormatTarget? Target);
    private readonly Dictionary<Address,DeferredReflectionPlan> plans=[];
    private int depth;

    internal ReflectionPlan Build(Type type,Type? owner=null,MemberInfo? member=null,InspectionFormatTarget? target=null)
    {
        var address=new Address(type,owner,member,target);
        if(plans.TryGetValue(address,out var existing))return existing;
        if(plans.Count>=4096||depth>=128)
            throw new NotSupportedException("Inspection schema exceeds the supported complexity.");
        var slot=new DeferredReflectionPlan();
        plans.Add(address,slot);
        depth++;
        try { slot.Target=Resolve(type,owner,member,target);return slot; }
        finally { depth--; }
    }

    private object? Rule(Type type,Type? owner,MemberInfo? member,OptionAxis axis,
        object? memberAttribute=null,object? typeAttribute=null,object? fallback=null)
        => options.Resolve(owner??type,member,type,axis,memberAttribute,typeAttribute,fallback);

    private static Decomposition? AttributeDecomposition(MemberInfo? member)
    {
        if(member is null)return null;
        bool atomic=member.IsDefined(typeof(InspectionAtomicAttribute),false);
        bool structural=member.IsDefined(typeof(InspectionStructuralAttribute),false);
        if(atomic&&structural)throw new InvalidOperationException("Conflicting decomposition attributes.");
        return atomic?Decomposition.Atomic:structural?Decomposition.Structural:null;
    }

    private ReflectionPlan Resolve(Type type,Type? owner,MemberInfo? member,InspectionFormatTarget? target)
    {
        if(type.ContainsGenericParameters||type.IsByRefLike||type.IsPointer||type.IsByRef||
            type.IsFunctionPointer||type==typeof(void))
            throw new NotSupportedException($"Unrepresentable inspection type: {type}.");
        var ruleMember=target is null?member:null;
        var decomposition=Rule(type,owner,ruleMember,OptionAxis.Decomposition,
            AttributeDecomposition(ruleMember),AttributeDecomposition(type));
        var equality=Rule(type,owner,ruleMember,OptionAxis.Equality);
        var formatter=Rule(type,owner,ruleMember,OptionAxis.Formatter);
        var attributeFormatter=formatter is null?ReflectionPresentation.Formatter(member,target??InspectionFormatTarget.Value,type):null;
        var nullable=Nullable.GetUnderlyingType(type);
        if(decomposition is Decomposition.Atomic && ruleMember is not null &&
            options.Rules.ContainsKey(new(owner??type,ruleMember,OptionAxis.Identity)))
            throw new InvalidOperationException("Sequence identity override cannot be applied to an atomic collection.");
        if(decomposition is Decomposition.Atomic)
        {
            // A dynamic Atomic override can leave previously valid collection
            // presentation rules unused. An explicitly atomic schema cannot
            // declare element/key formatting in the first place.
            if(target is null&&(AttributeDecomposition(member) is Decomposition.Atomic||
                AttributeDecomposition(type) is Decomposition.Atomic))
                ReflectionPresentation.ValidateTargets(member,false,false);
            return (ReflectionPlan)Create(nameof(ScalarPlan),[type],equality,formatter,attributeFormatter);
        }
        var schema=ReflectionSchema.Get(type);
        if(target is null)
        {
            bool collection=schema.Shape is SchemaShape.Sequence or SchemaShape.Map or SchemaShape.Set or SchemaShape.MultiMap or SchemaShape.PriorityQueue;
            ReflectionPresentation.ValidateTargets(member,collection,collection);
        }
        bool knownScalar=schema.Shape==SchemaShape.Scalar||
            nullable is not null&&ReflectionSchema.Get(nullable).Shape==SchemaShape.Scalar;
        if(decomposition is not Decomposition.Structural&&knownScalar)
            return (ReflectionPlan)Create(nameof(ScalarPlan),[type],equality,formatter,attributeFormatter);
        if(equality is not null||formatter is not null||attributeFormatter is not null)
            throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
        var nullNode=(Func<ValueTree>)Create(nameof(NullFactory),[type]);
        if(nullable is not null)
        {
            if(decomposition is Decomposition.Structural)
                throw new NotSupportedException("Explicit structural override on Nullable is not implemented.");
            return new ReflectionNullablePlan(Build(nullable),nullNode);
        }

        if(schema.Shape!=SchemaShape.Object)
        {
            if(decomposition is Decomposition.Structural)
                throw new NotSupportedException("Structural override of non-object shapes is not implemented yet.");
            return BindCollection(schema,nullNode,target is null?owner:null,target is null?member:null);
        }
        if(schema.Members.Length==0)
            throw new NotSupportedException($"No eligible inspection members on {type}.");

        options.ValidateMembers(type,schema.Members.Select(m=>m.Member));
        var members=ImmutableArray.CreateBuilder<BoundReflectionMember>();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var candidate in schema.Members)
        {
            var projection=Rule(candidate.ValueType,type,candidate.Member,OptionAxis.Projection,
                candidate.Member.IsDefined(typeof(InspectionIgnoreAttribute),false)?Projection.Ignore:null);
            if(projection is Projection.Ignore)continue;
            if(string.IsNullOrWhiteSpace(candidate.Id)||!ids.Add(candidate.Id))
                throw new InvalidOperationException($"Invalid or duplicate inspection member ID on {type}.");
            var display=Rule(candidate.ValueType,type,candidate.Member,OptionAxis.DisplayName) as string;
            var label=display is not null?new Func<CultureInfo,string?>(_=>display):ReflectionPresentation.Label(candidate.Member);
            var name=label is null?new Member(candidate.Id,candidate.Name,candidate.Member.DeclaringType!):
                new Member(candidate.Id,candidate.Name,candidate.Member.DeclaringType!,()=>label(CultureInfo.CurrentUICulture),label);
            var getter=(Func<object,object?>)Create(nameof(Accessor),
                [candidate.Member.DeclaringType!,candidate.ValueType],candidate.Member);
            members.Add(new(name,getter,Build(candidate.ValueType,type,candidate.Member)));
        }
        return new ReflectionObjectPlan(type,nullNode,members.OrderBy(x=>x.Name.Id,StringComparer.Ordinal).ToImmutableArray());
    }

    private static object Create(string name,Type[] arguments,params object?[] values)
    {
        var method=typeof(ReflectionPlanBuilder).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!;
        try { return method.MakeGenericMethod(arguments).Invoke(null,values)!; }
        catch(TargetInvocationException ex) when(ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    private static ReflectionPlan ScalarPlan<T>(object? equality,object? formatter,object? attributeFormatter)
        => new ReflectionScalarPlan<T>((EqualityRule<T>?)equality,(FormatterRule<T>?)formatter,
            (Func<object?,CultureInfo,string?>?)attributeFormatter);
    private static Func<ValueTree> NullFactory<T>()=>static ()=>Scalar.Create(default(T));
    private static Func<object,object?> Accessor<T,TValue>(MemberInfo member)
        => ReflectionAccessors.Create<T,TValue>(member);
}
