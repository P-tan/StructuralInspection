using System.Collections;

namespace StructuralInspection.V3;

// Transitional internal namespace until the v3 runtime and generator migration.
internal sealed class InspectionPath : IEquatable<InspectionPath>, IReadOnlyCollection<PathSegment>
{
    internal static InspectionPath Root { get; } = new();

    // Zero is the uncached sentinel; a genuine zero hash may be recomputed.
    private int cachedHash;

    private InspectionPath() { }

    private InspectionPath(InspectionPath parent, PathSegment segment)
    {
        Parent = parent;
        LastSegment = segment;
        Count = checked(parent.Count + 1);
    }

    public int Count { get; }
    public bool IsRoot => Count == 0;
    public InspectionPath? Parent { get; }
    public PathSegment? LastSegment { get; }

    public InspectionPath Append(PathSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        if (segment is PathSegment.Root)
            throw new ArgumentException("Unsupported path segment.", nameof(segment));
        return new(this, segment);
    }

    public static InspectionPath Create(IEnumerable<PathSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var result = Root;
        foreach (var segment in segments)
            result = result.Append(segment);
        return result;
    }

    public InspectionPath Concat(InspectionPath suffix)
    {
        ArgumentNullException.ThrowIfNull(suffix);
        if (IsRoot)
            return suffix;
        var result = this;
        foreach (var segment in suffix)
            result = result.Append(segment);
        return result;
    }

    public bool StartsWith(InspectionPath prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return Count >= prefix.Count && AncestorAt(prefix.Count).Equals(prefix);
    }

    public InspectionPath RelativeTo(InspectionPath ancestor)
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

    private InspectionPath AncestorAt(int count)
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

    public bool Equals(InspectionPath? other)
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

    public override bool Equals(object? obj) => obj is InspectionPath other && Equals(other);

    // No eager hash computation: direct Diff paths need not hash keys.
    // Leaf-first traversal avoids allocating a temporary buffer.
    public override int GetHashCode()
    {
        var existing = Volatile.Read(ref cachedHash);
        if (existing != 0) return existing;
        var hash = new HashCode();
        hash.Add(Count);
        for (var cursor = this; !cursor.IsRoot; cursor = cursor.Parent!)
            hash.Add(cursor.LastSegment!);
        int result = hash.ToHashCode();
        Volatile.Write(ref cachedHash, result);
        return result;
    }

    public static bool operator ==(InspectionPath? left, InspectionPath? right)
        => left is null ? right is null : left.Equals(right);
    public static bool operator !=(InspectionPath? left, InspectionPath? right)
        => !(left == right);
}
