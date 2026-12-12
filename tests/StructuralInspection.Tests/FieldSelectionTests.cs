using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("study")]
public sealed partial record SelectionInput(IReadOnlyList<SelectionRow?>? Rows,
    IReadOnlyDictionary<string, IReadOnlyList<SelectionRow>> Groups)
{
    public int Unselected => throw new InvalidOperationException();
}

public sealed class SelectionRow(double? area)
{
    private int reads;
    public double? Area { get { Interlocked.Increment(ref reads); return area; } }
    public int Other => throw new InvalidOperationException();
    internal int Reads => reads;
}

public sealed class FieldSelectionTests
{
    private static FieldReference Field(string id) => new(new("study"), new(id));
    private static readonly FieldReference Rows = Field("auto:m:Rows");
    private static readonly FieldReference Area = Field("auto:m:Rows/e/m:Area");
    private static readonly FieldReference Groups = Field("auto:m:Groups");
    private static readonly FieldReference Inner = Field("auto:m:Groups/e");
    private static readonly FieldReference NestedArea = Field("auto:m:Groups/e/e/m:Area");

    private static FieldCatalog<SelectionInput> Create(bool reflection)
        => reflection ? ReflectionInspection.CreateFieldCatalog<SelectionInput>(new("study"))
                      : SelectionInput.CreateFieldCatalog();

    private static SelectionInput Input(params SelectionRow?[] rows)
        => new(rows, new Dictionary<string, IReadOnlyList<SelectionRow>>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = [new SelectionRow(3), new SelectionRow(7)]
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_key_policy_rejects_duplicate_matches_before_returning_a_second_value(bool reflection)
    {
        var catalog = Create(reflection);
        FieldSelection Select(string key) => new(NestedArea, ElementSelector.ByKey(Groups, key), ElementSelector.ByIndex(Inner, 0));
        var batch = catalog.Prepare(Select("A"), Select("a"));
        var input = Input();
        using var results = batch.Read(input).GetEnumerator();
        Assert.True(results.MoveNext());
        Assert.Throws<ArgumentException>(() => results.MoveNext());
        Assert.Equal(1, input.Groups["A"][0].Reads);
        Assert.Equal(0, input.Groups["A"][1].Reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nested_bindings_are_checked_from_outer_to_inner(bool reflection)
    {
        var catalog = Create(reflection);
        var outer = ElementSelector.ByKey(Groups, "a");
        var inner = ElementSelector.ByIndex(Inner, 1);
        var bindings = new[] { outer, inner };
        var selection = new FieldSelection(NestedArea, bindings);
        bindings[0] = inner;
        Assert.Same(outer, selection.ElementSelectors[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<ElementSelector>)selection.ElementSelectors).Clear());
        var prepared = catalog.Prepare(selection);
        var input = Input();
        var result = Assert.IsType<FieldValue.Present>(Assert.Single(prepared.Read(input)));
        Assert.Equal(7d, result.Scalar.Value);
        Assert.Equal(0, input.Groups["a"][0].Reads);
        Assert.Equal(1, input.Groups["a"][1].Reads);
        var foreign = new FieldReference(new("foreign"), Groups.FieldId);
        var wrongOwner = new FieldReference(new("foreign"), NestedArea.FieldId);
        foreach (var invalid in new FieldSelection[]
        {
            new(wrongOwner, outer, inner), new(NestedArea, ElementSelector.ByKey(foreign, "a"), inner),
            new(NestedArea, inner, outer), new(NestedArea, outer), new(NestedArea, outer, inner, inner),
            new(NestedArea, ElementSelector.ByKey(Groups, 1), inner), new(Area, ElementSelector.ByKey(Rows, 1)),
            new(NestedArea, ElementSelector.ByIndex(Groups, 0), inner), new(Rows), new(Field("unknown"))
        })
            Assert.Throws<ArgumentException>(() => catalog.Prepare(invalid));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Distinguishes_missing_row_null_parent_and_present_null(bool reflection)
    {
        var catalog = Create(reflection);
        var selection = catalog.Prepare(new FieldSelection(Area, ElementSelector.ByIndex(Rows, 2)));
        FieldValue Read(SelectionInput input) => Assert.Single(selection.Read(input));
        Assert.IsType<FieldValue.Missing>(Read(Input()));
        Assert.IsType<FieldValue.NullAncestor>(Read(Input() with { Rows = null }));
        Assert.IsType<FieldValue.NullAncestor>(Read(Input(null, null, null)));
        var present = Assert.IsType<FieldValue.Present>(Read(Input(null, null, new SelectionRow(null))));
        Assert.Null(present.Scalar.Value);
        var all = catalog.Prepare(new FieldSelection(Area, ElementSelector.All(Rows)));
        Assert.Empty(all.Read(Input()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_is_lazy_repeatable_and_preserves_request_identity(bool reflection)
    {
        var catalog = Create(reflection);
        var first = new FieldSelection(Area, ElementSelector.ByIndex(Rows, 0));
        var second = new FieldSelection(Area, ElementSelector.ByIndex(Rows, 1));
        var original = new[] { second, first };
        var prepared = catalog.Prepare(original);
        original[0] = first;
        Assert.Throws<ArgumentException>(() => catalog.Prepare(original));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(first, new FieldSelection(Area, ElementSelector.All(Rows))));
        var row = new SelectionRow(5);
        var input = Input(row, new SelectionRow(8));
        var values = prepared.Read(input);
        Assert.Equal(0, row.Reads);
        Assert.Same(second, values.First().Selection);
        Assert.Equal(0, row.Reads);
        var present = Assert.IsType<FieldValue.Present>(values.Last());
        Assert.Same(first, present.Selection);
        Assert.Same(present.Scalar, Assert.IsType<FieldValue.Present>(values.Last()).Scalar);
        Assert.Equal(1, row.Reads);
        Assert.All(prepared.Read(Input()), item => Assert.IsType<FieldValue.Missing>(item));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compare_reuses_the_comparison_engine_without_visiting_unselected_values(bool reflection)
    {
        var catalog = Create(reflection);
        var prepared = catalog.Prepare(new FieldSelection(Area, ElementSelector.ByIndex(Rows, 1)));
        var old = new SelectionRow(3);
        var current = new SelectionRow(9);
        var skipped = new SelectionRow(1);
        var comparison = prepared.CompareStructure(Input(skipped, old), Input(null, current));
        Assert.Equal(0, old.Reads + current.Reads);
        Assert.True(comparison.HasChanges);
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(1, Assert.IsType<PathSegment.Index>(change.Path.Parent!.LastSegment).Position);
        Assert.Contains("Area", comparison.RenderMarkdown());
        Assert.Contains("Area", comparison.RenderHtml());
        Assert.Equal(1, old.Reads);
        Assert.Equal(1, current.Reads);
        Assert.Equal(0, skipped.Reads);
    }

    [Fact]
    public void Invalid_selections_are_rejected_and_equal_key_sets_have_no_changes()
    {
        var catalog = SelectionInput.CreateFieldCatalog();
        Assert.Throws<ArgumentException>(() => catalog.Prepare());
        Assert.Throws<ArgumentNullException>(() => catalog.Prepare(null!));
        Assert.Throws<ArgumentNullException>(() => catalog.Prepare([null!]));
        Assert.Throws<ArgumentNullException>(() => new FieldSelection(null!));
        Assert.Throws<ArgumentNullException>(() => new FieldSelection(Area, [null!]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ElementSelector.ByIndex(Rows, -1));
        var keys = catalog.Prepare(new FieldSelection(Field("auto:m:Groups/k"), ElementSelector.All(Groups)));
        var result = Assert.IsType<FieldValue.Present>(Assert.Single(keys.Read(Input())));
        Assert.True(result.IsMapKey);
        Assert.Equal("A", result.Scalar.Value);
        Assert.False(keys.CompareStructure(Input(), Input()).HasChanges);
    }
}
