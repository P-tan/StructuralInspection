using Xunit;

namespace StructuralInspection.Tests;

public sealed class DynamicFieldPersistenceTests
{
    private static readonly CatalogId Id = new("analysis");
    private static FieldReference Ref(string id) => new(Id, new(id));
    private static readonly FieldReference Runs = Ref("runs");
    private static readonly FieldReference Peaks = Ref("peaks");
    private static readonly FieldReference Area = Ref("area");

    // The released report picked peak 7 in the second run, before a summary group existed.
    private static readonly FieldSelectionSnapshot Saved = new(1, [
        new(Area, [
            new(Runs, SavedRepeatKind.ByIndex, 1),
            new(Peaks, SavedRepeatKind.ByKey, Key: new("int32", 1, "7"))
        ])
    ]);

    [Fact]
    public void Moving_a_dynamic_field_under_a_new_group_changes_its_path_but_preserves_the_saved_choice()
    {
        var original = FieldCatalog<DynamicBatch>.Define(Id, root =>
            root.Repeat(Runs.FieldId, x => x.Runs, run =>
                run.Repeat(Peaks.FieldId, x => x.Rows, row => row.Id, peak =>
                    peak.Field(Area.FieldId, row => row.Area, _ => "Area"))));
        var current = FieldCatalog<DynamicBatch>.Define(Id, root =>
            root.Repeat(Runs.FieldId, x => x.Runs, run =>
                run.Repeat(Peaks.FieldId, x => x.Rows, row => row.Id, peak =>
                {
                    peak.Field<double>(new("extra"), _ => throw new InvalidOperationException(), _ => "Area");
                    peak.Group(new("summary"), row => row, group =>
                        group.Field(Area.FieldId, row => row.Area, _ => "面積"));
                })));

        var input = new DynamicBatch([new([new(7, 5)]), new([new(8, 9), new(7, 12)])]);
        var previous = original.Restore(Saved);
        var restored = current.Restore(Saved);
        Assert.True(current.TryGetField(Area, out var field));
        Assert.Equal(Ref("summary"), field.Parent);
        Assert.Equal("面積", field.GetDisplayName(PresentationContext.Current));
        var oldValue = Assert.IsType<FieldValue.Present>(Assert.Single(previous.Read(input)));
        var value = Assert.IsType<FieldValue.Present>(Assert.Single(restored.Read(input)));
        Assert.Equal(12d, value.Scalar.Value);
        Assert.Equal(oldValue.Scalar.Value, value.Scalar.Value);
        Assert.NotEqual(oldValue.Path, value.Path);
        var exported = restored.Export();
        Assert.Equal(Saved.Version, exported.Version);
        var selection = Assert.Single(exported.Selections);
        Assert.Equal(Area, selection.Reference);
        Assert.Equal(Saved.Selections[0].ElementSelectors, selection.ElementSelectors);
    }

    [Fact]
    public void Moving_a_field_to_a_sibling_repeat_breaks_the_saved_scope_even_when_both_ids_still_exist()
    {
        var current = FieldCatalog<DynamicBatch>.Define(Id, root =>
            root.Repeat(Runs.FieldId, x => x.Runs, run =>
            {
                run.Repeat(Peaks.FieldId, x => x.Rows, row => row.Id, peak =>
                    peak.Field(new("raw-area"), row => row.Area));
                run.Repeat(new("filtered"), x => x.Rows, row => row.Id, peak =>
                    peak.Field(Area.FieldId, row => row.Area));
            }));

        Assert.True(current.TryGetField(Peaks, out _));
        Assert.True(current.TryGetField(Area, out _));
        AssertInvalidSelection(current);
    }

    [Fact]
    public void Widening_a_dynamic_key_requires_explicit_migration_even_if_the_payload_fits()
    {
        var current = FieldCatalog<DynamicBatch>.Define(Id, root =>
            root.Repeat(Runs.FieldId, x => x.Runs, run =>
                run.Repeat(Peaks.FieldId, x => x.Rows, row => (long)row.Id, peak =>
                    peak.Field(Area.FieldId, row => row.Area))));

        AssertInvalidSelection(current);
        var migrated = current.Prepare(new FieldSelection(Area,
            ElementSelector.ByIndex(Runs, 1), ElementSelector.ByKey(Peaks, 7L))).Export();
        Assert.Equal(new CatalogKeyToken("int64", 1, "7"), migrated.Selections[0].ElementSelectors[1].Key);
        var input = new DynamicBatch([new(null), new([new(7, 12)])]);
        var value = Assert.Single(current.Restore(migrated).Read(input));
        Assert.Equal(12d, Assert.IsType<FieldValue.Present>(value).Scalar.Value);
    }

    private static void AssertInvalidSelection(FieldCatalog<DynamicBatch> current)
    {
        var error = Assert.Single(Assert.Throws<FieldSelectionRestoreException>(() => current.Restore(Saved)).Errors);
        Assert.Equal(0, error.SelectionIndex);
        Assert.Equal(Area, error.Reference);
    }
}
