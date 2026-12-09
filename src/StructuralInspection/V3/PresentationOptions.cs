using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;

namespace StructuralInspection;

// Candidate API; kept internal until the full presentation contract is agreed.
// All callbacks are evaluated at the presentation boundary, not during Inspect.
internal sealed class PresentationOptions
{
    internal PresentationRules Rules { get; }
    internal PresentationOptions(PresentationRules rules) => Rules=rules;
    internal static PresentationOptions Empty { get; } = new(PresentationRules.Empty);
    internal static PresentationOptionsBuilder CreateBuilder()=>new();
}

internal sealed class PresentationOptionsBuilder
{
    private readonly Dictionary<Type,PresentationOverride> types=[];
    private readonly Dictionary<(Type,string),PresentationOverride> members=[];
    private readonly Dictionary<InspectionPath,PresentationOverride> paths=[];
    private readonly Dictionary<(Type,string),PresentationOverride> elements=[];
    private readonly Dictionary<(Type,string),PresentationOverride> keys=[];
    private bool useDefaults=true;

    internal PresentationOptionsBuilder UseDefaults(bool enabled)
    {
        useDefaults=enabled;
        return this;
    }

    internal PresentationTypeOptions<T> For<T>()=>new(this);
    internal PresentationScopeOptions At(InspectionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new(update=>Update(paths,path,update));
    }

    internal PresentationOptions Build()=>new(new(types.ToImmutableDictionary(),members.ToImmutableDictionary(),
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

internal class PresentationScopeOptions(Action<Func<PresentationOverride,PresentationOverride>> update)
{
    private static InvalidOperationException Conflict(string axis)=>new($"Conflicting presentation {axis} rules in the same scope.");

    internal PresentationScopeOptions DisplayName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Label(_=>name);
    }

    internal PresentationScopeOptions Label(Func<CultureInfo,string?> label)
    {
        ArgumentNullException.ThrowIfNull(label);
        update(r=>r.Label is not null?throw Conflict("label"):r with {Label=label});
        return this;
    }

    internal PresentationScopeOptions Formatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.Formatter is not null?throw Conflict("value formatter"):
            r with {Formatter=(v,c)=>format((T)v!,c),FormatterType=typeof(T)});
        return this;
    }

    internal PresentationScopeOptions KeyFormatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.KeyFormatter is not null?throw Conflict("key formatter"):
            r with {KeyFormatter=(v,c)=>format((T)v!,c),KeyFormatterType=typeof(T)});
        return this;
    }

    internal PresentationScopeOptions UseDefaultLabel(bool enabled)
    {
        update(r=>r.UseDefaultLabel is bool old && old!=enabled?throw Conflict("default label"):
            r with {UseDefaultLabel=enabled});
        return this;
    }

    internal PresentationScopeOptions UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled?throw Conflict("default value formatter"):
            r with {UseDefaultFormatter=enabled});
        return this;
    }

    internal PresentationScopeOptions UseDefaultKeyFormatter(bool enabled)
    {
        update(r=>r.UseDefaultKeyFormatter is bool old && old!=enabled?throw Conflict("default key formatter"):
            r with {UseDefaultKeyFormatter=enabled});
        return this;
    }
}

internal sealed class PresentationTypeOptions<T>(PresentationOptionsBuilder builder)
    : PresentationScopeOptions(update=>builder.UpdateType(typeof(T),update))
{
    internal PresentationScopeOptions Formatter(Func<T,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    internal PresentationMemberOptions<TValue> Member<TValue>(Expression<Func<T,TValue>> selector)
    {
        var member=InspectionSelector.Resolve(selector);
        return new(builder,member.DeclaringType!,member.Name);
    }
}

internal sealed class PresentationMemberOptions<TValue>(PresentationOptionsBuilder builder,Type owner,string member)
    : PresentationScopeOptions(update=>builder.UpdateMember(owner,member,update))
{
    internal PresentationScopeOptions Formatter(Func<TValue,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    internal PresentationCollectionScope<TElement> Elements<TElement>()
    {
        var declared=typeof(TValue);
        bool map=declared.GetInterfaces().Append(declared).Any(t=>t.IsGenericType &&
            t.GetGenericTypeDefinition()==typeof(IReadOnlyDictionary<,>) &&
            t.GetGenericArguments()[1]==typeof(TElement));
        if(!map && !typeof(IReadOnlyCollection<TElement>).IsAssignableFrom(declared))
            throw new ArgumentException("The member must declare a compatible collection element type.");
        return new(update=>builder.UpdateElement(owner,member,update));
    }

    // Computed sequence keys are established by InspectionOptions and may
    // differ from the element type; validate the effective key type at display.
    internal PresentationCollectionScope<TKey> Keys<TKey>()
        =>new(update=>builder.UpdateKey(owner,member,update));
}

internal sealed class PresentationCollectionScope<T>(Action<Func<PresentationOverride,PresentationOverride>> update)
{
    internal PresentationCollectionScope<T> Formatter(Func<T,CultureInfo,string?> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        update(r=>r.Formatter is not null
            ? throw new InvalidOperationException("Conflicting collection presentation formatters.")
            : r with { Formatter=(v,c)=>formatter((T)v!,c),FormatterType=typeof(T) });
        return this;
    }

    internal PresentationCollectionScope<T> UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled
            ? throw new InvalidOperationException("Conflicting collection default formatter rules.")
            : r with {UseDefaultFormatter=enabled});
        return this;
    }
}
