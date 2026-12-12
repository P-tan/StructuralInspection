using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("typed-filter")]
public sealed partial record TypedFilterInput(IReadOnlyList<TypedPositionalRow?> Rows);

public class FilterAncestorRow
{
    public int Value => 1;
}

[GenerateFieldCatalog("ancestor")]
public sealed partial class FilterAncestorInput : FilterAncestorRow
{
    public IReadOnlyList<FilterAncestorRow> Rows => new FilterAncestorRow[] { this };
}

[GenerateFieldCatalog("keyed-filter")]
public sealed partial record KeyedFilterInput(IReadOnlyList<KeyedFilterRow> Rows);

public sealed record KeyedFilterRow(string Id, bool Active, int Value);

public sealed class V4TypedFilterTests
{
    private static FieldSelection Select<T>(string catalog, string name, Func<T, bool> test)
    {
        var rows = new FieldReference(new(catalog), new("auto:m:Rows"));
        var field = new FieldReference(new(catalog), new("auto:m:Rows/e/m:" + name));
        return new(field, ElementSelector.Where<T>(rows, field, test));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Predicate_and_comparison_share_one_column_and_skip_null_rows(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<TypedFilterInput>(new("typed-filter"))
            : TypedFilterInput.CreateFieldCatalog();
        int calls = 0;
        var selected = catalog.Prepare(Select<int>("typed-filter", "A", a =>
        {
            Interlocked.Increment(ref calls);
            return a == 1;
        }));
        TypedPositionalRow?[] before = [new(1, 10), null, new(3, 30)];
        List<TypedPositionalRow?> after = [new(2, 20), null, new(4, 40)];
        var comparison = selected.CompareStructure(new(before), new(after));
        Assert.Equal(0, calls);
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(1, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(2, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        Assert.Same(change, Assert.Single(comparison.Changes));
        Assert.Equal(4, calls);
        foreach (var row in before.Concat(after).OfType<TypedPositionalRow>())
        {
            Assert.Equal(1, row.AReads());
            Assert.Equal(0, row.BReads());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Derived_ancestor_returned_as_a_base_row_still_detects_a_cycle(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<FilterAncestorInput>(new("ancestor"))
            : FilterAncestorInput.CreateFieldCatalog();
        var selected = catalog.Prepare(Select<int>("ancestor", "Value", _ => true));
        var values = selected.Read(new());
        var error = Assert.Throws<InvalidOperationException>(() => values.ToArray());
        Assert.Equal("Cycle in inspection input.", error.Message);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => values.ToArray()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Failed_predicate_runs_once_without_reading_other_columns(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<TypedFilterInput>(new("typed-filter"))
            : TypedFilterInput.CreateFieldCatalog();
        int calls = 0;
        var selected = catalog.Prepare(Select<int>("typed-filter", "A", _ =>
        {
            calls++;
            throw new FormatException();
        }));
        TypedPositionalRow?[] rows = [new(1, 10)];
        var values = selected.Read(new(rows));
        var error = Assert.Throws<FormatException>(() => values.ToArray());
        Assert.Same(error, Assert.Throws<FormatException>(() => values.ToArray()));
        Assert.Equal(1, calls);
        Assert.Equal(1, rows[0]!.AReads());
        Assert.Equal(0, rows[0]!.BReads());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Opposite_side_filter_uses_key_policy_and_ignores_unmatched_inactive_rows(bool reflection)
    {
        var config = InspectionConfiguration.CreateBuilder();
        config.For<KeyedFilterRow>().Key(r => r.Id, StringComparer.OrdinalIgnoreCase, "case");
        var options = config.Build();
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<KeyedFilterInput>(new("keyed-filter"), options)
            : KeyedFilterInput.CreateFieldCatalog(options);
        FieldReference Field(string suffix) => new(catalog.Id, new("auto:m:Rows" + suffix));
        var active = ElementSelector.Where<bool>(Field(""), Field("/e/m:Active"), value => value);
        var selected = catalog.Prepare(new FieldSelection(Field("/e/m:Value"), active));
        KeyedFilterRow[] before = [new("A", true, 1), new("B", false, 2), new("C", false, 3)];
        KeyedFilterRow[] after = [new("b", true, 4), new("D", false, 5), new("a", false, 6)];
        var changes = selected.CompareStructure(new(before), new(after)).Changes.ToArray();
        Assert.Equal(3, changes.Length);
        Assert.Single(changes.OfType<Change.Reordered>());
        Assert.Equal([(2, 4), (1, 6)], changes.OfType<Change.Modified>().Select(change => (
            Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(change.Before).Value),
            Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(change.After).Value))));
    }
}
