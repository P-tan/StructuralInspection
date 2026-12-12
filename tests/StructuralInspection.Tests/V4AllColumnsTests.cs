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
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Null_rows_and_unmatched_positions_retain_structural_events(bool reflection, bool extended)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<TypedFilterInput>(new("typed-filter"))
            : TypedFilterInput.CreateFieldCatalog();
        var rows = new FieldReference(catalog.Id, new("auto:m:Rows"));
        if (extended)
            catalog = catalog.ExtendElement(rows, TaxReport.CreateFieldCatalog(),
                (TypedPositionalRow _) => throw new InvalidOperationException("Unselected view"));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unselected_element_views_keep_typed_source_columns_but_allow_policy_overrides(bool reflection)
    {
        var source = reflection
            ? ReflectionInspection.CreateFieldCatalog<AllColumnInput>(new("all-columns"))
            : AllColumnInput.CreateFieldCatalog();
        var rows = new FieldReference(source.Id, new("auto:m:Rows"));
        var z = All(rows, "Z");
        var catalog = source.ExtendElement(rows, TaxReport.CreateFieldCatalog(),
                (AllColumnRow _) => throw new InvalidOperationException("Unused tax"))
            .ExtendElement(rows, CatalogOrder.CreateFieldCatalog(),
                (AllColumnRow _) => throw new InvalidOperationException("Unused order"));
        var selection = catalog.Prepare(z);
        var left = new AllColumnInput([new(7, 1, 0), new(8, 2, 0)]);
        var right = new AllColumnInput([new(7, 11, 0), new(8, 2, 0)]);
        var comparison = selection.CompareStructure(left, right);
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        var list = Assert.Single(comparison.Root.Children);
        // Even a completed diff must leave the per-row alignment tree unbuilt.
        Assert.True(Assert.IsType<DeferredInspectionList<AlignmentNode>>(list.Children).HoldsFactory);
        Assert.Same(change, Assert.Single(comparison.Project().Changes).Change);
        Assert.True(catalog.TryGetField(change, out var definition));
        Assert.Equal(z.Reference, definition.Reference);
        Assert.True(comparison.After.TryGetNode(change.Path, out var node));
        Assert.Same(change.After, node);
        var overridden = catalog.WithComparer(z.Reference, new ModuloComparer()).Prepare(z);
        Assert.Empty(overridden.CompareStructure(left, right).Changes);
        Assert.Single(selection.CompareStructure(left, right).Changes);

        var otherKeys = new AllColumnInput([new(8, 2, 0), new(9, 1, 0)]);
        var changes = selection.CompareStructure(left, otherKeys).Changes.ToArray();
        Assert.Single(changes.OfType<Change.Removed>());
        Assert.Single(changes.OfType<Change.Added>());
        Assert.Empty(changes.OfType<Change.Modified>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selecting_calculated_and_original_members_preserves_both_changes_and_reuses_layout(bool reflection)
    {
        var source = reflection
            ? ReflectionInspection.CreateFieldCatalog<AllColumnInput>(new("all-columns"))
            : AllColumnInput.CreateFieldCatalog();
        var rows = new FieldReference(source.Id, new("auto:m:Rows"));
        var taxes = TaxReport.CreateFieldCatalog();
        int calls = 0;
        var catalog = source.ExtendElement(rows, taxes, (AllColumnRow row) =>
        {
            Interlocked.Increment(ref calls);
            return new TaxReport(new CatalogOrder(row.Z));
        });
        var amount = new FieldSelection(new(taxes.Id, new("amount")), ElementSelector.All(rows));
        var left = new AllColumnInput([new(7, 100, 0), new(8, 20, 0)]);
        var right = new AllColumnInput([new(7, 110, 0), new(8, 20, 0)]);
        var comparison = catalog.Prepare(All(rows, "Z"), amount).CompareStructure(left, right);
        var changes = comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(2, changes.Length);
        Assert.Contains(changes, c => catalog.TryGetField(c, out var f) && f.Reference == amount.Reference);
        Assert.Equal(2, comparison.Project().Changes.Count);
        Assert.Equal(4, calls);

        var single = catalog.Prepare(amount).CompareStructure(left, right);
        Assert.Single(single.Changes);
        var group = Assert.IsType<InspectionNode.Group>(Assert.Single(single.Root.Children).Before);
        var first = Assert.IsType<InspectionNode.Group>(group.Children[0]);
        var second = Assert.IsType<InspectionNode.Group>(group.Children[1]);
        Assert.NotNull(first.Layout);
        Assert.Same(first.Layout, second.Layout);
        Assert.NotSame(first.Children[0], second.Children[0]);
        Assert.Equal(8, calls);
    }

    private sealed class ModuloComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x % 10 == y % 10;
        public int GetHashCode(int value) => value % 10;
    }
}
