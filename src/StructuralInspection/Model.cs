using System.Globalization;

namespace StructuralInspection;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class GenerateInspectionAttribute : Attribute;
/// <summary>Default display resource type and key pattern for declared members.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Enum, Inherited = false)]
public sealed class PresentationResourceAttribute(Type resourceType) : Attribute
{
    public Type ResourceType { get; } = resourceType ?? throw new ArgumentNullException(nameof(resourceType));
    public string KeyPattern { get; set; } = ResourceKeyPattern.Default;
}

/// <summary>Explicit display resource key, optionally overriding the default resource type.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class PresentationResourceKeyAttribute(string key) : Attribute
{
    public string Key { get; } = key;
    public Type? ResourceType { get; set; }
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionKeyAttribute : Attribute;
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
}

/// <summary>キー付きシーケンスを、比較用Identityを維持したまま表示位置で連番化します。</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class ProjectionAsListAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionAtomicAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionStructuralAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionIdAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}

/// <summary>Explicit scope of a property-level presentation override.</summary>
public enum PresentationFormatTarget { Value, Element, Key }

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class PresentationFormatterAttribute(Type formatterType) : Attribute
{
    public Type FormatterType { get; } = formatterType;
    public PresentationFormatTarget Target { get; set; }
}

/// <summary>Statically dispatched presentation policy. Returning null selects standard display.</summary>
public interface IPresentationFormatter<T>
{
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
/// <summary>Explicit number/date and UI resource cultures, captured at the display boundary.</summary>
public sealed record PresentationContext
{
    public CultureInfo Culture { get; }
    public CultureInfo UICulture { get; }

    public PresentationContext(CultureInfo culture,CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);
        Culture=CultureInfo.ReadOnly(culture);
        UICulture=CultureInfo.ReadOnly(uiCulture);
    }

    public static PresentationContext Current => new(CultureInfo.CurrentCulture,CultureInfo.CurrentUICulture);
    public static PresentationContext ForCulture(CultureInfo culture)=>new(culture,culture);
}

public sealed record ScalarChangeDisplay(string Before,string After)
{
    public bool HasDisplayCollision=>StringComparer.Ordinal.Equals(Before,After);
}
