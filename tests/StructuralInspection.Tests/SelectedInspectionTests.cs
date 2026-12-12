using Xunit;

namespace StructuralInspection.Tests;

public sealed class SelectedInspectionTests
{
    private static FieldReference Report(string path) => new(new("report"), new("auto:m:Rows" + path));
    private static readonly FieldReference Rows = Report("");
    private static readonly FieldReference Name = Report("/e/m:Name");
    private static readonly FieldReference Cost = Report("/e/m:Cost");

    private static FieldCatalog<FilterReport> Create(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<FilterReport>(Rows.CatalogId)
        : FilterReport.CreateFieldCatalog();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Single_input_uses_only_its_own_predicate_and_preserves_positions(bool reflection)
    {
        var catalog = Create(reflection);
        int predicates = 0;
        var filter = ElementSelector.Where<string>(Rows, Name, name =>
        {
            Interlocked.Increment(ref predicates);
            return name.Contains("Pump", StringComparison.Ordinal);
        });
        var selected = catalog.Prepare(new FieldSelection(Cost, filter), new FieldSelection(Name, filter));
        var before = new FilterReport([new("Valve", 10), new("Pump", 20), new("Motor", 30)]);
        var tree = selected.Inspect(before);
        Assert.Equal(0, predicates);
        Assert.All(before.Rows, row => Assert.Equal(0, row.NameReads + row.CostReads));

        var items = Assert.Single(tree.GetChildren());
        var row = Assert.Single(items.GetChildren());
        Assert.Equal(1, Assert.IsType<PathSegment.Index>(row.Segment).Position);
        Assert.All(before.Rows, item => Assert.Equal(0, item.CostReads));
        Assert.Equal(3, predicates);
        var projection = tree.Project()!;
        Assert.Contains("20", projection.RenderMarkdown());
        Assert.Contains("Pump", projection.RenderHtml());
        Assert.Equal(3, predicates);
        Assert.All(before.Rows, item => Assert.Equal(1, item.NameReads));
        Assert.Equal(new[] { 0, 1, 0 }, before.Rows.Select(item => item.CostReads));

        // A standalone inspection is not a comparison against an empty input.
        var after = new FilterReport([new("Valve", 11), new("Fan", 25), new("Motor", 31)]);
        Assert.Empty(Assert.Single(selected.Inspect(after).GetChildren()).GetChildren());
        Assert.All(after.Rows, item => Assert.Equal(0, item.CostReads));
        var comparison = selected.CompareStructure(before, after);
        Assert.Equal(2, comparison.Changes.Count());
        Assert.All(comparison.Changes, change => Assert.IsType<Change.Modified>(change));
        Assert.Contains(comparison.After.EnumerateScalars(), x => x.Scalar.Value is 25);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Display_filter_keeps_only_matching_values_without_replacing_their_original_types(bool reflection)
    {
        var catalog = Create(reflection);
        var presentation = catalog.CreatePresentation(FieldFormat.For<int>(Cost,
            (cost, _) => cost > 10 ? "採用" : "対象外"));
        var filter = ElementSelector.WhereDisplayValue(Rows, Cost, PresentationContext.Current,
            text => text == "採用", presentation);
        var selected = catalog.Prepare(new FieldSelection(Cost, filter));
        var input = new FilterReport([new("a", 10), new("b", 20)]);
        var tree = selected.Inspect(input);
        Assert.Equal(20, Assert.Single(tree.EnumerateScalars()).Scalar.Value);
        Assert.Contains("採用", tree.RenderMarkdown(PresentationContext.Current, new() { Presentation = presentation }));
        Assert.All(input.Rows, row =>
        {
            Assert.Equal(0, row.NameReads);
            Assert.Equal(1, row.CostReads);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_selections_use_original_paths_and_distinguish_absence_from_null(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<SelectionInput>(new("study"))
            : SelectionInput.CreateFieldCatalog();
        FieldReference Field(string path) => new(catalog.Id, new("auto:m:Groups" + path));
        FieldSelection Choose(int index) => new(Field("/e/e/m:Area"),
            ElementSelector.ByKey(Field(""), "a"), ElementSelector.ByIndex(Field("/e"), index));
        var input = new SelectionInput(null, new Dictionary<string, IReadOnlyList<SelectionRow>>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = [new(0), new(null), new(2), new(3)],
            ["B"] = [new(4)]
        });
        var selected = catalog.Prepare(Choose(3), Choose(9), Choose(1));
        var tree = selected.Inspect(input);
        var columns = tree.EnumerateScalars().ToArray();
        Assert.Equal(new object?[] { null, 3d }, columns.Select(c => c.Scalar.Value));
        Assert.Equal(new[] { 1, 3 }, columns.Select(c => Assert.Single(c.Path.OfType<PathSegment.Index>()).Position));
        Assert.All(columns, c => Assert.Equal("A", Assert.Single(c.Path.OfType<PathSegment.Key>()).Value));
        Assert.Equal(new[] { 0, 1, 0, 1 }, input.Groups["A"].Select(item => item.Reads));
        Assert.Equal(0, input.Groups["B"][0].Reads);

        // Read preserves selection order, including the missing requested row.
        var read = selected.Read(input).ToArray();
        Assert.Equal(columns[1].Path, Assert.IsType<FieldValue.Present>(read[0]).Path);
        Assert.IsType<FieldValue.Missing>(read[1]);
        Assert.Equal(columns[0].Path, Assert.IsType<FieldValue.Present>(read[2]).Path);
        foreach (var (path, scalar) in columns)
        {
            Assert.True(tree.TryGetNode(path, out var node));
            Assert.Same(scalar, node);
        }
        Assert.False(tree.CompareStructure(selected.CompareStructure(input, input).Before).HasChanges);

        var missingParent = catalog.Prepare(new FieldSelection(new(catalog.Id, new("auto:m:Rows/e/m:Area")),
            ElementSelector.ByIndex(new(catalog.Id, new("auto:m:Rows")), 0)));
        var ancestor = Assert.IsType<FieldValue.NullAncestor>(Assert.Single(missingParent.Read(input)));
        var parent = Assert.Single(missingParent.Inspect(input).EnumerateScalars());
        Assert.Null(parent.Scalar.Value);
        Assert.Equal(ancestor.Path, parent.Path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_key_and_value_form_one_entry_and_keep_the_original_key(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(new("inventory"))
            : InventoryCatalog.CreateFieldCatalog();
        FieldReference Price(string suffix) => new(catalog.Id, new("auto:m:Prices" + suffix));
        var byKey = ElementSelector.ByKey(Price(""), "a");
        var key = new FieldSelection(Price("/k"), byKey);
        var value = new FieldSelection(Price("/e"), byKey);
        var input = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            { ["A"] = 42, ["B"] = 7 });
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<InventoryCatalog>().Member(x => x.Prices).AsEntries();
        var entries = builder.Build();
        var keyOnly = catalog.Prepare(key).Inspect(input);
        var keyLeaf = Assert.Single(keyOnly.EnumerateScalars());
        Assert.Equal("A", keyLeaf.Scalar.Value);
        var keyEntry = Assert.Single(keyOnly.Project(entries)!.EnumerateRows(), r => r.Node.Role == ProjectionRole.MapEntry);
        Assert.Equal(ProjectionRole.MapKey, Assert.Single(keyEntry.Node.Children).Role);
        var tree = catalog.Prepare(key, value).Inspect(input);
        var leaf = Assert.Single(tree.EnumerateScalars());
        Assert.Equal(42, leaf.Scalar.Value);
        Assert.Equal(keyLeaf.Path, leaf.Path);
        var view = tree.Project(entries)!;
        Assert.Single(view.EnumerateRows(), r => r.Node.Role == ProjectionRole.MapEntry);
        Assert.Single(view.EnumerateRows(), r => r.Node.Role == ProjectionRole.MapKey);
        Assert.Contains("42", view.RenderMarkdown());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Calculated_fields_and_failures_are_shared_only_within_the_returned_tree(bool reflection)
    {
        var tax = reflection ? ReflectionInspection.CreateFieldCatalog<TaxReport>(new("tax"))
            : TaxReport.CreateFieldCatalog();
        int maps = 0;
        var catalog = Create(reflection).ExtendElement(Rows, tax, (FilterRow row) =>
        {
            Interlocked.Increment(ref maps);
            if (row.Id == "invalid") throw new InvalidOperationException("row");
            return new TaxReport(new(row.Cost));
        });
        var index = ElementSelector.ByIndex(Rows, 1);
        var selected = catalog.Prepare(new FieldSelection(new(tax.Id, new("amount")), index),
            new FieldSelection(new(tax.Id, new("auto:m:Total")), index));
        var skipped = new FilterRow("skip", 0);
        var input = new FilterReport([skipped, new("row", 100)]);
        var tree = selected.Inspect(input);
        Assert.Equal(0, maps);
        Parallel.For(0, 8, _ => Assert.Equal(new object?[] { 10, 110 }, tree.EnumerateScalars().Select(s => s.Scalar.Value)));
        Assert.Contains("110", tree.RenderHtml());
        Assert.Equal(1, maps);
        Assert.Equal(0, skipped.CostReads);
        Assert.Equal(1, input.Rows[1].CostReads);
        var failing = selected.Inspect(new([skipped, new("bad", 20, "invalid")]));
        Assert.Equal(1, maps);
        var error = Assert.Throws<InvalidOperationException>(() => failing.EnumerateScalars().First());
        Assert.Equal("row", error.Message);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => failing.Project()));
        Assert.Equal(2, maps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Independently_inspected_roots_retain_field_equality(bool reflection)
    {
        var catalog = Create(reflection).WithComparer(Name, StringComparer.OrdinalIgnoreCase);
        var selected = catalog.Prepare(new FieldSelection(Name, ElementSelector.All(Rows)));
        var before = new FilterReport([new("Motor", 10)]);
        var after = new FilterReport([new("motor", 12)]);
        Assert.False(selected.Inspect(before).CompareStructure(selected.Inspect(after)).HasChanges);
        Assert.False(selected.CompareStructure(before, after).HasChanges);
        Assert.Equal(0, before.Rows[0].CostReads + after.Rows[0].CostReads);
    }
}
