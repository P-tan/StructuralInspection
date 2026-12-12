using System.Globalization;
using StructuralInspection;

[GenerateFieldCatalog("orders")]
public sealed partial record Orders(IReadOnlyList<OrderLine> Lines, int Revision);

public sealed class OrderLine(int id, string code, int amount)
{
    private int reads;
    [InspectionKey] public int Id => id;
    public string Code => code;
    public int Amount { get { Interlocked.Increment(ref reads); return amount; } }
    public string Unused => throw new InvalidOperationException("Unselected getter.");
    internal int Reads => reads;
}

internal static class SelectedReport
{
    internal static void Verify(FieldCatalog<Orders> catalog)
    {
        var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
        var display = PresentationConfiguration.CreateBuilder();
        display.For<OrderLine>().Member(x => x.Code).Formatter((code, _) => code == "P" ? "ポンプ" : "バルブ");
        var presentation = display.Build();
        FieldReference Field(string id) => new(catalog.Id, new(id));
        int tests = 0;
        var filter = ElementSelector.WhereDisplayValue(Field("auto:m:Lines"), Field("auto:m:Lines/e/m:Code"),
            context, text =>
            {
                Interlocked.Increment(ref tests);
                return text.Contains("ポンプ", StringComparison.Ordinal);
            }, presentation);
        var selected = catalog.Prepare(new FieldSelection(Field("auto:m:Lines/e/m:Amount"), filter),
            new FieldSelection(Field("auto:m:Revision")));
        var pump = new OrderLine(7, "P", 100);
        var valve = new OrderLine(7, "V", 120);
        var excluded = new OrderLine(8, "V", 999);
        var result = selected.CompareStructure(new([pump, excluded], 7854), new([excluded, valve], 7855));
        if (tests != 0 || pump.Reads + valve.Reads + excluded.Reads != 0)
            throw new InvalidOperationException("Comparison started before enumeration.");

        var projection = ProjectionConfiguration.CreateBuilder();
        projection.For<Orders>().Member(x => x.Revision).Ignore();
        var view = result.Project(projection.Build());
        var settings = new RenderConfiguration
        {
            Presentation = presentation,
            Labels = culture => RenderLabelSet.FromCulture(culture) with { HiddenChangesFormat = "hidden={0}" }
        };
        string markdown = "", html = "";
        Parallel.Invoke(() => markdown = view.RenderMarkdown(context, settings),
            () => html = view.RenderHtml(context, settings));
        foreach (string text in new[] { markdown, html })
            if (!text.Contains("100") || !text.Contains("120") || !text.Contains("hidden=1") ||
                text.Contains("7854") || text.Contains("7855") || text.Contains("999"))
                throw new InvalidOperationException("Incorrect report values or hidden count.");
        var changes = result.Changes.ToArray();
        if (changes.Length != 2 || changes.Any(c => c is not Change.Modified) ||
            view.Changes.Count != 2 || view.Changes.Count(c => c.Visibility == ProjectionVisibility.Hidden) != 1 ||
            !changes.All(c => view.Changes.Any(p => ReferenceEquals(c, p.Change))) ||
            tests != 4 || pump.Reads != 1 || valve.Reads != 1 || excluded.Reads != 0)
            throw new InvalidOperationException("Selection, projection and rendering did not share the comparison.");
    }
}
