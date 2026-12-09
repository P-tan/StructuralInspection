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
    /// <summary>既定設定を表す不変インスタンス。</summary>
    public static PresentationOptions Empty { get; } = new(PresentationRules.Empty);
    /// <summary>独立した設定Builderを生成します。</summary>
    public static PresentationOptionsBuilder CreateBuilder()=>new();
}

/// <summary>型・メンバー・元パスの表示設定を構築する可変Builder。</summary>
public sealed class PresentationOptionsBuilder
{
    private readonly Dictionary<Type,PresentationOverride> types=[];
    private readonly Dictionary<(Type,string),PresentationOverride> members=[];
    private readonly Dictionary<InspectionPath,PresentationOverride> paths=[];
    private readonly Dictionary<(Type,string),PresentationOverride> elements=[];
    private readonly Dictionary<(Type,string),PresentationOverride> keys=[];
    private bool useDefaults=true;

    /// <summary>属性由来の既定設定を使用するか指定します。</summary>
    /// <param name="enabled">trueなら既定を使用。</param>
    public PresentationOptionsBuilder UseDefaults(bool enabled)
    {
        useDefaults=enabled;
        return this;
    }

    /// <summary>指定した宣言型の設定スコープを取得します。</summary>
    /// <typeparam name="T">対象の宣言型。</typeparam>
    public PresentationTypeOptions<T> For<T>()=>new(this);
    /// <summary>元の比較パスに対する設定スコープを取得します。</summary>
    /// <param name="path">元パス。</param>
    public PresentationScopeOptions At(InspectionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new(update=>Update(paths,path,update));
    }

    /// <summary>現在の設定から独立した不変スナップショットを生成します。</summary>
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

/// <summary>一つの表示スコープを設定します。矛盾する同一軸の設定は拒否します。</summary>
public class PresentationScopeOptions
{
    private readonly Action<Func<PresentationOverride,PresentationOverride>> update;
    internal PresentationScopeOptions(Action<Func<PresentationOverride,PresentationOverride>> update) => this.update=update;
    private static InvalidOperationException Conflict(string axis)=>new($"Conflicting presentation {axis} rules in the same scope.");

    /// <summary>固定表示名を指定します。</summary>
    /// <param name="name">表示名。空文字も許容。</param>
    public PresentationScopeOptions DisplayName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Label(_=>name);
    }

    /// <summary>UICultureに基づく表示名を指定します。</summary>
    /// <param name="label">表示名を返す安定した関数。nullは既定表示。</param>
    public PresentationScopeOptions Label(Func<CultureInfo,string?> label)
    {
        ArgumentNullException.ThrowIfNull(label);
        update(r=>r.Label is not null?throw Conflict("label"):r with {Label=label});
        return this;
    }

    /// <summary>指定宣言型の値Formatterを登録します。</summary>
    /// <typeparam name="T">値の宣言型。</typeparam>
    /// <param name="format">値とCultureから文字列を返す関数。nullは既定書式。</param>
    public PresentationScopeOptions Formatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.Formatter is not null?throw Conflict("value formatter"):
            r with {Formatter=(v,c)=>format((T)v!,c),FormatterType=typeof(T)});
        return this;
    }

    /// <summary>指定宣言型の値Formatterを登録します。</summary>
    /// <typeparam name="T">値の宣言型。</typeparam>
    /// <param name="format">値とCultureから文字列を返す関数。nullは既定書式。</param>
    public PresentationScopeOptions KeyFormatter<T>(Func<T,CultureInfo,string?> format)
    {
        ArgumentNullException.ThrowIfNull(format);
        update(r=>r.KeyFormatter is not null?throw Conflict("key formatter"):
            r with {KeyFormatter=(v,c)=>format((T)v!,c),KeyFormatterType=typeof(T)});
        return this;
    }

    /// <summary>属性由来の表示名を使用するか指定します。</summary>
    /// <param name="enabled">使用する場合true。</param>
    public PresentationScopeOptions UseDefaultLabel(bool enabled)
    {
        update(r=>r.UseDefaultLabel is bool old && old!=enabled?throw Conflict("default label"):
            r with {UseDefaultLabel=enabled});
        return this;
    }

    /// <summary>属性由来・標準型固有のFormatterを使用するか指定します。</summary>
    /// <param name="enabled">使用する場合true。</param>
    public PresentationScopeOptions UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled?throw Conflict("default value formatter"):
            r with {UseDefaultFormatter=enabled});
        return this;
    }

    /// <summary>属性由来・標準型固有のキーFormatterを使用するか指定します。</summary>
    /// <param name="enabled">使用する場合true。</param>
    public PresentationScopeOptions UseDefaultKeyFormatter(bool enabled)
    {
        update(r=>r.UseDefaultKeyFormatter is bool old && old!=enabled?throw Conflict("default key formatter"):
            r with {UseDefaultKeyFormatter=enabled});
        return this;
    }
}

/// <summary>宣言型単位の表示設定。</summary>
/// <typeparam name="T">対象の宣言型。</typeparam>
public sealed class PresentationTypeOptions<T> : PresentationScopeOptions
{
    private readonly PresentationOptionsBuilder builder;
    internal PresentationTypeOptions(PresentationOptionsBuilder builder)
        : base(update=>builder.UpdateType(typeof(T),update)) => this.builder=builder;
    /// <summary>宣言型の値またはキーのFormatterを登録します。</summary>
    /// <param name="formatter">値とCultureから文字列を返す関数。nullは既定書式。</param>
    public PresentationScopeOptions Formatter(Func<T,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    /// <summary>直接の宣言メンバーを設定します。</summary>
    /// <typeparam name="TValue">メンバーの宣言型。</typeparam>
    /// <param name="selector">直接のメンバーを選ぶ式。</param>
    public PresentationMemberOptions<TValue> Member<TValue>(Expression<Func<T,TValue>> selector)
    {
        var member=InspectionSelector.Resolve(selector);
        return new(builder,member.DeclaringType!,member.Name);
    }
}

/// <summary>宣言メンバー単位の表示設定。</summary>
/// <typeparam name="TValue">メンバーの宣言型。</typeparam>
public sealed class PresentationMemberOptions<TValue> : PresentationScopeOptions
{
    private readonly PresentationOptionsBuilder builder;
    private readonly Type owner;
    private readonly string member;
    internal PresentationMemberOptions(PresentationOptionsBuilder builder,Type owner,string member)
        : base(update=>builder.UpdateMember(owner,member,update))
    { this.builder=builder;this.owner=owner;this.member=member; }
    /// <summary>宣言型の値またはキーのFormatterを登録します。</summary>
    /// <param name="formatter">値とCultureから文字列を返す関数。nullは既定書式。</param>
    public PresentationScopeOptions Formatter(Func<TValue,CultureInfo,string?> formatter)
        =>base.Formatter(formatter);

    // Validate the effective declared element/key type when the matching
    // original child is rendered. This avoids interface discovery and is
    // compatible with Native AOT, custom collection descriptors and computed keys.
    /// <summary>コレクションの直下の元要素を設定します。型は評価時に検証します。</summary>
    /// <typeparam name="TElement">要素の宣言型。</typeparam>
    public PresentationCollectionScope<TElement> Elements<TElement>()
        =>new(update=>builder.UpdateElement(owner,member,update));

    // Computed sequence keys are established by InspectionOptions and may
    // differ from the element type; validate the effective key type at display.
    /// <summary>コレクションの直下の元キーを設定します。型は評価時に検証します。</summary>
    /// <typeparam name="TKey">キーの宣言型。</typeparam>
    public PresentationCollectionScope<TKey> Keys<TKey>()
        =>new(update=>builder.UpdateKey(owner,member,update));
}

/// <summary>コレクション直下の要素またはキーの表示設定。</summary>
/// <typeparam name="T">対象の宣言型。</typeparam>
public sealed class PresentationCollectionScope<T>
{
    private readonly Action<Func<PresentationOverride,PresentationOverride>> update;
    internal PresentationCollectionScope(Action<Func<PresentationOverride,PresentationOverride>> update) => this.update=update;
    /// <summary>宣言型の値またはキーのFormatterを登録します。</summary>
    /// <param name="formatter">値とCultureから文字列を返す関数。nullは既定書式。</param>
    public PresentationCollectionScope<T> Formatter(Func<T,CultureInfo,string?> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        update(r=>r.Formatter is not null
            ? throw new InvalidOperationException("Conflicting collection presentation formatters.")
            : r with { Formatter=(v,c)=>formatter((T)v!,c),FormatterType=typeof(T) });
        return this;
    }

    /// <summary>属性由来・標準型固有のFormatterを使用するか指定します。</summary>
    /// <param name="enabled">使用する場合true。</param>
    public PresentationCollectionScope<T> UseDefaultFormatter(bool enabled)
    {
        update(r=>r.UseDefaultFormatter is bool old && old!=enabled
            ? throw new InvalidOperationException("Conflicting collection default formatter rules.")
            : r with {UseDefaultFormatter=enabled});
        return this;
    }
}
