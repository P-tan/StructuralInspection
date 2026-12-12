using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("report")]
public sealed partial record FilterReport(IReadOnlyList<FilterRow> Rows);

[GenerateFieldCatalog("departments")]
public sealed partial record FilterDepartments(IReadOnlyDictionary<string, FilterReport> Groups);

public sealed record FilterDetail(string? Label);

public sealed class FilterRow(string name, int cost, string id = "x")
{
    private int names, costs;
    public string Id => id;
    public LocalizedMode Mode { get; init; }
    public double Measurement { get; init; }
    public FilterDetail? Detail { get; init; }
    public string Name { get { Interlocked.Increment(ref names); return name; } }
    public int Cost { get { Interlocked.Increment(ref costs); return cost; } }
    public int Other => throw new InvalidOperationException();
    internal int NameReads => names;
    internal int CostReads => costs;
}

public sealed class FieldFilterTests
{
    private const string Rows = "auto:m:Rows";
    private const string Name = Rows + "/e/m:Name";
    private const string Cost = Rows + "/e/m:Cost";
    private static FieldCatalog<FilterReport> Create(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<FilterReport>(new("report"))
        : FilterReport.CreateFieldCatalog();

    private static FieldReference Field(string id) => new(new("report"), new(id));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Filtered_costs_keep_original_positions_and_skip_unmatched_values(bool reflection, bool allNames)
    {
        var catalog = Create(reflection);
        var match = ElementSelector.Where<string>(Field(Rows), Field(Name), name => name == "Pump");
        var costs = new FieldSelection(Field(Cost), match);
        var view = allNames
            ? catalog.Prepare(costs, new FieldSelection(Field(Name), ElementSelector.All(Field(Rows))))
            : catalog.Prepare(costs);
        var before = new FilterReport([new("Pump", 1), new("Other", 2), new("X", 3)]);
        var after = new FilterReport([new("Pump", 4), new("Other", 5), new("Pump", 6)]);
        var comparison = view.CompareStructure(before, after);
        var changes = comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(allNames ? 3 : 2, changes.Length);
        var costChanges = changes.Where(c => catalog.TryGetField(c, out var field) && field.Reference == Field(Cost));
        Assert.Equal([(0, 1, 4), (2, 3, 6)], costChanges.Select(c => (
            Assert.IsType<PathSegment.Index>(c.Path.Parent!.LastSegment).Position,
            Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(c.Before).Value),
            Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(c.After).Value))));
        foreach (var input in new[] { before, after })
        {
            Assert.All(input.Rows, row => Assert.Equal(1, row.NameReads));
            Assert.Equal([1, 0, 1], input.Rows.Select(row => row.CostReads));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Display_predicate_uses_translated_values_and_does_not_change_comparison(bool reflection)
    {
        var catalog = Create(reflection);
        var mode = Field(Rows + "/e/m:Mode");
        var ja = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
        var en = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("en-US"));
        var enabled = new FilterRow("Pump", 100) { Mode = LocalizedMode.Enabled };
        var disabled = new FilterRow("Valve", 120) { Mode = LocalizedMode.Disabled };
        var before = new FilterReport([enabled]);
        var after = new FilterReport([disabled]);
        PreparedFieldSelection<FilterReport> Search(PresentationContext context)
            => catalog.Prepare(new FieldSelection(Field(Cost), ElementSelector.WhereDisplayValue(
                Field(Rows), mode, context, text => text.Contains("有効", StringComparison.Ordinal))));
        var selected = Search(ja);
        Assert.Empty(Search(en).Read(before));
        Assert.Equal(0, enabled.CostReads);
        Assert.Single(selected.Read(before));
        Assert.Empty(selected.Read(after));
        var change = Assert.IsType<Change.Modified>(Assert.Single(selected.CompareStructure(before, after).Changes));
        Assert.Equal(100, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(120, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        var raw = ElementSelector.Where<LocalizedMode>(Field(Rows), mode, value => value == LocalizedMode.Enabled);
        Assert.Single(catalog.Prepare(new FieldSelection(Field(Cost), raw)).Read(before));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(new FieldSelection(Field(Cost),
            ElementSelector.Where<string>(Field(Rows), mode, _ => true))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Formatted_search_shares_the_predicate_but_compares_original_numbers(bool reflection)
    {
        var catalog = Create(reflection);
        int calls = 0;
        var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"));
        var builder = PresentationConfiguration.CreateBuilder();
        builder.For<FilterRow>().Member(x => x.Measurement).Formatter((v, c) =>
        {
            Interlocked.Increment(ref calls);
            return v.ToString("F1", c);
        });
        var number = Field(Rows + "/e/m:Measurement");
        var match = ElementSelector.WhereDisplayValue(Field(Rows), number, context, text => text == "1,2", builder.Build());
        var selected = catalog.Prepare(new FieldSelection(number, match), new FieldSelection(Field(Cost), match));
        var before = new FilterReport([new("Pump", 7) { Measurement = 1.21 }]);
        var after = new FilterReport([new("Pump", 7) { Measurement = 1.23 }]);
        var values = selected.Read(before);
        Assert.Equal(0, calls);
        Assert.Equal(2, values.Count());
        Assert.Equal(2, values.Count());
        Assert.Equal(1, calls);
        Assert.IsType<Change.Modified>(Assert.Single(selected.CompareStructure(before, after).Changes));
        Assert.Equal(3, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Either_side_can_match_after_reordering_and_renaming_without_false_additions(bool reflection)
    {
        var config = InspectionConfiguration.CreateBuilder();
        config.For<FilterRow>().Key(x => x.Id, StringComparer.OrdinalIgnoreCase, "case");
        var options = config.Build();
        var catalog = (reflection ? ReflectionInspection.CreateFieldCatalog<FilterReport>(new("report"), options)
            : FilterReport.CreateFieldCatalog(options)).Plan;
        var filter = new CatalogPlan<FilterReport>.Binding.Filter(Rows, Name, typeof(string),
            value => ((string)value!).Contains("Pump", StringComparison.Ordinal));
        var costs = catalog.Prepare(Cost, filter);
        var left = new[] { new FilterRow("Pump A", 100, "A"), new FilterRow("Fan", 3, "F"), new FilterRow("Valve", 5, "B") };
        var right = new[] { new FilterRow("Pump B", 15, "b"), new FilterRow("Valve A", 120, "a"), new FilterRow("Fan", 4, "F") };
        var comparison = catalog.CompareSelected(catalog.Open(new(left)), catalog.Open(new(right)), [costs]);
        Assert.All(left.Concat(right), r => Assert.Equal(0, r.NameReads + r.CostReads));
        var changes = comparison.Changes.ToArray();
        Assert.Single(changes.OfType<Change.Reordered>());
        Assert.Equal(3, changes.Length);
        var modified = changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(2, modified.Length);
        Assert.Contains(modified, change => change.Before is InspectionNode.Scalar { Value: 100 } &&
            change.After is InspectionNode.Scalar { Value: 120 });
        Assert.Contains(modified, change => change.Before is InspectionNode.Scalar { Value: 5 } &&
            change.After is InspectionNode.Scalar { Value: 15 });
        Assert.Contains("120", comparison.RenderHtml());
        Assert.All(left.Concat(right), r => Assert.Equal(1, r.NameReads));
        Assert.Equal(0, left[1].CostReads + right[2].CostReads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_predicate_resolves_the_corresponding_group_by_key_and_skips_null_ancestors(bool reflection)
    {
        var catalog = (reflection ? ReflectionInspection.CreateFieldCatalog<FilterDepartments>(new("departments"))
            : FilterDepartments.CreateFieldCatalog()).Plan;
        const string groups = "auto:m:Groups";
        const string rows = groups + "/e/m:Rows";
        int calls = 0;
        var filter = new CatalogPlan<FilterDepartments>.Binding.Filter(rows, rows + "/e/m:Detail/m:Label",
            typeof(string), value => { calls++; return value is null; });
        var costs = catalog.Prepare(rows + "/e/m:Cost", new CatalogPlan<FilterDepartments>.Binding.All(groups), filter);
        var ignored = new FilterRow("irrelevant", 99);
        var first = new FilterRow("first", 5) { Detail = new(null) };
        var second = new FilterRow("second", 15) { Detail = new("label") };
        var before = catalog.Open(new(new Dictionary<string, FilterReport>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = new([first]), ["B"] = new([ignored])
        }));
        var after = catalog.Open(new(new Dictionary<string, FilterReport>(StringComparer.OrdinalIgnoreCase)
        {
            ["B"] = new([ignored]), ["a"] = new([second])
        }));
        Assert.Empty(costs.Read(after));
        var comparison = catalog.CompareSelected(before, after, [costs]);
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal("a", Assert.Single(change.Path.OfType<PathSegment.Key>()).Value);
        Assert.Equal(0, ignored.CostReads);
        Assert.Equal(1, first.CostReads);
        Assert.Equal(1, second.CostReads);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void By_position_keeps_original_index_and_counts_only_matching_added_rows()
    {
        var catalog = Create(false).Plan;
        var filter = new CatalogPlan<FilterReport>.Binding.Filter(Rows, Name, typeof(string),
            value => ((string)value!).StartsWith("Pump", StringComparison.Ordinal));
        var costs = catalog.Prepare(Cost, filter);
        var left = catalog.Open(new([new("No", 0), new("Pump", 1)]));
        var right = catalog.Open(new([new("No", 9), new("Valve", 2), new("No", 10), new("Pump", 3)]));
        var changes = catalog.CompareSelected(left, right, [costs]).Changes.ToArray();
        Assert.Equal(2, changes.Length);
        Assert.Equal(1, Assert.IsType<PathSegment.Index>(Assert.IsType<Change.Modified>(changes[0]).Path.Parent!.LastSegment).Position);
        Assert.Equal(3, Assert.IsType<PathSegment.Index>(Assert.IsType<Change.Added>(changes[1]).Path.LastSegment).Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Partial_match_reads_only_matching_values_and_shares_decisions(bool reflection)
    {
        int calls = 0;
        var catalog = Create(reflection).Plan;
        var filter = new CatalogPlan<FilterReport>.Binding.Filter(Rows, Name, typeof(string), value =>
        {
            Interlocked.Increment(ref calls);
            return ((string)value!).Contains("Pump", StringComparison.OrdinalIgnoreCase);
        });
        var costs = catalog.Prepare(Cost, filter);
        var names = catalog.Prepare(Name, filter);
        var rows = new[] { new FilterRow("Valve", 1), new FilterRow("Main pump", 2), new FilterRow("Pump B", 3) };
        var input = catalog.Open(new(rows));
        var values = costs.Read(input);
        Assert.Equal(0, calls);
        var first = values.First();
        Assert.Equal(2, Assert.IsType<InspectionNode.Scalar>(first.Node).Value);
        Assert.Equal(1, Assert.IsType<PathSegment.Index>(first.Path.Parent!.LastSegment).Position);
        Assert.Equal(2, calls);
        Assert.Equal(0, rows[2].NameReads);
        Parallel.For(0, 10, _ =>
        {
            Assert.Equal(2, values.Count());
            Assert.Equal(2, names.Read(input).Count());
        });
        Assert.Equal(3, calls);
        Assert.Equal(new[] { 1, 1, 1 }, rows.Select(r => r.NameReads));
        Assert.Equal(new[] { 0, 1, 1 }, rows.Select(r => r.CostReads));
        Assert.Empty(costs.Read(catalog.Open(new([new FilterRow("Valve", 7)]))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_key_predicate_uses_actual_keys_and_rejects_unrelated_fields(bool reflection)
    {
        var catalog = (reflection ? ReflectionInspection.CreateFieldCatalog<InventoryCatalog>(new("inventory"))
            : InventoryCatalog.CreateFieldCatalog()).Plan;
        const string prices = "auto:m:Prices";
        var filter = new CatalogPlan<InventoryCatalog>.Binding.Filter(prices, prices + "/k", typeof(string),
            key => ((string)key!).StartsWith("Pump", StringComparison.Ordinal));
        var selection = catalog.Prepare(prices + "/e", filter);
        var input = new InventoryCatalog(new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Pump1"] = 12, ["pump2"] = 30, ["Other"] = 15
        });
        var value = Assert.Single(selection.Read(catalog.Open(input)));
        Assert.Equal(12, Assert.IsType<InspectionNode.Scalar>(value.Node).Value);
        Assert.Equal("Pump1", Assert.IsType<PathSegment.Key>(value.Path.LastSegment).Value);
        Assert.Throws<ArgumentException>(() => catalog.Prepare(prices + "/e", filter with { Field = "auto:m:Names/e" }));
        Assert.Throws<ArgumentException>(() => catalog.Prepare(prices + "/e", filter with { ValueType = typeof(int) }));
    }

    [Fact]
    public void Predicate_failure_is_memoized_without_reading_the_payload()
    {
        int calls = 0;
        var catalog = Create(false).Plan;
        var filter = new CatalogPlan<FilterReport>.Binding.Filter(Rows, Name, typeof(string), _ =>
        {
            calls++;
            throw new FormatException();
        });
        var row = new FilterRow("Pump", 10);
        var results = catalog.Prepare(Cost, filter).Read(catalog.Open(new([row])));
        var error = Assert.Throws<FormatException>(() => results.First());
        Assert.Same(error, Assert.Throws<FormatException>(() => results.First()));
        Assert.Equal(1, calls);
        Assert.Equal(0, row.CostReads);
    }
}
