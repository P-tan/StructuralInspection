using Xunit;

namespace StructuralInspection.Tests;

public sealed class PersistentInspectionPathTests
{
    [Fact]
    public void Root_and_append_share_the_prefix_and_preserve_both_orders()
    {
        var root = PersistentInspectionPath.Root;
        Assert.True(root.IsRoot);
        Assert.Empty(root);
        Assert.Null(root.Parent);
        Assert.Null(root.LastSegment);
        var member = new Member("Peaks");
        var key = Element.Create(42);
        var index = new Index(3);
        var a = root.Append(member);
        var b = a.Append(key);
        var c = b.Append(index);
        Assert.Same(root, a.Parent);
        Assert.Same(a, b.Parent);
        Assert.Same(b, c.Parent);
        Assert.Same(index, c.LastSegment);
        Assert.Equal<PathSegment>([member, key, index], c);
        Assert.Equal<PathSegment>([index, key, member], c.LeafFirst());
        Assert.Single(a);
        Assert.Equal(3, c.Count);
        Assert.False(c.IsRoot);
    }

    [Fact]
    public void Finite_paths_obey_equality_prefix_and_relative_laws()
    {
        PathSegment[][] words = Enumerable.Range(0, 5)
            .SelectMany(n => Enumerable.Range(0, 1 << n)
                .Select(bits => Enumerable.Range(0, n)
                    .Select(i => (PathSegment)new Index((bits >> i) & 1)).ToArray()))
            .ToArray();
        foreach (var word in words)
        foreach (var prefix in words)
        {
            var path = PersistentInspectionPath.Create(word);
            var candidate = PersistentInspectionPath.Create(prefix);
            var equal = word.SequenceEqual(prefix);
            var starts = prefix.Length <= word.Length && word.Take(prefix.Length).SequenceEqual(prefix);
            Assert.Equal(equal, path.Equals(candidate));
            Assert.Equal(equal, path == candidate);
            Assert.Equal(!equal, path != candidate);
            Assert.Equal(starts, path.StartsWith(candidate));
            Assert.Equal<PathSegment>(word.Concat(prefix), path.Concat(candidate));
            if (equal)
                Assert.Equal(path.GetHashCode(), candidate.GetHashCode());
            if (starts)
            {
                var relative = path.RelativeTo(candidate);
                Assert.Equal<PathSegment>(word.Skip(prefix.Length), relative);
                Assert.True(candidate.Concat(relative).Equals(path));
            }
            else
                Assert.Throws<ArgumentException>(() => path.RelativeTo(candidate));
        }
    }

    [Fact]
    public void Identity_policy_and_display_metadata_are_preserved_without_eager_hashing()
    {
        var comparer = new CountingOrdinalIgnoreCase();
        var leftKey = Element.Create("A", comparer);
        var rightKey = Element.Create("a", comparer);
        var left = PersistentInspectionPath.Root.Append(new Member("Id", () => "Label A")).Append(leftKey);
        var right = PersistentInspectionPath.Root.Append(new Member("Id", () => "Label B")).Append(rightKey);
        Assert.Equal(0, comparer.HashCalls);
        Assert.True(left.Equals(right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.Equal(2, comparer.HashCalls);
        Assert.Same(leftKey, left.LastSegment);
        Assert.Same(rightKey, right.LastSegment);
        Assert.False(left.Equals(PersistentInspectionPath.Create([new Member("Id"), Element.Create("a", StringComparer.Ordinal)])));
        Assert.False(PersistentInspectionPath.Create([Element.Create(1)]).Equals(PersistentInspectionPath.Create([Element.Create(1L)])));
    }

    [Fact]
    public void Deep_paths_use_iterative_operations()
    {
        const int depth = 16384;
        var path = PersistentInspectionPath.Root;
        var other = PersistentInspectionPath.Root;
        for (int i = 0; i < depth; i++)
        {
            path = path.Append(new Index(i));
            other = other.Append(new Index(i));
        }
        Assert.True(path.Equals(other));
        Assert.Equal(path.GetHashCode(), other.GetHashCode());
        Assert.Equal(depth, path.Count);
        Assert.Equal(new Index(0), path.First());
        Assert.Equal(new Index(depth - 1), path.LeafFirst().First());
        Assert.Equal(depth - 1, path.Parent!.Count);
        Assert.True(path.RelativeTo(path.Parent).Equals(PersistentInspectionPath.Create([new Index(depth - 1)])));
    }

    [Fact]
    public void Invalid_segments_and_null_inputs_are_rejected()
    {
        var root = PersistentInspectionPath.Root;
        Assert.Throws<ArgumentNullException>(() => root.Append(null!));
        Assert.Throws<ArgumentException>(() => root.Append(new OtherSegment()));
        Assert.Throws<ArgumentNullException>(() => PersistentInspectionPath.Create(null!));
        Assert.Throws<ArgumentNullException>(() => root.Concat(null!));
        Assert.Throws<ArgumentNullException>(() => root.StartsWith(null!));
        Assert.Throws<ArgumentNullException>(() => root.RelativeTo(null!));
        Assert.True(root == PersistentInspectionPath.Create([]));
        Assert.False(root == null);
    }

    private sealed record OtherSegment : PathSegment;

    private sealed class CountingOrdinalIgnoreCase : IEqualityComparer<string>
    {
        internal int HashCalls { get; private set; }
        public bool Equals(string? x, string? y) => StringComparer.OrdinalIgnoreCase.Equals(x, y);
        public int GetHashCode(string obj)
        {
            HashCalls++;
            return StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
        }
    }
}
