using System.Collections.Immutable;
using System.Linq.Expressions;

namespace StructuralInspection;

/// <summary>比較結果を変更せずに出力構造を変換する不変設定です。</summary>
// A builder holds one sparse override per scope; each operation owns an axis.
public sealed class ProjectionOptions
{
    internal ProjectionRules Rules { get; }
    internal ProjectionOptions(ProjectionRules rules) => Rules=rules;
    public static ProjectionOptions Empty { get; } = new(ProjectionRules.Empty);
    public static ProjectionOptionsBuilder CreateBuilder() => new();
}

public sealed class ProjectionOptionsBuilder
{
    private readonly Dictionary<Type,ProjectionOverride> types=[];
    private readonly Dictionary<(Type,string),ProjectionOverride> members=[];
    private readonly Dictionary<InspectionPath,ProjectionOverride> paths=[];
    private bool useDefaults=true;

    public ProjectionOptionsBuilder UseDefaults(bool enabled)
    {
        useDefaults=enabled;
        return this;
    }

    public ProjectionTypeOptions<T> For<T>() => new(this);
    public ProjectionScopeOptions At(InspectionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new(update=>Update(paths,path,update));
    }

    public ProjectionOptions Build() => new(new(types.ToImmutableDictionary(),
        members.ToImmutableDictionary(),paths.ToImmutableDictionary(),useDefaults));

    internal void UpdateType(Type type,Func<ProjectionOverride,ProjectionOverride> update)
        => Update(types,type,update);
    internal void UpdateMember(Type declaringType,string name,Func<ProjectionOverride,ProjectionOverride> update)
        => Update(members,(declaringType,name),update);

    private static void Update<TKey>(Dictionary<TKey,ProjectionOverride> rules,TKey key,
        Func<ProjectionOverride,ProjectionOverride> update) where TKey:notnull
    {
        var previous=rules.TryGetValue(key,out var rule)?rule:new ProjectionOverride();
        rules[key]=update(previous);
    }
}

public class ProjectionScopeOptions
{
    private readonly Action<Func<ProjectionOverride,ProjectionOverride>> update;
    internal ProjectionScopeOptions(Action<Func<ProjectionOverride,ProjectionOverride>> update) => this.update=update;
    private static InvalidOperationException Conflict(string axis) => new($"Conflicting projection {axis} rules in the same scope.");

    public ProjectionScopeOptions Ignore()=>Inclusion(true);
    public ProjectionScopeOptions Include()=>Inclusion(false);

    private ProjectionScopeOptions Inclusion(bool ignore)
    {
        update(r=>r.Ignore is bool old && old!=ignore
            ? throw Conflict("inclusion") : r with {Ignore=ignore});
        return this;
    }

    public ProjectionScopeOptions Order(int? order)
    {
        update(r=>(r.Order.HasValue||r.ClearOrder) &&
            (r.Order!=order||r.ClearOrder!=(order is null))
            ? throw Conflict("order") : r with {Order=order,ClearOrder=order is null});
        return this;
    }

    public ProjectionScopeOptions Flatten(bool enabled=true,bool composeName=false,string separator=".")
    {
        ArgumentNullException.ThrowIfNull(separator);
        // Disabling flatten leaves the name-composition axes alone.
        update(r=>(r.Flatten.HasValue && r.Flatten!=enabled) ||
            (enabled && ((r.ComposeName.HasValue && r.ComposeName!=composeName) ||
                         (r.Separator is not null && r.Separator!=separator)))
            ? throw Conflict("flatten") : r with
            {
                Flatten=enabled,
                ComposeName=enabled?composeName:r.ComposeName,
                Separator=enabled?separator:r.Separator
            });
        return this;
    }

    public ProjectionScopeOptions AsList()=>Shape(ProjectionShape.AsList);
    public ProjectionScopeOptions AsEntries()=>Shape(ProjectionShape.AsEntries);
    public ProjectionScopeOptions OriginalShape()=>Shape(ProjectionShape.Original);

    private ProjectionScopeOptions Shape(ProjectionShape shape)
    {
        update(r=>r.Shape.HasValue && r.Shape!=shape
            ? throw Conflict("shape") : r with {Shape=shape});
        return this;
    }

    public ProjectionScopeOptions DisplayKey(DisplayKeyKind kind,string? memberId=null)
    {
        if(!Enum.IsDefined(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        if(kind==DisplayKeyKind.Member?string.IsNullOrWhiteSpace(memberId):memberId is not null)
            throw new ArgumentException("Only the member display-key kind requires a nonempty inspection member ID.",nameof(memberId));
        var key=new DisplayKeyRule(kind,memberId);
        update(r=>r.ClearDisplayKey || r.DisplayKey is not null && r.DisplayKey!=key
            ? throw Conflict("display key") : r with {DisplayKey=key});
        return this;
    }

    public ProjectionScopeOptions ResetDisplayKey()
    {
        update(r=>r.DisplayKey is not null
            ? throw Conflict("display key") : r with {ClearDisplayKey=true});
        return this;
    }
}

public sealed class ProjectionTypeOptions<T> : ProjectionScopeOptions
{
    private readonly ProjectionOptionsBuilder builder;
    internal ProjectionTypeOptions(ProjectionOptionsBuilder builder)
        : base(update=>builder.UpdateType(typeof(T),update)) => this.builder=builder;
    public ProjectionScopeOptions Member<TValue>(Expression<Func<T,TValue>> selector)
    {
        var member=InspectionSelector.Resolve(selector);
        return new(update=>builder.UpdateMember(member.DeclaringType!,member.Name,update));
    }
}
