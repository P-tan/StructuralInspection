using System.Collections;

namespace StructuralInspection;

// Internal candidate for v3 InspectionPath. The public model migration
// will rename this type and replace the v2 PathSegment variants.
internal sealed class PersistentInspectionPath : IEquatable<PersistentInspectionPath>, IReadOnlyCollection<PathSegment>
{
    internal static PersistentInspectionPath Root { get; } = new();

    private PersistentInspectionPath() { }

    private PersistentInspectionPath(PersistentInspectionPath parent, PathSegment segment)
    {
        Parent = parent;
        LastSegment = segment;
        Count = checked(parent.Count + 1);
    }

    public int Count { get; }
    public bool IsRoot => Count == 0;
    public PersistentInspectionPath? Parent { get; }
    public PathSegment? LastSegment { get; }

    public PersistentInspectionPath Append(PathSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        // The v2 model has no Root sentinel. Only its concrete segment
        // variants are accepted; the v3 migration must also test Root.
        if (segment is not (Member or Element or Index))
            throw new ArgumentException("Unsupported path segment.", nameof(segment));
        return new(this, segment);
    }

    public static PersistentInspectionPath Create(IEnumerable<PathSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var result = Root;
        foreach (var segment in segments)
            result = result.Append(segment);
        return result;
    }

    public PersistentInspectionPath Concat(PersistentInspectionPath suffix)
    {
        ArgumentNullException.ThrowIfNull(suffix);
        if (IsRoot)
            return suffix;
        var result = this;
        foreach (var segment in suffix)
            result = result.Append(segment);
        return result;
    }

    public bool StartsWith(PersistentInspectionPath prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return Count >= prefix.Count && AncestorAt(prefix.Count).Equals(prefix);
    }

    public PersistentInspectionPath RelativeTo(PersistentInspectionPath ancestor)
    {
        ArgumentNullException.ThrowIfNull(ancestor);
        if (!StartsWith(ancestor))
            throw new ArgumentException("The path is not a descendant of the supplied ancestor.", nameof(ancestor));
        if (ancestor.IsRoot)
            return this;
        var length = Count - ancestor.Count;
        if (length == 0)
            return Root;
        var suffix = new PathSegment[length];
        var cursor = this;
        for (int i = length - 1; i >= 0; i--)
        {
            suffix[i] = cursor.LastSegment!;
            cursor = cursor.Parent!;
        }
        return Create(suffix);
    }

    private PersistentInspectionPath AncestorAt(int count)
    {
        var cursor = this;
        while (cursor.Count > count)
            cursor = cursor.Parent!;
        return cursor;
    }

    public IEnumerable<PathSegment> LeafFirst()
    {
        for (var cursor = this; !cursor.IsRoot; cursor = cursor.Parent!)
            yield return cursor.LastSegment!;
    }

    public IEnumerator<PathSegment> GetEnumerator()
    {
        if (IsRoot)
            yield break;
        var segments = new PathSegment[Count];
        var cursor = this;
        for (int i = Count - 1; i >= 0; i--)
        {
            segments[i] = cursor.LastSegment!;
            cursor = cursor.Parent!;
        }
        foreach (var segment in segments)
            yield return segment;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(PersistentInspectionPath? other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is null || Count != other.Count)
            return false;
        var left = this;
        var right = other;
        while (!ReferenceEquals(left, right))
        {
            if (left.IsRoot)
                return true;
            if (!EqualityComparer<PathSegment>.Default.Equals(left.LastSegment!, right.LastSegment!))
                return false;
            left = left.Parent!;
            right = right.Parent!;
        }
        return true;
    }

    public override bool Equals(object? obj) => obj is PersistentInspectionPath other && Equals(other);

    // No eager hash computation: direct Diff paths need not hash keys.
    // Leaf-first traversal avoids allocating a temporary buffer.
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Count);
        for (var cursor = this; !cursor.IsRoot; cursor = cursor.Parent!)
            hash.Add(cursor.LastSegment!);
        return hash.ToHashCode();
    }

    public static bool operator ==(PersistentInspectionPath? left, PersistentInspectionPath? right)
        => left is null ? right is null : left.Equals(right);
    public static bool operator !=(PersistentInspectionPath? left, PersistentInspectionPath? right)
        => !(left == right);
}
