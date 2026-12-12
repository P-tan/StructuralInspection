using StructuralInspection.Generated;
using System.Collections.Immutable;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Path = StructuralInspection.InspectionPath;
using Delta = StructuralInspection.Change;

namespace StructuralInspection.Tests;

public sealed class V3FoundationTests
{
    private static Node.Group Group(GroupKind kind, params Node[] children) =>
        new(Segment.Root.Instance, kind, children.ToImmutableArray());

    private static Node.Scalar Scalar<T>(string member, T value) =>
        Node.Scalar.Create(new Segment.Member(member), value);

    private static Node.Group Sequence(int[] values) =>
        Group(GroupKind.Sequence, values.Select((v, i) => (Node)Node.Scalar.Create(new Segment.Index(i), v)).ToArray());

    [Fact]
    public void Full_equality_includes_own_segment_but_content_equality_excludes_it()
    {
        var a = Scalar("A", 42);
        var b = Scalar("B", 42);
        Assert.False(a.Equals(b));
        Assert.True(a.ContentEquals(b));
        Assert.False(a.ContentEquals(Scalar("A", 42L)));
        Assert.False(a.ContentEquals(Scalar<int?>("A", null)));
        Assert.True(Scalar<int?>("A", null).Equals(Scalar<int?>("A", null)));
        var other = Node.Scalar.Create(new Segment.Member("A", "Localized", typeof(V3FoundationTests)), 42);
        Assert.Equal(a, other);
        Assert.Equal(a.GetHashCode(), other.GetHashCode());
    }

    [Fact]
    public void Object_order_is_irrelevant_but_children_retain_identity()
    {
        var a = Group(GroupKind.Object, Scalar("A", 1), Scalar("B", 2));
        var b = Group(GroupKind.Object, Scalar("B", 2), Scalar("A", 1));
        var c = Group(GroupKind.Object, Scalar("A", 2), Scalar("B", 1));
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Empty(a.CompareStructure(b).Changes);
        Assert.NotEqual(a, c);
        Assert.Equal(2, a.CompareStructure(c).Changes.Count());
        var named = new Node.Group(new Segment.Member("Other"), GroupKind.Object, a.Children.Storage);
        Assert.True(a.ContentEquals(named));
        Assert.NotEqual(a, named);
        Assert.Throws<ArgumentException>(() => a.CompareStructure(named).Changes);
    }

    [Fact]
    public void Finite_sequence_diffs_match_independent_positional_model()
    {
        int[][] words = Enumerable.Range(0, 5)
            .SelectMany(n => Enumerable.Range(0, 1 << n)
                .Select(bits => Enumerable.Range(0, n).Select(i => (bits >> i) & 1).ToArray()))
            .ToArray();
        foreach (var before in words)
        foreach (var after in words)
        {
            var b = Sequence(before);
            var a = Sequence(after);
            var changes = b.CompareStructure(a).Changes.ToArray();
            var expected = Enumerable.Range(0, Math.Max(before.Length, after.Length))
                .Where(i => i >= before.Length || i >= after.Length || before[i] != after[i]).ToArray();
            Assert.Equal(expected, changes.Select(c => ((Segment.Index)c.Path.LastSegment!).Position).ToArray());
            Assert.Equal(b.Equals(a), changes.Length == 0);
            if (b.Equals(a)) Assert.Equal(b.GetHashCode(), a.GetHashCode());
            foreach (var change in changes)
            {
                var i = ((Segment.Index)change.Path.LastSegment!).Position;
                if (i >= before.Length)
                {
                    var add = Assert.IsType<Delta.Added>(change);
                    Assert.Equal(i, add.AfterIndex);
                    Assert.Same(a.Children[i], add.After);
                }
                else if (i >= after.Length)
                {
                    var remove = Assert.IsType<Delta.Removed>(change);
                    Assert.Equal(i, remove.BeforeIndex);
                    Assert.Same(b.Children[i], remove.Before);
                }
                else
                {
                    var modified = Assert.IsType<Delta.Modified>(change);
                    Assert.Same(b.Children[i], modified.Before);
                    Assert.Same(a.Children[i], modified.After);
                }
            }
        }
    }

    [Fact]
    public void Keyed_identity_uses_policy_and_payload_retains_actual_segments()
    {
        var policy = InspectionIdentity.CreateTyped<string>(StringComparer.OrdinalIgnoreCase);
        Node.Scalar Item(string key, int value) => Node.Scalar.Create(Segment.Key.Create(key, StringComparer.OrdinalIgnoreCase), value);
        Node.Group Make(params Node[] nodes) => new(Segment.Root.Instance, GroupKind.KeyedSequence, nodes.ToImmutableArray(), policy);
        var b = Make(Item("A", 1), Item("B", 2), Item("C", 3));
        var a = Make(Item("b", 20), Item("a", 1), Item("D", 4));
        var changes = b.CompareStructure(a).Changes.ToArray();
        Assert.Equal(4, changes.Length);
        var removal = Assert.IsType<Delta.Removed>(changes[0]);
        Assert.Equal(2, removal.BeforeIndex);
        var modified = Assert.IsType<Delta.Modified>(changes[1]);
        Assert.Equal("B", ((Segment.Key)modified.Before.Segment).Value);
        Assert.Equal("b", ((Segment.Key)modified.After.Segment).Value);
        Assert.Same(modified.After.Segment, modified.Path.LastSegment);
        Assert.Equal(2, Assert.IsType<Delta.Added>(changes[2]).AfterIndex);
        var reorder = Assert.IsType<Delta.Reordered>(changes[3]);
        Assert.Equal(new object?[] { "A", "B" }, reorder.BeforeOrder.Select(k => k.Value).ToArray());
        Assert.Equal(new object?[] { "b", "a" }, reorder.AfterOrder.Select(k => k.Value).ToArray());
        Assert.True(a.TryGetNode(Path.Create([Segment.Key.Create("B", StringComparer.OrdinalIgnoreCase)]), out var matched));
        Assert.Same(a.Children[0], matched);
        Assert.False(a.TryGetNode(Path.Create([Segment.Key.Create("B", StringComparer.Ordinal)]), out _));
        Assert.Empty(Make(Item("A", 1)).CompareStructure(Make(Item("a", 1))).Changes);
    }

    [Fact]
    public void Empty_group_policy_changes_and_null_vs_missing_are_preserved()
    {
        var ordinal = new Node.Group(Segment.Root.Instance, GroupKind.Map, Array.Empty<Node>().ToImmutableArray(),
            InspectionIdentity.CreateTyped<string>(StringComparer.Ordinal));
        var insensitive = new Node.Group(Segment.Root.Instance, GroupKind.Map, Array.Empty<Node>().ToImmutableArray(),
            InspectionIdentity.CreateTyped<string>(StringComparer.OrdinalIgnoreCase));
        Assert.NotEqual(ordinal, insensitive);
        var modified = Assert.IsType<Delta.Modified>(Assert.Single(ordinal.CompareStructure(insensitive).Changes));
        Assert.Equal(CollectionPolicyChange.KeyEquality, modified.PolicyChanges);
        var empty = Group(GroupKind.Object);
        var present = Group(GroupKind.Object, Scalar<string?>("N", null));
        var added = Assert.IsType<Delta.Added>(Assert.Single(empty.CompareStructure(present).Changes));
        Assert.Null(Assert.IsType<Node.Scalar>(added.After).Value);
        Assert.True(present.TryGetNode(Path.Create([new Segment.Member("N")]), out var found));
        Assert.Same(added.After, found);
        Assert.False(empty.TryGetNode(Path.Create([new Segment.Member("N")]), out _));
        Assert.Null(added.AfterIndex);
    }

    [Fact]
    public void Relative_traversal_is_preorder_and_keeps_empty_groups()
    {
        var leaf = Scalar("Value", 5);
        var empty = new Node.Group(new Segment.Member("Empty"), GroupKind.Object, Array.Empty<Node>().ToImmutableArray());
        var child = new Node.Group(new Segment.Member("Child"), GroupKind.Object, new Node[] { leaf, empty }.ToImmutableArray());
        var root = Group(GroupKind.Object, child, Scalar("Last", 6));
        var rows = root.EnumerateNodes().ToArray();
        Assert.Equal(new[] { root, child, (Node)leaf, empty, root.Children[1] }, rows.Select(x => x.Node).ToArray());
        Assert.Equal(new[] { 0, 1, 2, 2, 1 }, rows.Select(x => x.Path.Count).ToArray());
        Assert.Equal(2, root.EnumerateScalars().Count());
        Assert.Empty(leaf.GetChildren());
        Assert.True(default(InspectionArray<Node>) == leaf.GetChildren());
        Assert.True(child.TryGetNode(Path.Create([new Segment.Member("Value")]), out var found));
        Assert.Same(leaf, found);
        Assert.True(child.TryGetNode(Path.Root, out var self));
        Assert.Same(child, self);
        Assert.Empty(child.EnumerateNodes().First().Path);
    }

    [Fact]
    public void Deep_traversal_and_path_operations_are_iterative()
    {
        const int depth = 16384;
        var segment = new Segment.Member("Next");
        Node current = Node.Scalar.Create(segment, 0);
        for (int i = 0; i < depth - 1; i++)
            current = new Node.Group(segment, GroupKind.Object, new[] { current }.ToImmutableArray());
        var root = Group(GroupKind.Object, current);
        var last = root.EnumerateNodes().Last();
        Assert.Equal(depth, last.Path.Count);
        Assert.True(root.TryGetNode(last.Path, out var leaf));
        Assert.Same(last.Node, leaf);
        var rebuilt = Path.Create(last.Path);
        Assert.True(last.Path.Equals(rebuilt));
        Assert.Equal(last.Path.GetHashCode(), rebuilt.GetHashCode());
        Assert.Same(last.Path.Parent, last.Path.Parent);
        Assert.Equal(new[] { segment }, last.Path.RelativeTo(last.Path.Parent!).ToArray());
        Assert.True(last.Path.StartsWith(last.Path.Parent!));
        Assert.Throws<ArgumentException>(() => Path.Root.Append(Segment.Root.Instance));
    }

    [Fact]
    public void Reorder_payloads_have_structural_equality_with_independent_arrays()
    {
        var x = Segment.Key.Create(1);
        var y = Segment.Key.Create(2);
        var a = new Delta.Reordered(Path.Root, [x, y], [y, x]);
        var b = new Delta.Reordered(Path.Root, [Segment.Key.Create(1), Segment.Key.Create(2)],
            [Segment.Key.Create(2), Segment.Key.Create(1)]);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, new Delta.Reordered(Path.Root, [y, x], [x, y]));
        Assert.Throws<ArgumentException>(() => new Node.Group(Segment.Root.Instance, GroupKind.Object, default));
    }

    [Fact]
    public void Invalid_group_identity_and_change_payload_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Group(GroupKind.Object, Scalar("A", 1), Scalar("A", 2)));
        Assert.Throws<ArgumentException>(() => Group(GroupKind.Sequence, Node.Scalar.Create(new Segment.Index(1), 0)));
        Assert.Throws<ArgumentException>(() => Group(GroupKind.Object, Node.Scalar.Create(Segment.Root.Instance, 0)));
        Assert.Throws<ArgumentException>(() => Group(GroupKind.Map));
        var node = Scalar("A", 1);
        Assert.Throws<ArgumentException>(() => new Delta.Added(Path.Create([new Segment.Member("B")]), node));
        Assert.Throws<ArgumentException>(() => new Delta.Removed(Path.Root, Node.Scalar.Create(Segment.Root.Instance, 0)));
    }
}
