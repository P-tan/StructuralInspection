using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("analysis")]
public sealed partial record DynamicRun([property: FieldId("Rows")] IReadOnlyList<DynamicRow>? Rows);
public sealed record DynamicRow([property: InspectionKey, FieldId("Id")] int Id, [property: FieldId("Area")] double Area);
public sealed record DynamicBatch(IReadOnlyList<DynamicRun> Runs);

public sealed class DynamicFieldTests
{
    private static readonly CatalogId Id = new("analysis");
    private static FieldReference Ref(string id) => new(Id, new(id));

    [Fact]
    public void Three_sources_restore_the_same_selection_and_match_by_key()
    {
        var a = DynamicRun.CreateFieldCatalog();
        var b = ReflectionInspection.CreateFieldCatalog<DynamicRun>(Id);
        var c = FieldCatalog<DynamicRun>.Define(Id, fields =>
            fields.Repeat(new("Rows"), r => r.Rows, row => row.Id, row =>
            {
                row.Field(new("Id"), x => x.Id);
                row.Field(new("Area"), x => x.Area);
            }));
        var selection = a.Prepare(new FieldSelection(Ref("Area"), ElementSelector.ByKey(Ref("Rows"), 7))).Export();
        var before = new DynamicRun([new(8, 5), new(7, 3)]);
        var after = new DynamicRun([new(7, 8), new(8, 6)]);
        var expected = a.Restore(selection).CompareStructure(before, after).Changes.Single().Path;
        foreach (var catalog in new[] { a, b, c })
        {
            Assert.False(catalog.IsRecursive);
            Assert.Equal(new[] { Ref("Rows"), Ref("auto:m:Rows/e") },
                catalog.EnumerateFields(maxDepth: 2).Select(f => f.Reference));
            Assert.Equal(a.EnumerateFields().Select(f => (f.Reference, f.Parent, f.Kind, f.ValueType)),
                catalog.EnumerateFields().Select(f => (f.Reference, f.Parent, f.Kind, f.ValueType)));
            var prepared = catalog.Restore(selection);
            var change = Assert.IsType<Change.Modified>(Assert.Single(prepared.CompareStructure(before, after).Changes));
            Assert.Equal(expected, change.Path);
            Assert.Equal(8d, Assert.IsType<FieldValue.Present>(prepared.Read(after).Single()).Scalar.Value);
            Assert.IsType<FieldValue.NullAncestor>(prepared.Read(new(null)).Single());
        }
    }

    [Fact]
    public void Nested_dynamic_calculations_reuse_getters_and_skip_other_rows()
    {
        int area = 0, groups = 0;
        var catalog = FieldCatalog<DynamicBatch>.Define(Id, root =>
            root.Repeat(new("runs"), x => x.Runs, run =>
                run.Repeat(new("peaks"), x => x.Rows, x => x.Id, row =>
                {
                    row.Field(new("area"), x => { area++; return x.Area; });
                    row.Field<int>(new("unused"), _ => throw new InvalidOperationException());
                    row.Group(new("calculated"), x => { groups++; return new ReportValue<double>.Value(x.Area * 2); },
                        calc => calc.Field(new("corrected"), x => x.Data));
                })));
        var outer = ElementSelector.ByIndex(Ref("runs"), 1);
        var inner = ElementSelector.ByKey(Ref("peaks"), 7);
        var report = catalog.Prepare(new FieldSelection(Ref("area"), outer, inner),
            new FieldSelection(Ref("corrected"), outer, inner));
        var before = new DynamicBatch([new(null), new([new(7, 1), new(8, 9)])]);
        var after = new DynamicBatch([new(null), new([new(8, 8), new(7, 2)])]);
        var comparison = report.CompareStructure(before, after);
        Assert.Equal((0, 0), (area, groups));
        Assert.Equal(2, comparison.Changes.Count());
        var projection = comparison.Project();
        var settings = new RenderConfiguration { Presentation = catalog.CreatePresentation(
            FieldFormat.For<double>(Ref("corrected"), (n, c) => n.ToString("F2", c.Culture))) };
        var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Contains("4.00", projection.RenderMarkdown(context, settings));
        Assert.Contains("4.00", projection.RenderHtml(context, settings));
        Assert.Equal((2, 2), (area, groups));
    }

    [Fact]
    public void Calculated_columns_extend_generated_rows_and_restore_without_rebuilding_the_definition()
    {
        var metrics = new CatalogId("calculated");
        int reads = 0;
        var extension = FieldCatalog<DynamicRow>.Define(metrics, fields =>
        {
            foreach (int multiplier in new[] { 2, 3 })
                fields.Field(new("area-" + multiplier), row => { reads++; return row.Area * multiplier; });
        });
        var catalog = DynamicRun.CreateFieldCatalog().Extend(Ref("Rows"), extension, (DynamicRow row) => row);
        var doubled = new FieldReference(metrics, new("area-2"));
        var saved = catalog.Prepare(new FieldSelection(doubled, ElementSelector.ByKey(Ref("Rows"), 7))).Export();
        var report = catalog.Restore(saved);
        Assert.Equal(0, reads);
        var after = new DynamicRun([new(8, 10), new(7, 3)]);
        var values = report.Read(after);
        Assert.Equal(6d, Assert.IsType<FieldValue.Present>(values.Single()).Scalar.Value);
        Assert.Single(values);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Direct_scalars_can_reuse_the_existing_group_placement()
    {
        var source = ReflectionInspection.CreateFieldCatalog<CatalogMountRoot>(new("method"));
        var extension = FieldCatalog<CatalogMountRoot>.Define(new("metrics"), fields =>
            fields.Field(new("volume"), x => x.Pump!.Flow * 3));
        var plan = source.Plan.MountDirectFields("auto:m:Pump", "metrics", extension.Plan, "volume");
        var volume = plan.Prepare(CatalogPlan<CatalogMountRoot>.Qualify(new(new("metrics"), new("volume"))));
        var result = volume.Read(plan.Open(new(2))).Single();
        Assert.Equal(6d, Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
    }

    [Fact]
    public void Existing_comparison_and_presentation_rules_apply_to_user_defined_values()
    {
        var note = Ref("note");
        var value = Ref("reading");
        var catalog = FieldCatalog<string>.Define(Id, fields =>
        {
            fields.Field(note.FieldId, x => x);
            fields.Field(value.FieldId, x => (ReportValue<decimal>)new ReportValue<decimal>.Text(x));
        }).WithComparer(note, StringComparer.OrdinalIgnoreCase);
        Assert.True(catalog.TryGetField(value, out var field));
        Assert.True(field.IsNumeric);
        var selected = catalog.Prepare(new FieldSelection(note), new FieldSelection(value));
        var display = catalog.CreatePresentation(FieldFormat.Variant<ReportValue<decimal>, decimal>(
            value, (_, _) => throw new InvalidOperationException(), (v, _) => v.ToString()));
        var results = selected.Read("abc").OfType<FieldValue.Present>().ToArray();
        Assert.Equal("abc", results[1].GetDisplayValue(PresentationContext.Current, display));
        Assert.Single(selected.CompareStructure("abc", "ABC").Changes);
    }

    [Fact]
    public void Logical_groups_can_reuse_their_input_without_traversing_a_reference_cycle()
    {
        int groups = 0;
        var catalog = FieldCatalog<DynamicRow>.Define(Id, root =>
            root.Group(new("summary"), row => { groups++; return row; }, summary =>
                summary.Group(new("metrics"), row => row, metrics =>
                {
                    metrics.Field(new("double"), row => row.Area * 2);
                    metrics.Field<int>(new("unused"), _ => throw new InvalidOperationException());
                })));
        var view = catalog.Prepare(new FieldSelection(Ref("double")));
        var before = new DynamicRow(7, 5);
        var after = new DynamicRow(7, 6);
        var tree = view.Inspect(after);
        Assert.Equal(0, groups);
        Assert.Equal(12d, Assert.Single(tree.EnumerateScalars()).Scalar.Value);
        Assert.Contains("summary", tree.RenderHtml());
        Assert.Equal(1, groups);
        Assert.IsType<Change.Modified>(Assert.Single(view.CompareStructure(before, after).Changes));
        Assert.Equal(3, groups);
    }

    private sealed record Branch(string Name, IReadOnlyList<Branch> Children);

    [Fact]
    public void Finite_levels_of_the_same_type_share_the_key_getter_and_keep_original_keys()
    {
        int reads = 0;
        Func<Branch, string> key = b => { reads++; return b.Name; };
        var catalog = FieldCatalog<Branch>.Define(Id, root =>
            root.Repeat(new("rows"), x => x.Children, key, child =>
                child.Field(new("name"), key, c => c.Name == "ja" ? "名前" : "Name"),
                StringComparer.OrdinalIgnoreCase, "folded-v1"));
        var view = catalog.Prepare(new FieldSelection(Ref("name"), ElementSelector.ByKey(Ref("rows"), "A")));
        Assert.True(catalog.TryGetField(Ref("name"), out var definition));
        Assert.Equal("名前", definition.GetDisplayName(PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja"))));
        Assert.Equal(0, reads);
        static Branch Input(string code) => new("root", [new(code, []), new("B", [])]);
        var comparison = view.CompareStructure(Input("a"), Input("A"));
        Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Contains("a", comparison.RenderHtml());
        Assert.Equal(4, reads);
        Assert.Throws<ArgumentException>(() => view.Read(Input("b")).ToArray());
    }

    [Fact]
    public void Closed_builder_and_duplicate_ids_are_rejected_before_reading_input()
    {
        FieldBuilder<int>? captured = null;
        var catalog = FieldCatalog<int>.Define(Id, root =>
        {
            captured = root;
            root.Field(new("amount"), x => x);
        });
        Assert.Throws<InvalidOperationException>(() => captured!.Field(new("extra"), x => x));
        Assert.Single(catalog.EnumerateFields());
        Assert.Throws<ArgumentException>(() => FieldCatalog<int>.Define(Id, root =>
        {
            root.Field(new("amount"), x => x);
            root.Group(new("nested"), x => x.ToString(), child =>
                child.Field(new("amount"), x => x.Length));
        }));
        Assert.Throws<ArgumentNullException>(() => FieldCatalog<int>.Define(Id, null!));
    }

    [Fact]
    public void Stable_ids_survive_different_member_paths()
    {
        var dynamicCatalog = FieldCatalog<AliasRun>.Define(Id, fields =>
            fields.Field(new("area"), x => x.Raw));
        var original = AliasRun.CreateFieldCatalog().Prepare(new FieldSelection(Ref("area")));
        var restored = dynamicCatalog.Restore(original.Export());
        var source = new AliasRun(42);
        var a = Assert.IsType<FieldValue.Present>(Assert.Single(original.Read(source)));
        var b = Assert.IsType<FieldValue.Present>(Assert.Single(restored.Read(source)));
        Assert.Equal(a.Scalar.Value, b.Scalar.Value);
        Assert.NotEqual(a.Path, b.Path);
        Assert.Equal(42, Assert.Single(restored.Inspect(source).EnumerateScalars()).Scalar.Value);
    }
}

[GenerateFieldCatalog("analysis")]
public sealed partial record AliasRun([property: FieldId("area")] int Raw);
