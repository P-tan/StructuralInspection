using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace StructuralInspection;

/// <summary>Explicit declared-type reflection backend. It does not use generated inspection
/// or implicitly expand runtime subtypes. Native AOT and trimming are outside its guarantees.</summary>
public static class ReflectionInspection
{
    /// <summary>宣言型の元スナップショットをReflectionで取得します。</summary>
    /// <typeparam name="T">対象の宣言型。</typeparam>
    /// <param name="value">対象値。</param>
    /// <param name="options">比較設定。nullは既定。</param>
    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    public static InspectionNode Inspect<T>(T value, InspectionOptions? options = null)
        => GetPlan<T>(options ?? InspectionOptions.Empty)
            .InspectNode(value, new TraversalState(), PathSegment.Root.Instance);

    /// <summary>宣言型の差分をReflectionで遅延列挙します。Getterは列挙時に評価します。</summary>
    /// <typeparam name="T">対象の宣言型。</typeparam>
    /// <param name="before">変更前。</param>
    /// <param name="after">変更後。</param>
    /// <param name="options">比較設定。nullは既定。</param>
    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    public static IEnumerable<Change> Diff<T>(T before, T after, InspectionOptions? options = null)
    {
        var plan = GetPlan<T>(options ?? InspectionOptions.Empty);
        return EnumerateV3();
        IEnumerable<Change> EnumerateV3()
        {
            foreach (var change in plan.DiffNodes(before, after, InspectionPath.Root, new(), new()))
                yield return change;
        }
    }

    /// <summary>宣言型Tの左右の構造と差分を取得します。</summary>
    /// <typeparam name="T">対象の宣言型。</typeparam>
    /// <param name="before">変更前。</param>
    /// <param name="after">変更後。</param>
    /// <param name="options">比較設定。nullは既定。</param>
    [RequiresUnreferencedCode("Reflection inspection requires public members and attribute metadata.")]
    [RequiresDynamicCode("Reflection inspection constructs closed generic execution plans at runtime.")]
    public static Comparison Compare<T>(T before, T after, InspectionOptions? options = null)
    {
        var plan = GetPlan<T>(options ?? InspectionOptions.Empty);
        var b = plan.InspectNode(before, new TraversalState(), PathSegment.Root.Instance);
        var a = plan.InspectNode(after, new TraversalState(), PathSegment.Root.Instance);
        return b.Compare(a);
    }

    internal static InspectionNode InspectDeferredForProbe<T>(T value, InspectionOptions? options = null)
        => GetPlan<T>(options ?? InspectionOptions.Empty)
            .InspectNode(value, new TraversalState(true), PathSegment.Root.Instance);

    internal static CatalogShape DescribeEffectiveCatalogForProbe<T>(InspectionOptions? options = null)
        => GetPlan<T>(options ?? InspectionOptions.Empty).DescribeCatalog();

    private static ReflectionPlan GetPlan<T>(InspectionOptions options)
        => options.GetPlan(typeof(T),()=>new ReflectionPlanBuilder(options).Build(typeof(T)));
}

internal sealed class TraversalState
{
    private const int MaxDepth=256;
    private readonly HashSet<object> active=new(ReferenceEqualityComparer.Instance);
    private int depth;

    // Spike-only mode: delayed children must not capture mutable traversal
    // state which the parent subsequently exits. A fork owns its ancestry.
    internal bool Deferred { get; }
    internal TraversalState(bool deferred=false) => Deferred=deferred;
    internal TraversalState ForkForChild()
    {
        if(!Deferred)return this;
        var fork=new TraversalState(true) { depth=depth };
        fork.active.UnionWith(active);
        return fork;
    }

    internal bool CanEnterForProbe(object value,bool trackReference)
        => depth<MaxDepth && (!trackReference || !active.Contains(value));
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
    internal virtual CatalogShape DescribeCatalog() => new(typeof(void),CatalogKind.Unsupported);
    internal virtual IntegratedRowPlan<TSource>? CreateRowPlan<TSource>() => null;
    internal virtual bool? ScalarEquals(object? before,object? after) => null;
    internal virtual IInspectionEquality? ExplicitScalarPolicy => null;
    internal virtual InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
        => throw new NotSupportedException("This reflection shape has not been migrated to v3.");
    internal virtual IEnumerable<Change> DiffNodes(object? before, object? after, InspectionPath path,
        TraversalState bs, TraversalState as_)
        => throw new NotSupportedException("This reflection shape has not been migrated to v3.");

}

internal sealed class DeferredReflectionPlan : ReflectionPlan
{
    internal ReflectionPlan Target { get; set; } = null!;
    internal override bool UsesNativeScalarEquality => Target.UsesNativeScalarEquality;
    internal override CatalogShape DescribeCatalog() => Target.DescribeCatalog();
    internal override IntegratedRowPlan<TSource>? CreateRowPlan<TSource>() => Target.CreateRowPlan<TSource>();
    internal override bool? ScalarEquals(object? before,object? after) => Target.ScalarEquals(before,after);
    internal override IInspectionEquality? ExplicitScalarPolicy => Target.ExplicitScalarPolicy;
    internal override InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
        => Target.InspectNode(value, state, segment);
    internal override IEnumerable<Change> DiffNodes(object? before, object? after, InspectionPath path,
        TraversalState bs, TraversalState as_) => Target.DiffNodes(before, after, path, bs, as_);

}

internal sealed class ReflectionScalarPlan<T>(EqualityRule<T>? equality,
    Func<object?,CultureInfo,string?>? attributeFormatter) : ReflectionPlan
{
    internal override bool UsesNativeScalarEquality => policy is null;
    internal override CatalogShape DescribeCatalog() => new(typeof(T),CatalogKind.Scalar);
    internal override IInspectionEquality? ExplicitScalarPolicy => policy is {Kind:not EqualityPolicyKind.Default}?policy:null;
    private readonly IEqualityComparer<T> comparer=equality?.Comparer??EqualityComparer<T>.Default;
    private readonly IInspectionEquality? policy=equality?.Policy;
    private readonly Func<object?,CultureInfo,string?>? standard=ReflectionPresentation.EnumFormatter(typeof(T));
    internal override InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
        => new InspectionNode.Scalar(segment, value, policy ?? InspectionEquality<T>.Default, attributeFormatter, standard);

    internal override bool? ScalarEquals(object? before,object? after)
        => before is null || after is null ? before is null && after is null : comparer.Equals((T)before,(T)after);

    internal bool? TypedEquals(T before, T after)
        => before is null || after is null ? before is null && after is null : comparer.Equals(before, after);

    internal override IEnumerable<Change> DiffNodes(object? before, object? after, InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        if (ScalarEquals(before,after)==true) return Array.Empty<Change>();
        var segment=path.LastSegment ?? PathSegment.Root.Instance;
        return new Change[] { new Change.Modified(path,InspectNode(before,bs,segment),InspectNode(after,as_,segment)) };
    }


}

internal sealed record BoundReflectionMember(PathSegment.Member Name,Func<object,object?> Read,ReflectionPlan Plan, MemberInfo Member);

internal sealed class ReflectionObjectPlan(Type type,Func<PathSegment,InspectionNode> nullNode,
    ImmutableArray<BoundReflectionMember> members) : ReflectionPlan
{
    private readonly bool trackReference=!type.IsValueType;
    private readonly (BoundReflectionMember Member, PathSegment.Member Segment)[] v3Members =
        members.Select(member => (member, member.Name)).ToArray();

    private readonly ImmutableArray<PathSegment.Member> memberNames = members.Select(member => member.Name).ToImmutableArray();

    internal override CatalogShape DescribeCatalog() => new(type,CatalogKind.Object,
        v3Members.Select(m=>new CatalogMember(m.Segment.Id,m.Member.Plan.DescribeCatalog)).ToArray());

    internal override IntegratedRowPlan<TSource>? CreateRowPlan<TSource>()
    {
        if (typeof(TSource) != type || v3Members.Length == 0) return null;
        var columns = new IntegratedMember<TSource>[v3Members.Length];
        for (int i = 0; i < columns.Length; i++)
        {
            var member = v3Members[i].Member;
            var valueType = member.Member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member.Member).FieldType;
            var scalar = member.Plan is DeferredReflectionPlan deferred ? deferred.Target : member.Plan;
            if (scalar.GetType() != typeof(ReflectionScalarPlan<>).MakeGenericType(valueType)) return null;
            var factory = typeof(ReflectionObjectPlan).GetMethod(nameof(CreateColumn), BindingFlags.Static | BindingFlags.NonPublic)!;
            columns[i] = (IntegratedMember<TSource>)factory.MakeGenericMethod(typeof(TSource), valueType)
                .Invoke(null, [member, scalar])!;
        }
        return new((value, state, segment) => InspectNode(value, state, segment), columns);
    }

    private static IntegratedMember<TSource> CreateColumn<TSource,TValue>(BoundReflectionMember member, ReflectionScalarPlan<TValue> scalar)
    {
        var getter = ReflectionAccessors.CreateTyped<TSource,TValue>(member.Member);
        return new(member.Name, static () => true,
            rows => new IntegratedColumn<TSource,TValue>(getter, scalar, scalar.TypedEquals,
                value => scalar.InspectNode(value, new TraversalState(), member.Name), rows), getter);
    }

    internal override InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
    {
        if (value is null) return nullNode(segment);
        state.Enter(value, trackReference);
        try
        {
            if (state.Deferred)
            {
                var ancestry = state.ForkForChild();
                return InspectionNode.Group.DeferredObjectForProbe(segment,
                    memberNames,
                    i => v3Members[i].Member.Plan.InspectNode(v3Members[i].Member.Read(value),
                        ancestry.ForkForChild(), v3Members[i].Segment), type);
            }
            var children = ImmutableArray.CreateBuilder<InspectionNode>(v3Members.Length);
            foreach (var entry in v3Members)
                children.Add(entry.Member.Plan.InspectNode(entry.Member.Read(value), state, entry.Segment));
            return new InspectionNode.Group(segment, GroupKind.Object, children.MoveToImmutable(), declaredType: type);
        }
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
                foreach (var entry in v3Members)
                {
                    var plan=entry.Member.Plan;
                    var b=entry.Member.Read(before);
                    var a=entry.Member.Read(after);
                    var equal=plan.ScalarEquals(b,a);
                    if(equal==true)continue;
                    var child=path.Append(entry.Segment);
                    if(equal==false)
                        yield return new Change.Modified(child,plan.InspectNode(b,bs,entry.Segment),
                            plan.InspectNode(a,as_,entry.Segment));
                    else
                        foreach(var change in plan.DiffNodes(b,a,child,bs,as_))
                            yield return change;
                }
            }
            finally { as_.Exit(after, trackReference); }
        }
        finally { bs.Exit(before, trackReference); }
    }


}

internal sealed class ReflectionNullablePlan(ReflectionPlan underlying,Func<PathSegment,InspectionNode> nullNode) : ReflectionPlan
{
    internal override InspectionNode InspectNode(object? value, TraversalState state, PathSegment segment)
        => value is null ? nullNode(segment) : underlying.InspectNode(value, state, segment);
    internal override IEnumerable<Change> DiffNodes(object? before, object? after, InspectionPath path,
        TraversalState bs, TraversalState as_)
    {
        if (before is null || after is null)
        {
            if (before is not null || after is not null)
            {
                var segment = path.LastSegment ?? PathSegment.Root.Instance;
                yield return new Change.Modified(path, InspectNode(before, bs, segment), InspectNode(after, as_, segment));
            }
            yield break;
        }
        foreach (var change in underlying.DiffNodes(before, after, path, bs, as_)) yield return change;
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
    private readonly record struct Address(Type Type,Type? Owner,MemberInfo? Member,PresentationFormatTarget? Target);
    private readonly Dictionary<Address,DeferredReflectionPlan> plans=[];
    private int depth;

    internal ReflectionPlan Build(Type type,Type? owner=null,MemberInfo? member=null,PresentationFormatTarget? target=null)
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

    private ReflectionPlan Resolve(Type type,Type? owner,MemberInfo? member,PresentationFormatTarget? target)
    {
        if(type.ContainsGenericParameters||type.IsByRefLike||type.IsPointer||type.IsByRef||
            type.IsFunctionPointer||type==typeof(void))
            throw new NotSupportedException($"Unrepresentable inspection type: {type}.");
        var ruleMember=target is null?member:null;
        var decomposition=Rule(type,owner,ruleMember,OptionAxis.Decomposition,
            AttributeDecomposition(ruleMember),AttributeDecomposition(type));
        var equality=Rule(type,owner,ruleMember,OptionAxis.Equality);
        var attributeFormatter=ReflectionPresentation.Formatter(member,target??PresentationFormatTarget.Value,type);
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
            return (ReflectionPlan)Create(nameof(ScalarPlan),[type],equality,attributeFormatter);
        }
        var schema=ReflectionSchema.Get(type);
        if(target is null)
        {
            bool collection=schema.Shape is SchemaShape.Sequence or SchemaShape.Map or SchemaShape.Set;
            ReflectionPresentation.ValidateTargets(member,collection,collection);
        }
        bool knownScalar=schema.Shape==SchemaShape.Scalar||
            nullable is not null&&ReflectionSchema.Get(nullable).Shape==SchemaShape.Scalar;
        if(decomposition is not Decomposition.Structural&&knownScalar)
            return (ReflectionPlan)Create(nameof(ScalarPlan),[type],equality,attributeFormatter);
        if(equality is not null||attributeFormatter is not null)
            throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
        var nullNode=(Func<PathSegment,InspectionNode>)Create(nameof(NullFactory),[type]);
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
            var label=ReflectionPresentation.Label(candidate.Member);
            var flatten=candidate.Member.GetCustomAttribute<ProjectionFlattenAttribute>(false);
            var projectionDefaults=Generated.GeneratedShapes.ProjectionDefaults(
                candidate.Member.IsDefined(typeof(ProjectionIgnoreAttribute),false),
                flatten is not null,flatten?.ComposeName ?? false,flatten?.Separator ?? ".",
                candidate.Member.IsDefined(typeof(ProjectionAsListAttribute),false),
                candidate.Member.GetCustomAttribute<DisplayAttribute>(false)?.GetOrder());
            var name=new PathSegment.Member(candidate.Id,candidate.Name,candidate.Member.DeclaringType,label,projectionDefaults);
            var getter=(Func<object,object?>)Create(nameof(Accessor),
                [candidate.Member.DeclaringType!,candidate.ValueType],candidate.Member);
            members.Add(new(name,getter,Build(candidate.ValueType,type,candidate.Member),candidate.Member));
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

    private static ReflectionPlan ScalarPlan<T>(object? equality,object? attributeFormatter)
        => new ReflectionScalarPlan<T>((EqualityRule<T>?)equality,
            (Func<object?,CultureInfo,string?>?)attributeFormatter);
    private static Func<PathSegment,InspectionNode> NullFactory<T>()=>static s=>InspectionNode.Scalar.Create(s,default(T));
    private static Func<object,object?> Accessor<T,TValue>(MemberInfo member)
        => ReflectionAccessors.Create<T,TValue>(member);
}
