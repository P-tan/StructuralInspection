using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionSourceTests
{
    private static Node.Group Object(params Node[] children) =>
        new(Segment.Root.Instance, GroupKind.Object, [..children]);

    private static Node Value(string id, int value) =>
        Node.Scalar.Create(new Segment.Member(id), value);

    [Fact]
    public void Changes_only_retains_ancestors_and_filters_unchanged_siblings()
    {
        var b = Object(Value("Stable", 1), new Node.Group(new Segment.Member("Nested"),
            GroupKind.Object, [Value("Changed", 2), Value("Stable", 3)]));
        var a = Object(Value("Stable", 1), new Node.Group(new Segment.Member("Nested"),
            GroupKind.Object, [Value("Changed", 4), Value("Stable", 3)]));
        var comparison = b.Compare(a);
        var source = ProjectionSource.From(comparison);
        Assert.Equal(new[] { "Nested", "Stable" }, source.EnumerateChildren(false)
            .Select(x => Assert.IsType<Segment.Member>(x.After!.Segment).Id).ToArray());
        var parent = Assert.Single(source.EnumerateChildren(true));
        Assert.Null(parent.DirectChange);
        Assert.True(parent.HasChanges);
        var child = Assert.Single(parent.EnumerateChildren(true));
        Assert.Same(Assert.Single(comparison.Changes), child.DirectChange);
        Assert.Same(child.DirectChange, child.RelatedChange);
        Assert.True(a.TryGetNode(child.AfterPath!, out var found));
        Assert.Same(child.After, found);
        Assert.Empty(ProjectionSource.From(b.Compare(b)).EnumerateChildren(true));
    }

    [Fact]
    public void Added_subtree_expands_without_synthetic_events_and_retains_empty_groups()
    {
        var empty = new Node.Group(new Segment.Index(0), GroupKind.Object, []);
        var item = Node.Scalar.Create(new Segment.Index(1), 42);
        var sequence = new Node.Group(new Segment.Member("Items"), GroupKind.Sequence, [empty, item]);
        var b = Object();
        var a = Object(sequence);
        var comparison = b.Compare(a);
        var source = ProjectionSource.From(comparison);
        var added = Assert.Single(source.EnumerateChildren(true));
        var original = Assert.IsType<Delta.Added>(added.DirectChange);
        var rows = added.EnumerateChildren(true).ToArray();
        Assert.Equal(new int?[] { 0, 1 }, rows.Select(x => x.AfterIndex).ToArray());
        Assert.Same(empty, rows[0].After);
        Assert.Same(item, rows[1].After);
        Assert.Empty(rows[0].EnumerateChildren(true));
        foreach (var row in rows)
        {
            Assert.Null(row.Before);
            Assert.Null(row.BeforePath);
            Assert.Null(row.DirectChange);
            Assert.Same(original, row.RelatedChange);
            Assert.True(row.HasChanges);
            Assert.True(a.TryGetNode(row.AfterPath!, out var found));
            Assert.Same(row.After, found);
        }
        Assert.Same(original, Assert.Single(comparison.Changes));
        var removed = Assert.Single(ProjectionSource.From(a.Compare(b)).EnumerateChildren(true));
        Assert.IsType<Delta.Removed>(removed.DirectChange);
        Assert.All(removed.EnumerateChildren(true), row =>
        {
            Assert.Null(row.After);
            Assert.Null(row.DirectChange);
            Assert.Same(removed.DirectChange, row.RelatedChange);
            Assert.True(a.TryGetNode(row.BeforePath!, out var found));
            Assert.Same(row.Before, found);
        });
    }

    [Fact]
    public void Incompatible_groups_do_not_pair_children_even_when_the_keys_match()
    {
        var segment = new Segment.Member("Map");
        var oldPolicy = InspectionIdentity.CreateTyped<string>(StringComparer.Ordinal);
        var newPolicy = InspectionIdentity.CreateTyped<string>(StringComparer.OrdinalIgnoreCase);
        var old = Node.Scalar.Create(Segment.Key.Create("A", StringComparer.Ordinal), 1);
        var current = Node.Scalar.Create(Segment.Key.Create("A", StringComparer.OrdinalIgnoreCase), 2);
        var b = Object(new Node.Group(segment, GroupKind.Map, [old], oldPolicy));
        var a = Object(new Node.Group(segment, GroupKind.Map, [current], newPolicy));
        var comparison = b.Compare(a);
        var source = Assert.Single(ProjectionSource.From(comparison).EnumerateChildren(true));
        Assert.True(source.IsBoundary);
        var original = Assert.IsType<Delta.Modified>(source.DirectChange);
        Assert.Equal(CollectionPolicyChange.KeyEquality, original.PolicyChanges);
        var rows = source.EnumerateChildren(true).ToArray();
        Assert.Collection(rows,
            row => { Assert.Same(old, row.Before); Assert.Null(row.After); },
            row => { Assert.Null(row.Before); Assert.Same(current, row.After); });
        Assert.All(rows, row =>
        {
            Assert.Null(row.DirectChange);
            Assert.Same(original, row.RelatedChange);
        });
        Assert.Same(original, Assert.Single(comparison.Changes));
    }
}
