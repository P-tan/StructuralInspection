using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using ValueCollections;

namespace StructuralInspection;

// These types are the runtime contract used by generated code, not reflection
// discovery APIs. All domain getters and closed generic types are emitted.
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedSchema<T>
{
    private readonly Func<T,ValueTree>? scalar;
    private readonly GeneratedMember<T>[]? members;
    private readonly Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>>? binder;
    private readonly Lazy<GeneratedPlan<T>> defaultPlan;
    private readonly Func<GeneratedSchema<T>>? structural;
    private readonly bool hasScalarFormatter;
    private readonly bool hasTypedScalarMetadata;
    private readonly Func<object?,CultureInfo,string?>? scalarFormatter;
    private readonly Func<object?,CultureInfo,string?>? scalarStandardFormatter;
    private GeneratedSchema(Func<T,ValueTree>? scalar,GeneratedMember<T>[]? members,
        Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>>? binder=null,
        Func<GeneratedSchema<T>>? structural=null,bool hasScalarFormatter=false,
        bool hasTypedScalarMetadata=false,Func<object?,CultureInfo,string?>? scalarFormatter=null,
        Func<object?,CultureInfo,string?>? scalarStandardFormatter=null)
    {
        this.scalar=scalar;
        this.members=members;
        this.binder=binder;
        this.structural=structural;
        this.hasScalarFormatter=hasScalarFormatter;
        this.hasTypedScalarMetadata=hasTypedScalarMetadata;
        this.scalarFormatter=scalarFormatter;
        this.scalarStandardFormatter=scalarStandardFormatter;
        defaultPlan=new(()=>Bind(new GeneratedPlanContext(InspectionOptions.Empty),default));
    }

    public static GeneratedSchema<T> Scalar(Func<T,ValueTree> inspect)
        => new(inspect??throw new ArgumentNullException(nameof(inspect)),null);
    public static GeneratedSchema<T> Scalar(Func<T,ValueTree> inspect,
        Func<GeneratedSchema<T>>? structural,bool hasScalarFormatter)
        => new(inspect??throw new ArgumentNullException(nameof(inspect)),null,
            structural:structural,hasScalarFormatter:hasScalarFormatter);
    // Generated descriptors supply formatter metadata independently of the
    // legacy scalar factory. V3 no longer allocates a legacy scalar payload.
    public static GeneratedSchema<T> Scalar(Func<T,ValueTree> inspect,
        Func<GeneratedSchema<T>>? structural,bool hasScalarFormatter,
        Func<object?,CultureInfo,string?>? formatter,Func<object?,CultureInfo,string?>? standardFormatter)
        => new(inspect??throw new ArgumentNullException(nameof(inspect)),null,
            structural:structural,hasScalarFormatter:hasScalarFormatter,hasTypedScalarMetadata:true,
            scalarFormatter:formatter,scalarStandardFormatter:standardFormatter);

    public static GeneratedSchema<T> Object(params GeneratedMember<T>[] members)
        => new(null,(GeneratedMember<T>[])members.Clone());
    public static GeneratedSchema<T> Unavailable() => new(null,null);
    internal static GeneratedSchema<T> FromBinder(Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>> binder)
        => new(null,null,binder);
    internal IKeyAccessorSource<T> KeyAccessors()=>members is not null?new GeneratedKeyAccessors<T>(members):
        structural?.Invoke().KeyAccessors()??new GeneratedKeyAccessors<T>([]);

    public ValueTree InspectDefault(T value)=>defaultPlan.Value.Inspect(value,new TraversalState());

    public IEnumerable<Change> DiffDefault(T before,T after)
        => Enumerate(defaultPlan.Value,before,after);

    public ValueTree Inspect(T value,InspectionOptions options)
        => GetPlan(options).Inspect(value,new TraversalState());

    public IEnumerable<Change> Diff(T before,T after,InspectionOptions options)
        => Enumerate(GetPlan(options),before,after);

    // Internal migration entry points. The existing public generated API
    // remains unchanged until all shapes have been migrated.
    internal V3.InspectionNode InspectV3(T value, InspectionOptions? options = null)
        => (options is null ? defaultPlan.Value : GetPlan(options))
            .InspectNode(value, new TraversalState(), V3.PathSegment.Root.Instance);

    internal IEnumerable<V3.Change> DiffV3(T before, T after, InspectionOptions? options = null)
    {
        var plan = options is null ? defaultPlan.Value : GetPlan(options);
        return EnumerateV3();
        IEnumerable<V3.Change> EnumerateV3()
        {
            foreach (var change in plan.DiffNodes(before, after, V3.InspectionPath.Root, new(), new()))
                yield return change;
        }
    }

    private GeneratedPlan<T> GetPlan(InspectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.GetPlan(this,()=>Bind(new GeneratedPlanContext(options),default));
    }

    private static IEnumerable<Change> Enumerate(GeneratedPlan<T> plan,T before,T after)
    {
        foreach(var change in plan.Diff(before,after,ValueStack<PathSegment>.Empty,new(),new()))
            yield return change;
    }

    internal GeneratedPlan<T> Bind(GeneratedPlanContext context,GeneratedAddress address)
    {
        return context.Bind(this,address,()=>
        {
            var decomposition=context.Rule(typeof(T),address,OptionAxis.Decomposition);
            var equality=(EqualityRule<T>?)context.Rule(typeof(T),address,OptionAxis.Equality);
            var formatter=(FormatterRule<T>?)context.Rule(typeof(T),address,OptionAxis.Formatter);
            if(decomposition is Decomposition.Atomic||scalar is not null&&decomposition is not Decomposition.Structural)
            {
                if(context.HasMemberRule(address,OptionAxis.Identity))
                    throw new InvalidOperationException("Sequence identity override cannot be applied to an atomic collection.");
                var comparer=equality?.Comparer??EqualityComparer<T>.Default;
                var policy=equality?.Policy;
                Func<object?,CultureInfo,string?>? format=formatter is null?null:
                    (value,culture)=>formatter.Format((T)value!,culture);
                ValueTree Inspect(T value,TraversalState state)
                {
                    var node=scalar is null?StructuralInspection.Scalar.Create(value):
                        (StructuralInspection.Scalar)scalar(value);
                    if(format is not null)node=node.WithFormatter(format);
                    return policy is null?node:node.WithEquality(policy);
                }
                IEnumerable<Change> Diff(T a,T b,ValueStack<PathSegment> path,TraversalState bs,TraversalState as_)
                {
                    bool same=a is null||b is null?a is null&&b is null:comparer.Equals(a,b);
                    return same?Array.Empty<Change>():[new Modified(path,Inspect(a,bs),Inspect(b,as_))];
                }
                V3.InspectionNode InspectScalarNode(T value, TraversalState state, V3.PathSegment segment)
                    => scalar is null || hasTypedScalarMetadata
                        ? new V3.InspectionNode.Scalar(segment, value, policy ?? InspectionEquality<T>.Default,
                            format ?? scalarFormatter, scalarStandardFormatter)
                        : ((StructuralInspection.Scalar)scalar(value)).ToV3Node(segment,
                            InspectionEquality<T>.Default, policy, format);
                IEnumerable<V3.Change> DiffScalarNodes(T a, T b, V3.InspectionPath path, TraversalState bs, TraversalState as_)
                {
                    bool same = a is null || b is null ? a is null && b is null : comparer.Equals(a, b);
                    if (!same)
                    {
                        var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
                        yield return new V3.Change.Modified(path, InspectScalarNode(a, bs, segment), InspectScalarNode(b, as_, segment));
                    }
                }
                return new GeneratedPlan<T>(Inspect,Diff,()=>policy is null,()=>policy is {Kind:not EqualityPolicyKind.Default}?policy:null,
                    InspectScalarNode, DiffScalarNodes);
            }
            if(scalar is not null&&decomposition is Decomposition.Structural)
            {
                if(equality is not null||formatter is not null||hasScalarFormatter)
                    throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
                if(structural is null)
                    throw new NotSupportedException($"No generated structural descriptor for {typeof(T)}.");
                return structural().Bind(context,address);
            }
            if(binder is not null)
            {
                if(decomposition is Decomposition.Structural)
                    throw new NotSupportedException("Explicit structural override on this generated shape is not supported.");
                if(equality is not null||formatter is not null)
                    throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
                return binder(context,address);
            }
            if(members is null)
                throw new NotSupportedException($"Configured generated inspection cannot expand {typeof(T)} with this schema.");
            if(equality is not null||formatter is not null)
                throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");

            context.ValidateMembers(typeof(T),members.Select(m=>m.Address));
            var bound=members.Select(m=>m.Bind(context)).OfType<BoundGeneratedMember<T>>().ToArray();
            if(bound.Select(m=>m.Name.Id).Distinct(StringComparer.Ordinal).Count()!=bound.Length)
                throw new InvalidOperationException("Duplicate inspection member ID.");
            var ordered=bound.OrderBy(m=>m.Name.Id,StringComparer.Ordinal).ToArray();
            bool trackReference=!typeof(T).IsValueType;
            ValueTree InspectObject(T value,TraversalState state)
            {
                if(value is null)return StructuralInspection.Scalar.Create(value);
                state.Enter(value,trackReference);
                try
                {
                    var children=ImmutableArray.CreateBuilder<NamedValue>(bound.Length);
                    foreach(var member in bound)children.Add(new(member.Name,member.Inspect(value,state)));
                    return new Group(GroupKind.Object,children.MoveToImmutable().ToValueArray());
                }
                finally{state.Exit(value,trackReference);}
            }
            IEnumerable<Change> DiffObject(T a,T b,ValueStack<PathSegment> path,TraversalState bs,TraversalState as_)
            {
                if(trackReference&&ReferenceEquals(a,b))yield break;
                if(a is null||b is null)
                {
                    yield return new Modified(path,InspectObject(a,bs),InspectObject(b,as_));
                    yield break;
                }
                bs.Enter(a,trackReference);
                try
                {
                    as_.Enter(b,trackReference);
                    try
                    {
                        foreach(var member in ordered)
                            foreach(var change in member.Diff(a,b,path.Push(member.Name),bs,as_))
                                yield return change;
                    }
                    finally{as_.Exit(b,trackReference);}
                }
                finally{bs.Exit(a,trackReference);}
            }
            var v3Bound = bound.Select(member => (Member: member, Segment: member.Name.ToV3Segment())).ToArray();
            var v3Ordered = v3Bound.OrderBy(entry => entry.Segment.Id, StringComparer.Ordinal).ToArray();
            V3.InspectionNode InspectNode(T value, TraversalState state, V3.PathSegment segment)
            {
                if (value is null) return V3.InspectionNode.Scalar.Create(segment, value);
                state.Enter(value, trackReference);
                try
                {
                    var children = ImmutableArray.CreateBuilder<V3.InspectionNode>(v3Bound.Length);
                    foreach (var entry in v3Bound)
                        children.Add(entry.Member.InspectNode(value, state, entry.Segment));
                    return new V3.InspectionNode.Group(segment, GroupKind.Object, children.MoveToImmutable(), declaredType: typeof(T));
                }
                finally { state.Exit(value, trackReference); }
            }
            IEnumerable<V3.Change> DiffNodes(T a, T b, V3.InspectionPath path, TraversalState bs, TraversalState as_)
            {
                if (trackReference && ReferenceEquals(a, b)) yield break;
                if (a is null || b is null)
                {
                    var segment = path.LastSegment ?? V3.PathSegment.Root.Instance;
                    yield return new V3.Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                    yield break;
                }
                bs.Enter(a, trackReference);
                try
                {
                    as_.Enter(b, trackReference);
                    try
                    {
                        foreach (var entry in v3Ordered)
                            foreach (var change in entry.Member.DiffNodes(a, b, path.Append(entry.Segment), bs, as_))
                                yield return change;
                    }
                    finally { as_.Exit(b, trackReference); }
                }
                finally { bs.Exit(a, trackReference); }
            }
            return new GeneratedPlan<T>(InspectObject,DiffObject,V3Inspect: InspectNode,V3Diff: DiffNodes);
        });
    }
}

[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class GeneratedMember<T>
{
    private protected GeneratedMember() { }
    internal abstract GeneratedAddress Address { get; }
    internal abstract object Getter { get; }
    internal abstract Func<object?,CultureInfo,string?>? KeyFormatter { get; }
    internal abstract BoundGeneratedMember<T>? Bind(GeneratedPlanContext context);

    public static GeneratedMember<T> Create<TValue>(Member name,Func<T,TValue> getter,
        Func<GeneratedSchema<TValue>> schema,bool ignored=false,bool field=false,
        Func<object?,CultureInfo,string?>? keyFormatter=null)
        => new TypedGeneratedMember<T,TValue>(name,getter,schema,ignored,field,keyFormatter);
}

internal sealed class TypedGeneratedMember<T,TValue>(Member name,Func<T,TValue> getter,
    Func<GeneratedSchema<TValue>> schema,bool ignored,bool isField,
    Func<object?,CultureInfo,string?>? keyFormatter):GeneratedMember<T>
{
    internal override object Getter => getter;
    internal override Func<object?,CultureInfo,string?>? KeyFormatter => keyFormatter;
    internal override GeneratedAddress Address => new(typeof(T),name.DeclaringType,name.OriginalName,
        isField?MemberTypes.Field:MemberTypes.Property);

    internal override BoundGeneratedMember<T>? Bind(GeneratedPlanContext context)
    {
        var address=Address;
        if(context.Rule(typeof(TValue),address,OptionAxis.Projection,ignored?Projection.Ignore:null) is Projection.Ignore)
            return null;
        var plan=schema().Bind(context,address);
        var label=context.Rule(typeof(TValue),address,OptionAxis.DisplayName) as string;
        var resolved=label is null?name:new Member(name.Id,name.OriginalName,name.DeclaringType!,()=>label,_=>label);
        return new(resolved,(value,state)=>plan.Inspect(getter(value),state),
            (a,b,path,bs,as_)=>plan.Diff(getter(a),getter(b),path,bs,as_),
            (value,state,segment)=>plan.InspectNode(getter(value),state,segment),
            (a,b,path,bs,as_)=>plan.DiffNodes(getter(a),getter(b),path,bs,as_));
    }
}

internal sealed record BoundGeneratedMember<T>(Member Name,Func<T,TraversalState,ValueTree> Inspect,
    Func<T,T,ValueStack<PathSegment>,TraversalState,TraversalState,IEnumerable<Change>> Diff,
    Func<T,TraversalState,V3.PathSegment,V3.InspectionNode> InspectNode,
    Func<T,T,V3.InspectionPath,TraversalState,TraversalState,IEnumerable<V3.Change>> DiffNodes);

internal sealed record GeneratedPlan<T>(Func<T,TraversalState,ValueTree> Inspect,
    Func<T,T,ValueStack<PathSegment>,TraversalState,TraversalState,IEnumerable<Change>> Diff,
    Func<bool>? NativeScalar = null, Func<IInspectionEquality?>? ScalarPolicy = null,
    Func<T,TraversalState,V3.PathSegment,V3.InspectionNode>? V3Inspect = null,
    Func<T,T,V3.InspectionPath,TraversalState,TraversalState,IEnumerable<V3.Change>>? V3Diff = null)
{
    internal V3.InspectionNode InspectNode(T value, TraversalState state, V3.PathSegment segment)
        => (V3Inspect ?? throw new NotSupportedException("This generated shape has not been migrated to v3."))(value, state, segment);
    internal IEnumerable<V3.Change> DiffNodes(T before, T after, V3.InspectionPath path, TraversalState bs, TraversalState as_)
        => (V3Diff ?? throw new NotSupportedException("This generated shape has not been migrated to v3."))(before, after, path, bs, as_);

    internal bool UsesNativeScalarEquality => NativeScalar?.Invoke() ?? false;
    internal IInspectionEquality? ExplicitScalarPolicy => ScalarPolicy?.Invoke();
}

internal sealed class GeneratedKeyAccessors<T>(GeneratedMember<T>[] members):IKeyAccessorSource<T>
{
    public Func<object?,CultureInfo,string?>? GetKeyFormatter(MemberInfo member)
    {
        foreach(var candidate in members)
        {
            var address=candidate.Address;
            if(address.Declaring==member.DeclaringType&&address.Name==member.Name&&address.Kind==member.MemberType)
                return candidate.KeyFormatter;
        }
        throw new NotSupportedException($"No generated key accessor for {typeof(T)}.{member.Name}.");
    }

    public Func<T,TValue> Get<TValue>(MemberInfo member)
    {
        foreach(var candidate in members)
        {
            var address=candidate.Address;
            if(address.Declaring==member.DeclaringType&&address.Name==member.Name&&address.Kind==member.MemberType&&
                candidate.Getter is Func<T,TValue> typed)return typed;
        }
        throw new NotSupportedException($"No generated key accessor for {typeof(T)}.{member.Name}.");
    }
}

internal readonly record struct GeneratedAddress(Type? Owner,Type? Declaring,string? Name,MemberTypes Kind);

internal sealed class GeneratedPlanContext(InspectionOptions options)
{
    private readonly Dictionary<(object,GeneratedAddress),object> plans=[];
    private int depth;
    internal bool HasMemberRule(GeneratedAddress address,OptionAxis axis)
        => address.Owner is not null && options.Rules.Any(pair=>pair.Key.DeclaredType==address.Owner&&pair.Key.Axis==axis&&
            pair.Key.Member is MemberInfo member&&member.DeclaringType==address.Declaring&&member.Name==address.Name&&member.MemberType==address.Kind);

    internal object? Rule(Type valueType,GeneratedAddress address,OptionAxis axis,object? fallback=null)
    {
        if(address.Owner is not null)
            foreach(var pair in options.Rules)
                if(pair.Key.DeclaredType==address.Owner&&pair.Key.Axis==axis&&pair.Key.Member is MemberInfo member&&
                    member.DeclaringType==address.Declaring&&member.Name==address.Name&&member.MemberType==address.Kind)
                    return pair.Value.Value;
        return options.Rules.TryGetValue(new(valueType,null,axis),out var rule)?rule.Value:fallback;
    }

    internal void ValidateMembers(Type owner,IEnumerable<GeneratedAddress> addresses)
    {
        var available=addresses.ToHashSet();
        foreach(var pair in options.Rules)
        {
            if(pair.Key.DeclaredType!=owner||pair.Key.Member is not MemberInfo member)continue;
            if(!available.Contains(new(owner,member.DeclaringType,member.Name,member.MemberType)))
                throw new NotSupportedException($"No generated descriptor for {owner}.{member.Name}.");

        }
    }

    internal GeneratedPlan<T> Bind<T>(GeneratedSchema<T> schema,GeneratedAddress address,Func<GeneratedPlan<T>> build)
    {
        var key=((object)schema,address);
        if(plans.TryGetValue(key,out var existing))return (GeneratedPlan<T>)existing;
        if(plans.Count>=4096||depth>=512)throw new NotSupportedException("Generated plan complexity limit exceeded.");
        GeneratedPlan<T>? target=null;
        var slot=new GeneratedPlan<T>((v,s)=>target!.Inspect(v,s),(a,b,p,bs,as_)=>target!.Diff(a,b,p,bs,as_),()=>target!.UsesNativeScalarEquality,()=>target!.ExplicitScalarPolicy,
            (v,s,segment)=>target!.InspectNode(v,s,segment),(a,b,p,bs,as_)=>target!.DiffNodes(a,b,p,bs,as_));
        plans.Add(key,slot);
        depth++;
        try { target=build();return slot; }
        finally { depth--; }
    }
}
