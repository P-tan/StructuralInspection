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
        paths.ToImmutableDictionary(),useDefaults));

    internal void UpdateType(Type type,Func<PresentationOverride,PresentationOverride> update)
        =>Update(types,type,update);
    internal void UpdateMember(Type type,string member,Func<PresentationOverride,PresentationOverride> update)
        =>Update(members,(type,member),update);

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
        return new(update=>builder.UpdateMember(member.DeclaringType!,member.Name,update));
    }
}

internal sealed class PresentationMemberOptions<TValue>(Action<Func<PresentationOverride,PresentationOverride>> update)
    : PresentationScopeOptions(update)
{
    internal PresentationScopeOptions Formatter(Func<TValue,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);
}
