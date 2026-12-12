using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("all-columns")]
public sealed partial record AllColumnInput(IReadOnlyList<AllColumnRow> Rows);

public sealed class AllColumnRow(int id, int z, int a)
{
    [InspectionKey] public int Id => id;
    public int Z => z;
    public int Hidden => throw new InvalidOperationException("Unselected member.");
    public int A => a;
}

public sealed class V4AllColumnsTests
{
    private static FieldSelection All(FieldReference rows, string member) =>
        new(new FieldReference(rows.CatalogId, new("auto:m:Rows/e/m:" + member)), ElementSelector.All(rows));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selected_columns_compare_by_id_and_project_in_original_member_order(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<AllColumnInput>(new("all-columns"))
            : AllColumnInput.CreateFieldCatalog();
        var rows = new FieldReference(catalog.Id, new("auto:m:Rows"));
        var selected = catalog.Prepare(All(rows, "A"), All(rows, "Z"));
        var comparison = selected.CompareStructure(
            new([new(7, 1, 2), new(8, 3, 4)]), new([new(7, 10, 20), new(8, 3, 4)]));
        var changes = comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(new[] { "A", "Z" }, changes.Select(c => Assert.IsType<PathSegment.Member>(c.Path.LastSegment).Id));
        var list = Assert.Single(comparison.Root.Children);
        Assert.True(Assert.IsType<DeferredInspectionList<AlignmentNode>>(list.Children).HoldsFactory);
        var projected = comparison.Project().EnumerateRows().Where(r => r.AfterDepth == 3).ToArray();
        Assert.Equal(2, projected.Length);
        // The inspection provides the actual display order. Comparison uses ordinal IDs.
        var first = Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(list.Before).Children[0]);
        for (int i = 0; i < projected.Length; i++)
        {
            Assert.Same(first.Children[i], projected[i].Before!.Origin.Node);
            var expected = Assert.Single(changes, c => ReferenceEquals(c.Before, first.Children[i]));
            Assert.Same(expected, projected[i].After!.DirectChange);
        }
        foreach (var change in changes)
        {
            Assert.True(comparison.Before.TryGetNode(change.Path, out var left));
            Assert.True(comparison.After.TryGetNode(change.Path, out var right));
            Assert.Same(change.Before, left);
            Assert.Same(change.After, right);
            Assert.True(catalog.TryGetField(change, out _));
        }
        Assert.Equal(8, comparison.Project(changesOnly: false).EnumerateRows().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Single_column_keeps_keys_and_surviving_positions(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<AllColumnInput>(new("all-columns"))
            : AllColumnInput.CreateFieldCatalog();
        var rows = new FieldReference(catalog.Id, new("auto:m:Rows"));
        var selected = catalog.Prepare(All(rows, "Z"));
        var comparison = selected.CompareStructure(
            new([new(7, 1, 2), new(8, 3, 4), new(9, 5, 6)]),
            new([new(8, 3, 40), new(7, 10, 2), new(10, 5, 6)]));
        var view = comparison.Project();
        var change = Assert.Single(comparison.Changes.OfType<Change.Modified>());
        Assert.Equal(7, Assert.IsType<PathSegment.Key>(change.Path.ElementAt(1)).Value);
        Assert.Single(comparison.Changes.OfType<Change.Added>());
        Assert.Single(comparison.Changes.OfType<Change.Removed>());
        Assert.Single(comparison.Changes.OfType<Change.Reordered>());
        var row = Assert.Single(view.EnumerateRows(), r => r.After?.DirectChange == change);
        Assert.Equal(10, row.After!.Value);
        Assert.Equal(1, row.Before!.Value);
        Assert.Equal(4, view.Changes.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_rows_and_unmatched_positions_retain_structural_events(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<TypedFilterInput>(new("typed-filter"))
            : TypedFilterInput.CreateFieldCatalog();
        var rows = new FieldReference(catalog.Id, new("auto:m:Rows"));
        var selected = catalog.Prepare(All(rows, "B"));
        TypedPositionalRow?[] left = [null, new(1, 2), new(3, 4)];
        TypedPositionalRow?[] right = [new(5, 6), null, new(30, 40), new(7, 8)];
        var comparison = selected.CompareStructure(new(left), new(right));
        Assert.Equal(3, comparison.Changes.OfType<Change.Modified>().Count());
        Assert.Single(comparison.Changes.OfType<Change.Added>());
        Assert.Equal(4, comparison.Project().Changes.Count);
        Assert.All(left.Concat(right).OfType<TypedPositionalRow>(), row => Assert.Equal(0, row.AReads()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Different_selected_columns_and_overridden_comparers_use_their_own_contract(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<AllColumnInput>(new("all-columns"))
            : AllColumnInput.CreateFieldCatalog();
        var rows = new FieldReference(catalog.Id, new("auto:m:Rows"));
        var z = All(rows, "Z");
        var a = All(rows, "A");
        var before = new AllColumnInput([new(7, 1, 1)]);
        var after = new AllColumnInput([new(7, 11, 11)]);
        var different = catalog.Prepare(z).Inspect(before).CompareStructure(catalog.Prepare(a).Inspect(after));
        Assert.Single(different.Changes.OfType<Change.Removed>());
        Assert.Single(different.Changes.OfType<Change.Added>());
        Assert.Empty(different.Changes.OfType<Change.Modified>());
        var custom = catalog.WithComparer(z.Reference, new ModuloComparer()).Prepare(z, a);
        var change = Assert.Single(custom.CompareStructure(before, after).Changes);
        Assert.Equal("A", Assert.IsType<PathSegment.Member>(change.Path.LastSegment).Id);
        Assert.Equal(2, catalog.Prepare(z, a).CompareStructure(before, after).Changes.Count());
    }

    private sealed class ModuloComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x % 10 == y % 10;
        public int GetHashCode(int value) => value % 10;
    }
}
