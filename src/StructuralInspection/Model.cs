using System.Globalization;

namespace StructuralInspection;

/// <summary>宣言型のInspect・Diff・Compare拡張メソッドを生成します。</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class GenerateInspectionAttribute : Attribute;
/// <summary>宣言メンバーの既定表示リソース型とキー命名規則を指定します。</summary>
/// <param name="resourceType">既定のリソース型。</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Enum, Inherited = false)]
public sealed class PresentationResourceAttribute(Type resourceType) : Attribute
{
    /// <summary>既定の表示リソース型。</summary>
    public Type ResourceType { get; } = resourceType ?? throw new ArgumentNullException(nameof(resourceType));
    /// <summary>リソースキーの命名パターン。</summary>
    public string KeyPattern { get; set; } = ResourceKeyPattern.Default;
}

/// <summary>個別の表示リソースキーを指定し、既定リソース型を上書きできます。</summary>
/// <param name="key">リソースキー。</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class PresentationResourceKeyAttribute(string key) : Attribute
{
    /// <summary>表示リソースの明示キー。</summary>
    public string Key { get; } = key;
    /// <summary>既定のリソース型を上書きする任意の型。</summary>
    public Type? ResourceType { get; set; }
}

/// <summary>コレクション要素を照合するキーとして直接メンバーを指定します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionKeyAttribute : Attribute;
/// <summary>メンバーを元の検査・比較対象から除外します。投影で復元できません。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionIgnoreAttribute : Attribute;

/// <summary>比較対象を維持したまま、既定の出力からメンバーを除外します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class ProjectionIgnoreAttribute : Attribute;

/// <summary>Objectの子を親のObjectへ昇格します。nullは出力せず、空Groupは保持します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class ProjectionFlattenAttribute : Attribute
{
    /// <summary>昇格する子の表示名に元メンバーの表示名を連結するかを指定します。既定値はfalseです。</summary>
    public bool ComposeName { get; set; }

    /// <summary>名前を連結する場合の区切り文字です。既定値はピリオドです。</summary>
    public string Separator { get; set; } = ".";
    /// <summary>名前合成区切りのリソースキー。未定義時はSeparatorへフォールバックします。</summary>
    public string? SeparatorResourceKey { get; set; }
    /// <summary>区切りのリソース型。省略時は宣言型またはアセンブリのPresentationResourceを利用します。</summary>
    public Type? SeparatorResourceType { get; set; }
}

/// <summary>キー付きシーケンスを、比較用Identityを維持したまま表示位置で連番化します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class ProjectionAsListAttribute : Attribute;
/// <summary>構造を展開せず宣言型のScalarとして比較します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionAtomicAttribute : Attribute;
/// <summary>対応する宣言型の構造展開を明示します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionStructuralAttribute : Attribute;
/// <summary>メンバーの比較用IDを明示します。表示名とは独立です。</summary>
/// <param name="id">非空の比較用ID。</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionIdAttribute(string id) : Attribute
{
    /// <summary>比較用ID。</summary>
    public string Id { get; } = id;
}

/// <summary>Explicit scope of a property-level presentation override.</summary>
public enum PresentationFormatTarget
{
    /// <summary>対象の値。</summary>
    Value,
    /// <summary>コレクション要素。</summary>
    Element,
    /// <summary>コレクションキー。</summary>
    Key
}

/// <summary>表示専用の型付きFormatterを指定します。比較には影響しません。</summary>
/// <param name="formatterType">IPresentationFormatterを実装する型。</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class PresentationFormatterAttribute(Type formatterType) : Attribute
{
    /// <summary>Formatterの型。</summary>
    public Type FormatterType { get; } = formatterType;
    /// <summary>値・要素・キーのいずれを表示するか。</summary>
    public PresentationFormatTarget Target { get; set; }
}

/// <summary>型付きの静的表示書式契約。比較用の値や同一性は変更しません。</summary>
/// <typeparam name="T">対象の宣言型。</typeparam>
public interface IPresentationFormatter<T>
{
    /// <summary>表示文字列を生成します。nullを返すと標準表示になります。</summary>
    /// <param name="value">元の値。</param>
    /// <param name="culture">数値等の書式カルチャ。</param>
    static abstract string? Format(T value, CultureInfo culture);
}

internal static class DisplayFormatting
{
    internal static string Format(object? value, CultureInfo culture)
        => value switch
        {
            null => "(null)",
            double x => x.ToString("R", culture),
            float x => x.ToString("R", culture),
            Half x => x.ToString("R", culture),
            decimal x => x.ToString("G", culture),
            DateTime x => x.ToString("O", culture),
            DateTimeOffset x => x.ToString("O", culture),
            DateOnly x => x.ToString("O", culture),
            TimeOnly x => x.ToString("O", culture),
            TimeSpan x => x.ToString("c", culture),
            Guid x => x.ToString("D"),
            IFormattable x => x.ToString(null, culture) ?? "",
            _ => value.ToString() ?? ""
        };
}
/// <summary>表示操作で使う数値・日時のカルチャとUIリソースのカルチャ。</summary>
public sealed record PresentationContext
{
    /// <summary>数値・日時などの読み取り専用カルチャ。</summary>
    public CultureInfo Culture { get; }
    /// <summary>表示リソース用の読み取り専用カルチャ。</summary>
    public CultureInfo UICulture { get; }

    /// <summary>表示カルチャとリソースカルチャを指定します。</summary>
    /// <param name="culture">書式カルチャ。</param>
    /// <param name="uiCulture">リソースカルチャ。</param>
    public PresentationContext(CultureInfo culture,CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);
        Culture=CultureInfo.ReadOnly(culture);
        UICulture=CultureInfo.ReadOnly(uiCulture);
    }

    /// <summary>呼び出し時の現在カルチャとUIカルチャから表示コンテキストを取得します。</summary>
    public static PresentationContext Current => new(CultureInfo.CurrentCulture,CultureInfo.CurrentUICulture);
    /// <summary>両方のカルチャを同一指定したコンテキストを作成します。</summary>
    /// <param name="culture">書式およびリソース用カルチャ。</param>
    public static PresentationContext ForCulture(CultureInfo culture)=>new(culture,culture);
}

/// <summary>Scalar変更の左右の表示文字列。</summary>
public sealed record ScalarChangeDisplay
{
    internal ScalarChangeDisplay(string before,string after)
    { Before=before; After=after; }
    /// <summary>変更前の表示文字列。</summary>
    public string Before { get; }
    /// <summary>変更後の表示文字列。</summary>
    public string After { get; }

    /// <summary>変更前後の表示文字列が序数比較で一致するか判定します。</summary>
    public bool HasDisplayCollision=>StringComparer.Ordinal.Equals(Before,After);
}
