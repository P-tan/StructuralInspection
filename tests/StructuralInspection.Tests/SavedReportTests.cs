using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("device")]
public sealed partial record RevisedReport(
    [property: FieldId("channels")] IReadOnlyList<RevisedChannel>? Inputs);
public sealed record RevisedChannel(
    [property: InspectionKey] int Id,
    [property: FieldId("reading")] decimal? Current,
    [property: FieldId("features"), InspectionAtomic] ChannelFeature Features);

[Flags]
public enum ChannelFeature { None = 0, Filter = 1, Amplifier = 2 }

[GenerateFieldCatalog("expanded")]
public sealed partial record ExpandedReport(ChannelFeature Features);

[GenerateFieldCatalog("tree")]
public sealed partial class RecursiveReport
{
    public RecursiveReport? Next => throw new InvalidOperationException();
}

public sealed class SavedReportTests
{
    private static FieldReference Field(string id) => new(new("device"), new(id));
    private static FieldCatalog<RevisedReport> Catalog(bool reflection) => reflection
        ? ReflectionInspection.CreateFieldCatalog<RevisedReport>(new("device"))
        : RevisedReport.CreateFieldCatalog();

    // Application-owned rows, written before Channels and Reading were renamed.
    // Do not derive this fixture from the current Export implementation.
    private static FieldSelectionSnapshot VersionOne() => new(1, [
        new(Field("reading"), [new(Field("channels"), (SavedRepeatKind)3, Key: new("int32", 1, "-7"))]),
        new(Field("features"), [new(Field("channels"), (SavedRepeatKind)1)])
    ]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pinned_ids_preserve_the_saved_report_across_member_renames(bool reflection)
    {
        var catalog = Catalog(reflection);
        var snapshot = VersionOne();
        var report = catalog.Restore(snapshot);
        var flags = ChannelFeature.Filter | ChannelFeature.Amplifier;
        var first = new RevisedChannel(-7, 1.25m, flags);
        var other = new RevisedChannel(2, 10m, ChannelFeature.None);
        var before = new RevisedReport([other, first]);
        var after = new RevisedReport([other with { Current = 11m }, first with { Current = 1.5m }]);
        var values = report.Read(before).Cast<FieldValue.Present>().Select(item => item.Scalar.Value);
        Assert.Equal(new object?[] { 1.25m, ChannelFeature.None, flags }, values);
        Assert.IsType<Change.Modified>(Assert.Single(report.CompareStructure(before, after).Changes));
        Assert.IsType<FieldValue.Missing>(report.Read(new([other])).First());
        Assert.IsType<FieldValue.NullAncestor>(report.Read(new(null)).First());
        Assert.Null(Assert.IsType<FieldValue.Present>(report.Read(new([first with { Current = null }])).First()).Scalar.Value);
        var exported = report.Export();
        Assert.Equal(1, exported.Version);
        Assert.Equal(snapshot.Selections.Select(x => x.Reference), exported.Selections.Select(x => x.Reference));
        Assert.Equal(snapshot.Selections.SelectMany(x => x.ElementSelectors), exported.Selections.SelectMany(x => x.ElementSelectors));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Obsolete_references_require_explicit_application_migration(bool reflection)
    {
        var catalog = Catalog(reflection);
        var old = new SavedFieldSelection(Field("legacy"), VersionOne().Selections[0].ElementSelectors);
        var wrongKey = new SavedFieldSelection(Field("reading"), [
            new(Field("channels"), SavedRepeatKind.ByKey, Key: new("int32", 1, "2147483648"))]);
        var failure = Assert.Throws<FieldSelectionRestoreException>(() =>
            catalog.Restore(new(1, [old, VersionOne().Selections[1], wrongKey])));
        Assert.Equal(new int?[] { 0, 2 }, failure.Errors.Select(error => error.SelectionIndex));
        var migrated = new SavedFieldSelection(Field("reading"), old.ElementSelectors);
        var report = catalog.Restore(new(1, [migrated]));
        Assert.Equal(7m, Assert.IsType<FieldValue.Present>(Assert.Single(report.Read(
            new([new(-7, 7m, ChannelFeature.None)])))).Scalar.Value);
    }

    [Fact]
    public void Recursive_schemas_are_navigable_and_unsupported_schemas_are_rejected_before_getters_run()
    {
        foreach (var catalog in new[] { RecursiveReport.CreateFieldCatalog(),
            ReflectionInspection.CreateFieldCatalog<RecursiveReport>(new("tree")) })
        {
            Assert.True(catalog.IsRecursive);
            Assert.Equal(12, catalog.GetDescendants(maxDepth: 12).Count());
            Assert.Throws<InvalidOperationException>(() => catalog.GetDescendants());
        }
        Assert.Throws<NotSupportedException>(() => ExpandedReport.CreateFieldCatalog());
        Assert.Throws<NotSupportedException>(() => ReflectionInspection.CreateFieldCatalog<ExpandedReport>(new("expanded")));
    }
}
