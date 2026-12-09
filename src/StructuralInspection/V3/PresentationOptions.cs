using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;

namespace StructuralInspection;

/// <summary>比較や投影を変更せずに書式と表示名を設定する不変設定です。</summary>
// All callbacks are evaluated at the presentation boundary, not during Inspect.
public sealed class PresentationOptions
{
    internal PresentationRules Rules { get; }
    internal PresentationOptions(PresentationRules rules) => Rules=rules;
    public static PresentationOptions Empty { get; } = new(PresentationRules.Empty);
    public static PresentationOptionsBuilder CreateBuilder()=>new();
}

public sealed class PresentationOptionsBuilder
{
    private readonly Dictionary<Type,PresentationOverride> types=[];
    private readonly Dictionary<(Type,string),PresentationOverride> members=[];
    private readonly Dictionary<InspectionPath,PresentationOverride> paths=[];
    private readonly Dictionary<(Type,string),PresentationOverride> elements=[];
    private readonly Dictionary<(Type,string),PresentationOverride> keys=[];
    private bool useDefaults=true;

    public PresentationOptionsBuilder UseDefaults(bool enabled)
    {
        useDefaults=enabled;
        return this;
    }

    public PresentationTypeOptions<T> For<T>()=>new(this);
    public PresentationScopeOptions At(InspectionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new(update=>Update(paths,path,update));
    }

    public PresentationOptions Build()=>new(new(types.ToImmutableDictionary(),members.ToImmutableDictionary(),
        paths.ToImmutableDictionary(),useDefaults,elements.ToImmutableDictionary(),keys.ToImmutableDictionary()));

    internal void UpdateType(Type type,Func<PresentationOverride,PresentationOverride> update)
        =>Update(types,type,update);
    internal void UpdateMember(Type type,string member,Func<PresentationOverride,PresentationOverride> update)
        =>Update(members,(type,member),update);

    internal void UpdateElement(Type type,string member,Func<PresentationOverride,PresentationOverride> update)
        =>Update(elements,(type,member),update);
    internal void UpdateKey(Type type,string member,Func<PresentationOverride,PresentationOverride> update)
        =>Update(keys,(type,member),update);

    private static void Update<TKey>(Dictionary<TKey,PresentationOverride> rules,TKey key,
        Func<PresentationOverride,PresentationOverride> update) where TKey:notnull
        =>rules[key]=update(rules.TryGetValue(key,out var rule)?rule:new());
}

public class PresentationScopeOptions
{
    private readonly Action<Func<PresentationOverride,PresentationOverride>> update;
    internal PresentationScopeOptions(Action<Func<PresentationOverride,PresentationOverride>> update) => this.update=update;
    private static InvalidOperationException Conflict(string axis)=>new($"Conflicting presentation {axis} rules in the same scope.");

    public PresentationScopeOptions DisplayName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Label(_=>name);
    }

    public PresentationScopeOptions Label(Func<CultureInfo,string?> label)
    {
        ArgumentNullException.ThrowIfNull(label);
        update(r=>r.Label is not null?throw Conflict("label"):r with {Label=label});
        return this;
    }

    public PresentationScopeOptions Formatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.Formatter is not null?throw Conflict("value formatter"):
            r with {Formatter=(v,c)=>format((T)v!,c),FormatterType=typeof(T)});
        return this;
    }

    public PresentationScopeOptions KeyFormatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.KeyFormatter is not null?throw Conflict("key formatter"):
            r with {KeyFormatter=(v,c)=>format((T)v!,c),KeyFormatterType=typeof(T)});
        return this;
    }

    public PresentationScopeOptions UseDefaultLabel(bool enabled)
    {
        update(r=>r.UseDefaultLabel is bool old && old!=enabled?throw Conflict("default label"):
            r with {UseDefaultLabel=enabled});
        return this;
    }

    public PresentationScopeOptions UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled?throw Conflict("default value formatter"):
            r with {UseDefaultFormatter=enabled});
        return this;
    }

    public PresentationScopeOptions UseDefaultKeyFormatter(bool enabled)
    {
        update(r=>r.UseDefaultKeyFormatter is bool old && old!=enabled?throw Conflict("default key formatter"):
            r with {UseDefaultKeyFormatter=enabled});
        return this;
    }
}

public sealed class PresentationTypeOptions<T> : PresentationScopeOptions
{
    private readonly PresentationOptionsBuilder builder;
    internal PresentationTypeOptions(PresentationOptionsBuilder builder)
        : base(update=>builder.UpdateType(typeof(T),update)) => this.builder=builder;
    public PresentationScopeOptions Formatter(Func<T,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    public PresentationMemberOptions<TValue> Member<TValue>(Expression<Func<T,TValue>> selector)
    {
        var member=InspectionSelector.Resolve(selector);
        return new(builder,member.DeclaringType!,member.Name);
    }
}

public sealed class PresentationMemberOptions<TValue> : PresentationScopeOptions
{
    private readonly PresentationOptionsBuilder builder;
    private readonly Type owner;
    private readonly string member;
    internal PresentationMemberOptions(PresentationOptionsBuilder builder,Type owner,string member)
        : base(update=>builder.UpdateMember(owner,member,update))
    { this.builder=builder;this.owner=owner;this.member=member; }
    public PresentationScopeOptions Formatter(Func<TValue,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    // Validate the effective declared element/key type when the matching
    // original child is rendered. This avoids interface discovery and is
    // compatible with Native AOT, custom collection descriptors and computed keys.
    public PresentationCollectionScope<TElement> Elements<TElement>()
        =>new(update=>builder.UpdateElement(owner,member,update));

    // Computed sequence keys are established by InspectionOptions and may
    // differ from the element type; validate the effective key type at display.
    public PresentationCollectionScope<TKey> Keys<TKey>()
        =>new(update=>builder.UpdateKey(owner,member,update));
}

public sealed class PresentationCollectionScope<T>
{
    private readonly Action<Func<PresentationOverride,PresentationOverride>> update;
    internal PresentationCollectionScope(Action<Func<PresentationOverride,PresentationOverride>> update) => this.update=update;
    public PresentationCollectionScope<T> Formatter(Func<T,CultureInfo,string?> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        update(r=>r.Formatter is not null
            ? throw new InvalidOperationException("Conflicting collection presentation formatters.")
            : r with { Formatter=(v,c)=>formatter((T)v!,c),FormatterType=typeof(T) });
        return this;
    }

    public PresentationCollectionScope<T> UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled
            ? throw new InvalidOperationException("Conflicting collection default formatter rules.")
            : r with {UseDefaultFormatter=enabled});
        return this;
    }
}
