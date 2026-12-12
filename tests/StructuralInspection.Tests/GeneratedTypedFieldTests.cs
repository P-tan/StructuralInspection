using System.Globalization;
using System.Text.Json;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("experiment", TypedFields = true)]
public sealed partial record TypedExperiment(
    [property: InspectionId("a/µ"), FieldId("old")] IReadOnlyList<TypedReading>? Rows,
    IReadOnlyList<TypedCounter> Counters, string Name);

public sealed record TypedReading([property: InspectionKey, InspectionIgnore] int Id, decimal Area,
    [property: FieldId("pinned")] string? Note);

public sealed record TypedCounter(int Count);

[GenerateFieldCatalog("experiment", TypedFields = true)]
public sealed partial record RenamedExperiment([property: FieldId("auto:m:Name")] string Title);

public sealed class GeneratedTypedFieldTests
{
    private static readonly CatalogId Id = new("experiment");
    private static FieldReference Ref(string id) => new(Id, new(id));
    private static FieldCatalog<TypedExperiment> Create(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<TypedExperiment>(Id)
        : TypedExperiment.CreateFieldCatalog();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Typed_and_existing_selections_produce_identical_v1_bytes_and_restore_on_both_paths(bool reflection)
    {
        var rows = TypedExperiment.Fields.Rows;
        var counters = TypedExperiment.Fields.Counters;
        var seventh = rows.ByKey(7);
        Assert.Equal(Ref("old"), rows.Reference);
        Assert.Equal(Ref("auto:m:a%2F%C2%B5/e/m:Area"), rows.Area.Reference);
        Assert.Equal(Ref("pinned"), rows.Note.Reference);
        Assert.Equal(Ref("auto:m:Name"), TypedExperiment.Fields.Name.Reference);
        Assert.Equal(rows.Area.Reference, seventh.Area.Reference);

        var originalCatalog = TypedExperiment.CreateFieldCatalog();
        var original = originalCatalog.Prepare(
            new FieldSelection(Ref("auto:m:Name")),
            new FieldSelection(Ref("auto:m:a%2F%C2%B5/e/m:Area"), ElementSelector.ByKey(Ref("old"), 7)),
            new FieldSelection(Ref("pinned"), ElementSelector.All(Ref("old"))),
            new FieldSelection(Ref("auto:m:Counters/e/m:Count"), ElementSelector.ByIndex(Ref("auto:m:Counters"), 1)));
        var expected = JsonSerializer.SerializeToUtf8Bytes(original.Export());
        var catalog = Create(reflection);
        var typed = catalog.Prepare(TypedExperiment.Fields.Name, seventh.Area,
            rows.All().Note, counters.ByIndex(1).Count);
        var actual = JsonSerializer.SerializeToUtf8Bytes(typed.Export());
        Assert.Equal(expected, actual);
        var snapshot = JsonSerializer.Deserialize<FieldSelectionSnapshot>(actual)!;
        Assert.Equal(1, snapshot.Version);
        Assert.Equal(rows.Reference, Assert.Single(snapshot.Selections[1].ElementSelectors).Scope);
        var restored = catalog.Restore(snapshot);
        Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(restored.Export()));

        var before = new TypedExperiment([new(7, 90m, null)], [new(3), new(4)], "A");
        var after = before with { Rows = [new(7, 120m, null)] };
        foreach (var (owner, view) in new[] { (originalCatalog, original), (catalog, typed), (catalog, restored) })
        {
            Assert.Collection(view.Read(after),
                v => Assert.Equal("A", Assert.IsType<FieldValue.Present>(v).Scalar.Value),
                v => Assert.Equal(120m, Assert.IsType<FieldValue.Present>(v).Scalar.Value),
                v => Assert.Null(Assert.IsType<FieldValue.Present>(v).Scalar.Value),
                v => Assert.Equal(4, Assert.IsType<FieldValue.Present>(v).Scalar.Value));
            var change = Assert.IsType<Change.Modified>(Assert.Single(view.CompareStructure(before, after).Changes));
            Assert.True(owner.TryGetField(change, out var field));
            Assert.Equal(rows.Area.Reference, field.Reference);
        }
    }

    [Fact]
    public void Pinning_the_previous_auto_id_keeps_saved_selections_valid_after_a_rename()
    {
        var saved = TypedExperiment.CreateFieldCatalog().Prepare(TypedExperiment.Fields.Name).Export();
        var title = RenamedExperiment.Fields.Title;
        Assert.Equal(TypedExperiment.Fields.Name.Reference, title.Reference);
        var renamed = RenamedExperiment.CreateFieldCatalog();
        var restored = renamed.Restore(saved);
        Assert.Equal("B", Assert.IsType<FieldValue.Present>(Assert.Single(restored.Read(new("B")))).Scalar.Value);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(saved),
            JsonSerializer.SerializeToUtf8Bytes(renamed.Prepare(title).Export()));
    }

    [Fact]
    public void Prepare_checks_the_effective_value_type_in_mixed_selections_but_v1_data_carries_no_type()
    {
        var name = TypedExperiment.Fields.Name;
        FieldSelection typed = name;
        var untyped = new FieldSelection(name.Reference);
        var other = new FieldSelection(Ref("other"));
        var reads = 0;
        var replaced = FieldCatalog<TypedExperiment>.Define(Id, fields =>
        {
            fields.Field(name.Reference.FieldId, x => { reads++; return x.Name.Length; });
            fields.Field(other.Reference.FieldId, x => x.Name);
        });
        Assert.Throws<ArgumentException>(() => replaced.Prepare(typed));
        Assert.Throws<ArgumentException>(() => replaced.Prepare(typed, other));
        Assert.Throws<ArgumentException>(() => replaced.Prepare(other, typed));
        var direct = replaced.Prepare(other, untyped);
        var saved = TypedExperiment.CreateFieldCatalog().Prepare(typed).Export();
        var restored = replaced.Restore(saved);
        Assert.Equal(0, reads);
        var input = new TypedExperiment(null, [], "abc");
        Assert.Collection(direct.Read(input),
            v => Assert.Equal("abc", Assert.IsType<FieldValue.Present>(v).Scalar.Value),
            v => Assert.Equal(3, Assert.IsType<FieldValue.Present>(v).Scalar.Value));
        Assert.Equal(3, Assert.IsType<FieldValue.Present>(Assert.Single(restored.Read(input))).Scalar.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Raw_and_localized_filters_keep_both_sides_of_matching_rows_and_cannot_be_exported(bool reflection)
    {
        var rows = TypedExperiment.Fields.Rows;
        var catalog = Create(reflection);
        var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"));
        var presentation = catalog.CreatePresentation(rows.Area.Format((n, c) => n.ToString("F2", c.Culture)));
        var raw = rows.Where(rows.Area, n => n > 100m);
        var display = rows.WhereDisplayValue(rows.Area, context, text => text == "120,50", presentation);
        var before = new TypedExperiment([new(7, 120.5m, "old"), new(8, 10m, "skip")], [], "A");
        var after = before with { Rows = [new(8, 11m, "ignored"), new(7, 90m, "new")] };
        foreach (var match in new[] { raw, display })
        {
            var selected = catalog.Prepare(match.Note);
            Assert.Throws<NotSupportedException>(() => selected.Export());
            Assert.Equal("old", Assert.IsType<FieldValue.Present>(Assert.Single(selected.Read(before))).Scalar.Value);
            Assert.Empty(selected.Read(after));
            var changed = Assert.IsType<Change.Modified>(Assert.Single(selected.CompareStructure(before, after).Changes));
            Assert.Equal("old", Assert.IsType<InspectionNode.Scalar>(changed.Before).Value);
            Assert.Equal("new", Assert.IsType<InspectionNode.Scalar>(changed.After).Value);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_typed_comparer_affects_only_the_configured_catalog_and_preserves_key_selection(bool reflection)
    {
        var catalog = Create(reflection);
        var rows = TypedExperiment.Fields.Rows;
        var comparer = EqualityComparer<decimal>.Create(
            (a, b) => decimal.Truncate(a) == decimal.Truncate(b), v => decimal.Truncate(v).GetHashCode());
        var rounded = rows.Area.WithComparer(catalog, comparer);
        var area = rows.ByKey(7).Area;
        var before = new TypedExperiment([new(7, 90.1m, null)], [], "A");
        var after = before with { Rows = [new(7, 90.2m, null)] };
        Assert.False(rounded.Prepare(area).CompareStructure(before, after).HasChanges);
        Assert.True(catalog.Prepare(area).CompareStructure(before, after).HasChanges);
        var manual = rounded.Prepare(new FieldSelection(rows.Area.Reference, ElementSelector.ByKey(rows.Reference, 7)));
        Assert.IsType<FieldValue.Missing>(Assert.Single(manual.Read(before with { Rows = [new(8, 90.1m, null)] })));
        Assert.IsType<FieldValue.NullAncestor>(Assert.Single(manual.Read(before with { Rows = null })));
    }

    [Fact]
    public void Generated_columns_still_require_membership_in_the_effective_schema()
    {
        var options = InspectionConfiguration.CreateBuilder();
        options.For<TypedExperiment>().Member(x => x.Rows).Ignore();
        var catalog = TypedExperiment.CreateFieldCatalog(options.Build());
        var rows = TypedExperiment.Fields.Rows;
        Assert.Throws<ArgumentException>(() => catalog.Prepare(rows.ByKey(7).Area));
    }
}

[InspectionAtomic]
public readonly record struct TypedAmount(int Cents);

public readonly record struct TypedNullableRow(int Area);

[GenerateFieldCatalog("nullable", TypedFields = true)]
public sealed partial record TypedNullableInput(TypedAmount? Price, TypedNullableRow?[] Rows);

[GenerateFieldCatalog("publication", TypedFields = true)]
public sealed partial record PublicationModel(int First, TypedCounter[] Rows);

[GenerateFieldCatalog("scopes", TypedFields = true)]
public sealed partial record ScopeOwner(ScopePair Pair);
public sealed record ScopePair(ScopeItem Left, ScopeItem Right);
public sealed record ScopeItem(int __instance, int Value);

public sealed class TypedNullableTests
{
    [Fact]
    public void Shared_group_type_keeps_distinct_paths_and_publishes_one_instance_per_path()
    {
        var groups = new object[128];
        Parallel.For(0, groups.Length, i => groups[i] = ScopeOwner.Fields.Pair.Left);
        Assert.All(groups, group => Assert.Same(ScopeOwner.Fields.Pair.Left, group));
        var pair = ScopeOwner.Fields.Pair;
        Assert.Equal("auto:m:Pair/m:Left/m:__instance", pair.Left.__instance.Reference.FieldId.Value);
        Assert.Equal("auto:m:Pair/m:Right/m:Value", pair.Right.Value.Reference.FieldId.Value);
        Assert.NotEqual(pair.Left.Value.Reference, pair.Right.Value.Reference);
        // Reading the parent must not allocate and retain each child as a property backing field.
        var children = pair.GetType().GetFields(System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        Assert.DoesNotContain(children, f => f.FieldType == pair.Left.GetType() || f.FieldType == pair.Right.GetType());
    }

    [Fact]
    public void Generated_default_definitions_are_shared_but_owners_and_explicit_settings_are_independent()
    {
        var catalogs = new FieldCatalog<ScopeOwner>[64];
        Parallel.For(0, catalogs.Length, i => catalogs[i] = ScopeOwner.CreateFieldCatalog());
        var first = catalogs[0].EnumerateFields().First();
        Assert.All(catalogs, catalog => Assert.Same(first, catalog.EnumerateFields().First()));
        Assert.NotSame(catalogs[0], catalogs[1]);
        var options = InspectionConfiguration.CreateBuilder();
        options.For<ScopePair>().Member(x => x.Left).Ignore();
        var configured = ScopeOwner.CreateFieldCatalog(options.Build());
        var field = ScopeOwner.Fields.Pair.Left.Value;
        Assert.False(configured.TryGetField(field.Reference, out _));
        Assert.True(ScopeOwner.CreateFieldCatalog().TryGetField(field.Reference, out _));
    }

    [Fact]
    public void Concurrent_column_access_publishes_one_reference_per_declaration()
    {
        var columns = new object[128];
        var roots = new object[128];
        Parallel.For(0, columns.Length, i =>
        {
            columns[i] = PublicationModel.Fields.Rows.Count;
            roots[i] = PublicationModel.Fields.First;
        });
        Assert.All(columns, column => Assert.Same(PublicationModel.Fields.Rows.Count, column));
        Assert.All(roots, root => Assert.Same(PublicationModel.Fields.First, root));
        Assert.Throws<InvalidOperationException>(() => default(PublicationModel.Fields.RowsScope.Element).Count);
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nullable_fields_use_the_underlying_schema_and_original_position(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<TypedNullableInput>(new("nullable"))
            : TypedNullableInput.CreateFieldCatalog();
        var rows = TypedNullableInput.Fields.Rows;
        var report = catalog.Prepare(TypedNullableInput.Fields.Price, rows.ByIndex(1).Area);
        var input = new TypedNullableInput(new(41), [null, new(17)]);
        Assert.Collection(report.Read(input),
            value => Assert.Equal(new TypedAmount(41), Assert.IsType<FieldValue.Present>(value).Scalar.Value),
            value => Assert.Equal(17, Assert.IsType<FieldValue.Present>(value).Scalar.Value));
        Assert.Null(rows.GetType().GetProperty("HasValue"));
    }
}

[GenerateFieldCatalog("lab", TypedFields = true)]
public sealed partial record NestedLab(IReadOnlyList<LabRun> Runs);
public sealed record LabRun([property: InspectionKey] int Id, LabDevice Info, IReadOnlyList<LabSample>? Samples);
public sealed record LabDevice(string Name);
public sealed record LabSample(int Area, string Binding);

public sealed class NestedFieldTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_list_has_its_own_explicit_scope(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<NestedLab>(new("lab")) : NestedLab.CreateFieldCatalog();
        var input = new NestedLab([new(1, new("blank"), [new(10, "X")]),
            new(3, new("sample"), [new(20, "A"), new(30, "B")])]);
        var runs = NestedLab.Fields.Runs;
        var samples = runs.ByKey(3).Samples;
        object?[] Values(FieldSelection field) => catalog.Prepare(field).Read(input)
            .Select(x => Assert.IsType<FieldValue.Present>(x).Scalar.Value).ToArray();

        Assert.Equal([10, 20, 30], Values(runs.All().Samples.All().Area));
        Assert.Equal([10, 20], Values(runs.All().Samples.ByIndex(0).Area));
        Assert.Equal([20, 30], Values(samples.All().Area));
        Assert.Equal(["B"], Values(samples.Where(samples.Area, a => a > 20).Binding));
        Assert.Equal(["sample"], Values(runs.ByKey(3).Info.Name));
        var display = catalog.CreatePresentation(runs.Info.Name.Format((s, _) => s.ToUpperInvariant()));
        var selected = runs.WhereDisplayValue(runs.Info.Name, PresentationContext.Current, s => s == "SAMPLE", display);
        Assert.Equal([20, 30], Values(selected.Samples.All().Area));

        var first = samples.ByIndex(0).Area;
        var fromUi = FieldSelection.From(samples.Area, first.ElementSelectors.ToArray());
        Assert.Equal([20], Values(fromUi));
        Assert.Throws<ArgumentException>(() => FieldSelection.From(samples.Area, []));
        var snapshot = catalog.Prepare(first).Export();
        var json = JsonSerializer.Serialize(snapshot);
        Assert.Contains("\"ElementSelectors\"", json);
        Assert.DoesNotContain("Bindings", json);
        var restored = catalog.Restore(JsonSerializer.Deserialize<FieldSelectionSnapshot>(json)!);
        Assert.Equal(json, JsonSerializer.Serialize(restored.Export()));
        Assert.IsType<FieldValue.Missing>(restored.Read(new([])).Single());
        Assert.IsType<FieldValue.NullAncestor>(restored.Read(new([new(3, new("sample"), null)])).Single());
    }
}

[GenerateFieldCatalog("binary", TypedFields = true)]
public sealed partial record BinaryOwner([property: InspectionId("a/b")] BinaryBranch Left, BinaryBranch Right);
public sealed record BinaryBranch(BinaryLeaf Child);
public sealed record BinaryLeaf([property: InspectionId("v%")] int Value, int __prefix);

public sealed class SharedGroupTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shared_typed_groups_bind_the_full_path_and_cache_each_branch_independently(bool reflection)
    {
        var left = BinaryOwner.Fields.Left;
        var right = BinaryOwner.Fields.Right;
        Assert.Same(left.GetType(), right.GetType());
        Assert.NotSame(left, right);
        var values = new object[64];
        Parallel.For(0, values.Length, i => values[i] = (i % 2 == 0 ? left : right).Child.Value);
        for (int i = 0; i < values.Length; i++)
            Assert.Same(i % 2 == 0 ? left.Child.Value : right.Child.Value, values[i]);
        Assert.NotSame(left.Child.Value, right.Child.Value);
        Assert.Equal("auto:m:a%2Fb/m:Child/m:v%25", left.Child.Value.Reference.FieldId.Value);
        Assert.Equal("auto:m:Right/m:Child/m:__prefix", right.Child.__prefix.Reference.FieldId.Value);
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<BinaryOwner>(new("binary"))
            : BinaryOwner.CreateFieldCatalog();
        var selected = catalog.Prepare(left.Child.Value, right.Child.__prefix);
        var input = new BinaryOwner(new(new(1, 2)), new(new(3, 4)));
        Assert.Equal([1, 4], catalog.Restore(selected.Export()).Read(input)
            .Select(value => Assert.IsType<int>(Assert.IsType<FieldValue.Present>(value).Scalar.Value)));
    }
}

[GenerateFieldCatalog("annotations", TypedFields = true)]
public sealed partial record GenericOwner(SharedWrapper<string> Required, SharedWrapper<string?> Optional);
public sealed record SharedWrapper<T>(SharedEntry<T> Child);
public sealed record SharedEntry<T>([property: FieldId("pinned")] T Name);

public sealed class SharedSignatureTests
{
    [Fact]
    public void Reused_generic_types_preserve_nested_nullable_annotations_and_pinned_ids()
    {
        ScalarField<string> required = GenericOwner.Fields.Required.Child.Name;
        ScalarField<string?> optional = GenericOwner.Fields.Optional.Child.Name;
        Assert.Equal("pinned", required.Reference.FieldId.Value);
        Assert.Equal(required.Reference, optional.Reference);
        // Reusing the declared ID still requires an unambiguous effective catalog.
        Assert.Throws<ArgumentException>(() => GenericOwner.CreateFieldCatalog());
    }
}
