using System.Collections.Immutable;

namespace StructuralInspection;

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

public abstract record PathSegment;
/// <summary>Language-independent member identity with an optional generated display-name accessor.</summary>
public sealed record Member(string Id) : PathSegment
{
    private readonly Func<string?>? displayName;

    public Member(string id, Func<string?> displayName) : this(id)
        => this.displayName = displayName ?? throw new ArgumentNullException(nameof(displayName));

    /// <summary>Resolves the name at display time, using the resource accessor's current UI culture.</summary>
    public string GetDisplayName() => displayName?.Invoke() ?? Id;

    // Presentation metadata must not affect identity, equality, or path hashing.
    public bool Equals(Member? other) => other is not null && StringComparer.Ordinal.Equals(Id, other.Id);
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);
}
public sealed record Element(object Key) : PathSegment;
public sealed record Index(int Position) : PathSegment;

public enum GroupKind { Record, Sequence, Map, Set }
public abstract record ValueTree;
public sealed record Scalar(object? Value) : ValueTree;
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
