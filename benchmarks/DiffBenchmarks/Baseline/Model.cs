using System.Collections.Immutable;
using System.Globalization;

namespace StructuralInspectionBaseline;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class GenerateInspectionAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property)]
public sealed class InspectionKeyAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property)]
public sealed class InspectionIgnoreAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class InspectionAtomicAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property)]
public sealed class InspectionIdAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}

public abstract record PathSegment
{
    public virtual string GetDisplayName() => GetDisplayName(CultureInfo.CurrentUICulture);
    public virtual string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return ToString() ?? "";
    }
}
/// <summary>Language-independent member identity with an optional generated display-name accessor.</summary>
public sealed record Member(string Id) : PathSegment
{
    private readonly Func<string?>? displayName;
    private readonly Func<CultureInfo, string?>? localizedDisplayName;

    public Member(string id, Func<string?> displayName) : this(id)
        => this.displayName = displayName ?? throw new ArgumentNullException(nameof(displayName));

    /// <summary>Resolves the name at display time, using the resource accessor's current UI culture.</summary>
    public override string GetDisplayName() => displayName?.Invoke() ?? Id;

    public Member(string id, Func<string?> displayName, Func<CultureInfo, string?> localizedDisplayName)
        : this(id, displayName)
        => this.localizedDisplayName = localizedDisplayName ?? throw new ArgumentNullException(nameof(localizedDisplayName));

    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return localizedDisplayName is null ? GetDisplayName() : localizedDisplayName(culture) ?? Id;
    }

    // Presentation metadata must not affect identity, equality, or path hashing.
    public bool Equals(Member? other) => other is not null && StringComparer.Ordinal.Equals(Id, other.Id);
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);
}
public sealed record Element(object Key) : PathSegment
{
    private readonly Func<object?, CultureInfo, string?>? formatter;

    public Element(object key, Func<object?, CultureInfo, string?> formatter) : this(key)
        => this.formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return formatter?.Invoke(Key, culture) ?? DisplayFormatting.Format(Key, culture);
    }

    public bool Equals(Element? other) => other is not null && EqualityComparer<object>.Default.Equals(Key, other.Key);
    public override int GetHashCode() => EqualityComparer<object>.Default.GetHashCode(Key);
}
public sealed record Index(int Position) : PathSegment
{
    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Position.ToString(culture);
    }
}

public enum GroupKind { Record, Sequence, Map, Set }
public abstract record ValueTree;
public sealed record Scalar(object? Value) : ValueTree
{
    private readonly Func<object?, CultureInfo, string?>? formatter;

    public Scalar(object? value, Func<object?, CultureInfo, string?> formatter) : this(value)
        => this.formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

    public string GetDisplayValue() => GetDisplayValue(CultureInfo.CurrentUICulture);

    public string GetDisplayValue(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return formatter?.Invoke(Value, culture) ?? DisplayFormatting.Format(Value, culture);
    }

    public bool Equals(Scalar? other) => other is not null && EqualityComparer<object?>.Default.Equals(Value, other.Value);
    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
}

internal static class DisplayFormatting
{
    internal static string Format(object? value, CultureInfo culture)
        => value is null ? "(null)" :
            value is IFormattable formattable ? formattable.ToString(null, culture) ?? "" :
            value.ToString() ?? "";
}
public sealed record Group(GroupKind Kind, ImmutableArray<NamedValue> Children) : ValueTree;
public sealed record NamedValue(PathSegment Name, ValueTree Value);

public enum ChangeKind { Added, Removed, Modified, Reordered }

/// <summary>Path is leaf-first. Null Before/After denotes absence; Scalar(null) denotes a null value.</summary>
public sealed record Change(
    ChangeKind Kind,
    ImmutableStack<PathSegment> Path,
    ValueTree? Before,
    ValueTree? After,
    int? BeforeIndex = null,
    int? AfterIndex = null);

public static class InspectionPath
{
    public static ImmutableArray<PathSegment> RootFirst(this ImmutableStack<PathSegment> path)
        => path.Reverse().ToImmutableArray();

    public static bool ContentEquals(this ImmutableStack<PathSegment> left, ImmutableStack<PathSegment> right)
        => ReferenceEquals(left, right) || left.SequenceEqual(right);
}
