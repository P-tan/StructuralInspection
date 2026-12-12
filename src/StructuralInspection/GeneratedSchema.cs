using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace StructuralInspection.Generated;

// These types are the runtime contract used by generated code, not reflection
// discovery APIs. All domain getters and closed generic types are emitted.
/// <summary>Generatorが構築する宣言型の検査スキーマ。利用者は生成された拡張メソッドを使用し、直接構築しないでください。</summary>
/// <typeparam name="T">対象の宣言型。</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedSchema<T>
{
    private readonly bool scalar;
    // A tree supplied by FieldBuilder is finite by construction. Multiple logical
    // groups may consume the same input instance without following an object edge.
    private bool FiniteDefinition { get; init; }
    internal static GeneratedSchema<T> DefinedObject(GeneratedMember<T>[] members)
        => new(false, members) { FiniteDefinition = true };
    private readonly GeneratedMember<T>[]? members;
    private readonly Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>>? binder;
    private readonly Lazy<GeneratedPlan<T>> defaultPlan;
    private readonly Func<GeneratedSchema<T>>? structural;
    private readonly bool hasScalarFormatter;
    private readonly Func<object?,CultureInfo,string?>? scalarFormatter;
    private readonly Func<object?,CultureInfo,string?>? scalarStandardFormatter;
    private GeneratedSchema(bool scalar,GeneratedMember<T>[]? members,
        Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>>? binder=null,
        Func<GeneratedSchema<T>>? structural=null,bool hasScalarFormatter=false,
        Func<object?,CultureInfo,string?>? scalarFormatter=null,
        Func<object?,CultureInfo,string?>? scalarStandardFormatter=null)
    {
        this.scalar=scalar;
        this.members=members;
        this.binder=binder;
        this.structural=structural;
        this.hasScalarFormatter=hasScalarFormatter;
        this.scalarFormatter=scalarFormatter;
        this.scalarStandardFormatter=scalarStandardFormatter;
        defaultPlan=new(()=>Bind(new GeneratedPlanContext(InspectionConfiguration.Empty),default));
    }

    /// <summary>生成専用。Scalarスキーマを構築します。</summary>
    /// <param name="structural">利用可能な構造展開の代替スキーマ。</param>
    /// <param name="formatter">属性由来の書式。</param>
    /// <param name="standardFormatter">型固有の既定書式。</param>
    public static GeneratedSchema<T> Scalar(Func<GeneratedSchema<T>>? structural,
        Func<object?,CultureInfo,string?>? formatter, Func<object?,CultureInfo,string?>? standardFormatter)
        => new(true,null,structural:structural,hasScalarFormatter:formatter is not null,
            scalarFormatter:formatter,scalarStandardFormatter:standardFormatter);

    /// <summary>生成専用。宣言メンバーの構造スキーマを構築します。</summary>
    /// <param name="members">宣言メンバーの記述子。</param>
    public static GeneratedSchema<T> Object(params GeneratedMember<T>[] members)
        => new(false,(GeneratedMember<T>[])members.Clone());
    /// <summary>生成専用。未対応の構造スキーマを表します。</summary>
    public static GeneratedSchema<T> Unavailable() => new(false,null);
    internal static GeneratedSchema<T> FromBinder(Func<GeneratedPlanContext,GeneratedAddress,GeneratedPlan<T>> binder)
        => new(false,null,binder);
    internal IKeyAccessorSource<T> KeyAccessors()=>members is not null?new GeneratedKeyAccessors<T>(members):
        structural?.Invoke().KeyAccessors()??new GeneratedKeyAccessors<T>([]);

    /// <summary>生成専用。元の検査ツリーを取得します。</summary>
    /// <param name="value">対象値。</param>
    /// <param name="options">比較設定。nullは既定。</param>
    public InspectionNode Inspect(T value, InspectionConfiguration? options = null)
        => (options is null ? defaultPlan.Value : GetPlan(options))
            .InspectNode(value, new TraversalState(true), PathSegment.Root.Instance);

    /// <summary>左右のドメインオブジェクトの構造と差分を取得します。</summary>
    public Comparison Compare(T before, T after, InspectionConfiguration? options = null)
    {
        var plan = options is null ? defaultPlan.Value : GetPlan(options);
        return new(() => plan.InspectNode(before, new TraversalState(true), PathSegment.Root.Instance),
            () => plan.InspectNode(after, new TraversalState(true), PathSegment.Root.Instance),
            !typeof(T).IsValueType && ReferenceEquals(before, after));
    }

    /// <summary>入力値を読まずに宣言型の実効カタログを構築します。</summary>
    public FieldCatalog<T> CreateFieldCatalog(CatalogId id, InspectionConfiguration? options = null)
        => new(id, metadata => CreateCatalogPlan(options, metadata));

    internal CatalogPlan<T> CreateCatalogPlan(InspectionConfiguration? options=null, CatalogMetadata? metadata=null)
    {
        var plan=options is null ? defaultPlan.Value : GetPlan(options);
        return new(plan.DescribeCatalog(),value=>plan.InspectNode(value,new TraversalState(true),PathSegment.Root.Instance),metadata,FiniteDefinition);
    }

    private GeneratedPlan<T> GetPlan(InspectionConfiguration options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.GetPlan(this,()=>Bind(new GeneratedPlanContext(options),default));
    }

    internal GeneratedPlan<T> Bind(GeneratedPlanContext context,GeneratedAddress address)
    {
        return context.Bind(this,address,()=>
        {
            var decomposition=context.Rule(typeof(T),address,OptionAxis.Decomposition);
            var equality=(EqualityRule<T>?)context.Rule(typeof(T),address,OptionAxis.Equality);
            if(decomposition is Decomposition.Atomic||scalar&&decomposition is not Decomposition.Structural)
            {
                if(context.HasMemberRule(address,OptionAxis.Identity))
                    throw new InvalidOperationException("Sequence identity override cannot be applied to an atomic collection.");
                var comparer=equality?.Comparer??EqualityComparer<T>.Default;
                var policy=equality?.Policy;
                InspectionNode InspectScalarNode(T value, TraversalState state, PathSegment segment)
                    => new InspectionNode.Scalar(segment,value,policy ?? InspectionEquality<T>.Default,
                        scalarFormatter,scalarStandardFormatter);
                bool? ScalarEquals(T a,T b)
                    => a is null || b is null ? a is null && b is null : comparer.Equals(a,b);
                return new GeneratedPlan<T>(InspectScalarNode,()=>policy is null,()=>policy is {Kind:not EqualityPolicyKind.Default}?policy:null,ScalarEquals,
                    IsScalar:static ()=>true,Catalog:static ()=>new(typeof(T),CatalogKind.Scalar));
            }
            if(scalar&&decomposition is Decomposition.Structural)
            {
                if(equality is not null||hasScalarFormatter)
                    throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
                if(structural is null)
                    throw new NotSupportedException($"No generated structural descriptor for {typeof(T)}.");
                return structural().Bind(context,address);
            }
            if(binder is not null)
            {
                if(decomposition is Decomposition.Structural)
                    throw new NotSupportedException("Explicit structural override on this generated shape is not supported.");
                if(equality is not null)
                    throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");
                return binder(context,address);
            }
            if(members is null)
                throw new NotSupportedException($"Configured generated inspection cannot expand {typeof(T)} with this schema.");
            if(equality is not null)
                throw new InvalidOperationException("Scalar equality or formatting requires scalar decomposition.");

            context.ValidateMembers(typeof(T),members.Select(m=>m.Address));
            var bound=members.Select(m=>m.Bind(context)).OfType<BoundGeneratedMember<T>>().ToArray();
            if(bound.Select(m=>m.Name.Id).Distinct(StringComparer.Ordinal).Count()!=bound.Length)
                throw new InvalidOperationException("Duplicate inspection member ID.");
            bool trackReference=!typeof(T).IsValueType && !FiniteDefinition;
            var v3Bound = bound.Select(member => (Member: member, Segment: member.Name)).ToArray();
            var memberNames = v3Bound.Select(entry=>entry.Segment).ToImmutableArray();
            InspectionNode InspectNode(T value, TraversalState state, PathSegment segment)
            {
                if (value is null) return InspectionNode.Scalar.Create(segment, value);
                state.Enter(value, trackReference);
                try
                {
                    if(state.Deferred)
                    {
                        var ancestry=state.ForkForChild();
                        return InspectionNode.Group.DeferredObject(segment,memberNames,
                            i=>v3Bound[i].Member.InspectNode(value,ancestry.ForkForChild(),v3Bound[i].Segment),
                            typeof(T));
                    }
                    var children = ImmutableArray.CreateBuilder<InspectionNode>(v3Bound.Length);
                    foreach (var entry in v3Bound)
                        children.Add(entry.Member.InspectNode(value, state, entry.Segment));
                    return new InspectionNode.Group(segment, GroupKind.Object, children.MoveToImmutable(), declaredType: typeof(T));
                }
                finally { state.Exit(value, trackReference); }
            }
            var rowPlan = new Lazy<TypedRowPlan<T>>(() => new(InspectNode,
                bound.Select(m=>new TypedRowMember<T>(m.Name,m.IsScalar,m.CreateColumn,m.Getter)).ToArray()));
            return new GeneratedPlan<T>(InspectNode,RowPlan:()=>rowPlan.Value,
                Catalog:()=>new(typeof(T),CatalogKind.Object,
                    bound.Select(m=>new CatalogMember(m.Name,m.Catalog,m.FieldId)).ToArray()));
        });
    }
}

/// <summary>生成専用の宣言メンバー記述子。利用者による直接構築は想定しません。</summary>
/// <typeparam name="T">メンバーを宣言する型。</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class GeneratedMember<T>
{
    private protected GeneratedMember() { }
    internal abstract GeneratedAddress Address { get; }
    internal abstract object Getter { get; }
    internal abstract Func<object?,CultureInfo,string?>? KeyFormatter { get; }
    internal abstract BoundGeneratedMember<T>? Bind(GeneratedPlanContext context);

    /// <summary>生成専用。宣言メンバーの記述子を構築します。</summary>
    /// <typeparam name="TValue">メンバーの宣言型。</typeparam>
    /// <param name="name">元の比較用メンバーセグメント。</param>
    /// <param name="getter">安定した読み取り関数。</param>
    /// <param name="schema">メンバーのスキーマ。</param>
    /// <param name="ignored">既定の比較除外。</param>
    /// <param name="field">フィールドかどうか。</param>
    /// <param name="keyFormatter">キーに用いる既定書式。</param>
    /// <param name="fieldId">論理項目の明示 ID。省略時は自動生成。</param>
    public static GeneratedMember<T> Create<TValue>(PathSegment.Member name,Func<T,TValue> getter,
        Func<GeneratedSchema<TValue>> schema,bool ignored=false,bool field=false,
        Func<object?,CultureInfo,string?>? keyFormatter=null, string? fieldId=null)
        => new TypedGeneratedMember<T,TValue>(name,getter,schema,ignored,field,keyFormatter,fieldId);
}

internal sealed class TypedGeneratedMember<T,TValue>(PathSegment.Member name,Func<T,TValue> getter,
    Func<GeneratedSchema<TValue>> schema,bool ignored,bool isField,
    Func<object?,CultureInfo,string?>? keyFormatter, string? fieldId):GeneratedMember<T>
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
        var resolved=name;
        return new(resolved,(value,state,segment)=>plan.InspectNode(getter(value),state,segment),
            ()=>plan.IsScalar?.Invoke()==true,
            rows=>new TypedColumn<T,TValue>(getter,plan,plan.ScalarEquals!,
                value=>plan.InspectNode(value,new TraversalState(),resolved),rows),getter,plan.DescribeCatalog,fieldId);
    }
}

internal sealed record BoundGeneratedMember<T>(PathSegment.Member Name,
    Func<T,TraversalState,PathSegment,InspectionNode> InspectNode,
    Func<bool> IsScalar, Func<IReadOnlyList<T>,ITypedColumn> CreateColumn,Delegate Getter,Func<CatalogShape> Catalog,string? FieldId);

internal sealed record GeneratedPlan<T>(Func<T,TraversalState,PathSegment,InspectionNode> InspectNode,
    Func<bool>? NativeScalar = null, Func<IInspectionEquality?>? ScalarPolicy = null,
    Func<T,T,bool?>? ScalarEquals = null, Func<bool>? IsScalar=null,
    Func<TypedRowPlan<T>?>? RowPlan=null,Func<CatalogShape>? Catalog=null)
{
    internal CatalogShape DescribeCatalog()=>Catalog?.Invoke()??new(typeof(T),CatalogKind.Unsupported);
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

internal sealed class GeneratedPlanContext(InspectionConfiguration options)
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
        var slot=new GeneratedPlan<T>((v,s,segment)=>target!.InspectNode(v,s,segment),()=>target!.UsesNativeScalarEquality,()=>target!.ExplicitScalarPolicy,(a,b)=>target!.ScalarEquals?.Invoke(a,b),
            ()=>target!.IsScalar?.Invoke()==true,()=>target!.RowPlan?.Invoke(),()=>target!.DescribeCatalog());
        plans.Add(key,slot);
        depth++;
        try { target=build();return slot; }
        finally { depth--; }
    }
}
