using System.Globalization;
using StructuralInspection;
using Reading = StructuralInspection.ReportValue<decimal?>;

[GenerateFieldCatalog("derived")]
public sealed partial class PeakReading(Peak peak)
{
    [FieldId("reading")]
    public Reading Result => peak.Value < 0
        ? new Reading.Unavailable("ND")
        : new Reading.Value(peak.Value / 10m);

    internal static void Verify(FieldCatalog<Model> source, FieldCatalog<PeakReading> extension)
    {
        var rows = new FieldReference(source.Id, new("auto:m:Peaks"));
        var result = new FieldReference(extension.Id, new("reading"));
        int maps = 0;
        var catalog = source.ExtendElement(rows, extension, (Peak row) =>
        {
            if (row.Key != 7) throw new InvalidOperationException("Unexpected calculation.");
            maps++;
            return new PeakReading(row);
        });
        if (!catalog.TryGetField(result, out var field) || !field.IsNumeric || field.BasicType != typeof(decimal?))
            throw new InvalidOperationException("Missing numeric metadata.");

        var saved = catalog.Prepare(new FieldSelection(result, ElementSelector.ByKey(rows, 7))).Export();
        var report = catalog.Restore(saved);
        var before = new Model(1, [new(9, 1), new(7, -1)], new Dictionary<string, int>());
        var after = new Model(2, [new(7, 47), new(9, 2)], new Dictionary<string, int>());
        var comparison = report.CompareStructure(before, after);
        if (maps != 0) throw new InvalidOperationException("Eager mapper.");
        var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var display = catalog.CreatePresentation(FieldFormat.Variant<Reading, decimal?>(result,
            (n, c) => n?.ToString("F2", c.Culture), (status, _) => status is Reading.Unavailable ? "unavailable" : null));
        var settings = new RenderConfiguration { Presentation = display };
        var projection = comparison.Project();
        var markdown = projection.RenderMarkdown(context, settings);
        var html = projection.RenderHtml(context, settings);
        if (comparison.Changes.Single() is not Change.Modified || maps != 2 ||
            !markdown.Contains("unavailable") || !html.Contains("unavailable") ||
            !markdown.Contains("4.70") || !html.Contains("4.70"))
            throw new InvalidOperationException("Selected report must reuse each calculated result.");
    }
}
