using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection, GenerateFieldCatalog("tree")]
public sealed partial record RecursiveTreeItem(
    [property: InspectionKey] int Id, int Value, IReadOnlyList<RecursiveTreeItem> Children);

public sealed class RecursiveStructureTests
{
    private static readonly PathSegment.Member Children = new(nameof(RecursiveTreeItem.Children));
    private static readonly PathSegment.Member Value = new(nameof(RecursiveTreeItem.Value));

    private static InspectionPath Child(int id) => InspectionPath.Root.Append(Children).Append(PathSegment.Key.Create(id));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shared_grandchild_has_independent_paths_under_reordered_parents(bool reflection)
    {
        static RecursiveTreeItem Tree(int value, bool reverse)
        {
            var leaf = new RecursiveTreeItem(7, value, []);
            var first = new RecursiveTreeItem(1, 0, [leaf]);
            var second = new RecursiveTreeItem(2, 0, [leaf]);
            return new(0, 0, reverse ? [second, first] : [first, second]);
        }

        var before = Tree(10, false);
        var after = Tree(20, true);
        var tree = reflection ? ReflectionInspection.Inspect(after) : after.Inspect();
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after)
            : before.CompareStructure(after);
        var changes = comparison.Changes.ToArray();
        Assert.Equal(3, changes.Length);
        Assert.Equal(InspectionPath.Root.Append(Children), Assert.Single(changes.OfType<Change.Reordered>()).Path);
        foreach (int parent in new[] { 1, 2 })
        {
            var path = Child(parent).Concat(Child(7)).Append(Value);
            Assert.True(tree.TryGetNode(path, out var node));
            var change = Assert.IsType<Change.Modified>(Assert.Single(changes, c => c.Path == path));
            Assert.Equal(10, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
            Assert.Equal(20, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
            Assert.Equal(node, change.After);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Back_edge_through_a_list_fails_only_when_visited(bool reflection)
    {
        var descendants = new List<RecursiveTreeItem>();
        var root = new RecursiveTreeItem(0, 0, [new(1, 10, []), new(2, 0, descendants)]);
        descendants.Add(root);
        var other = new RecursiveTreeItem(0, 0, [new(1, 20, []), new(2, 0, [])]);
        var tree = reflection ? ReflectionInspection.Inspect(root) : root.Inspect();
        Assert.True(tree.TryGetNode(Child(1).Append(Value), out var valid));
        Assert.Equal(10, Assert.IsType<InspectionNode.Scalar>(valid).Value);
        var backEdge = Child(2).Concat(Child(0));
        var error = Assert.Throws<InvalidOperationException>(() => tree.TryGetNode(backEdge, out _));
        Assert.Equal("Cycle in inspection input.", error.Message);

        var comparison = reflection ? ReflectionInspection.CompareStructure(root, other)
            : root.CompareStructure(other);
        Assert.True(comparison.HasChanges);
        Assert.Equal(Child(1).Append(Value), comparison.Changes.First().Path);
        Assert.Throws<InvalidOperationException>(() => comparison.Changes.ToArray());
    }

    [Fact]
    public void Explicit_finite_view_can_stop_at_a_single_level_of_a_recursive_type()
    {
        Assert.True(RecursiveTreeItem.CreateFieldCatalog().IsRecursive);
        Assert.True(ReflectionInspection.CreateFieldCatalog<RecursiveTreeItem>(new("tree")).IsRecursive);

        var catalog = FieldCatalog<RecursiveTreeItem>.Define(new("tree"), fields =>
            fields.Repeat(new("children"), item => item.Children, child => child.Id,
                row => row.Field(new("value"), child => child.Value)));
        Assert.False(catalog.IsRecursive);
        var selection = catalog.Prepare(new FieldSelection(new(catalog.Id, new("value")),
            ElementSelector.All(new(catalog.Id, new("children")))));
        static RecursiveTreeItem Tree(int child, int grandchild)
            => new(0, 0, [new(1, child, [new(7, grandchild, [])])]);

        var before = Tree(10, 100);
        Assert.False(selection.CompareStructure(before, Tree(10, 200)).HasChanges);
        var change = Assert.IsType<Change.Modified>(Assert.Single(selection.CompareStructure(before, Tree(20, 200)).Changes));
        Assert.Equal(10, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(20, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
    }
}
