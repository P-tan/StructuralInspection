using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

[GenerateInspection]
public sealed record Run(
    IReadOnlyList<Reading> Readings,
    [property: PresentationFormatter(typeof(MapKeyFormatter), Target = PresentationFormatTarget.Key)]
    [property: PresentationFormatter(typeof(MapValueFormatter), Target = PresentationFormatTarget.Element)]
    IReadOnlyDictionary<string,int> Values);

[PresentationResource(typeof(EvalLabels))]
public sealed record Reading(int Channel, int Number,
    [property: PresentationResourceKey(nameof(EvalLabels.CustomLabel))] string Label,
    [property: DisplayFormat(DataFormatString = "{0:F2} mg/L")] double Area,
    Mode Mode);

[PresentationResource(typeof(EvalLabels))]
public enum Mode { A, B }

public sealed class MapKeyFormatter : IPresentationFormatter<string>
{
    public static string Format(string value, CultureInfo culture) => "key:" + value;
}
public sealed class MapValueFormatter : IPresentationFormatter<int>
{
    public static string Format(int value, CultureInfo culture) => value.ToString("D3", culture);
}

public static class Solution
{
    private static readonly InspectionOptions Inspection = CreateInspection();
    private static readonly ProjectionOptions Projection = CreateProjection();
    private static InspectionOptions CreateInspection()
    {
        var b = InspectionOptions.CreateBuilder();
        b.For<Reading>().KeyBy(x => (x.Channel, x.Number));
        b.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        return b.Build();
    }
    private static ProjectionOptions CreateProjection()
    {
        var b = ProjectionOptions.CreateBuilder();
        b.For<Run>().Member(x => x.Values).AsEntries();
        return b.Build();
    }
    public static Comparison Compare(Run before, Run after) => before.Compare(after, Inspection);
    public static ProjectedComparison Project(Comparison comparison, bool changesOnly) => comparison.Project(Projection, changesOnly: changesOnly);
    public static string Name(ProjectedNode row, PresentationContext context) => row.GetDisplayName(context);
    public static string? Value(ProjectedNode row, PresentationContext context, PresentationOptions? options = null) => row.GetDisplayValue(context, options);
    public static PresentationOptions OverrideMapValue(ProjectedNode valueCell)
    {
        var b = PresentationOptions.CreateBuilder();
        b.At(valueCell.Origin.Path).Formatter<int>((v,c) => v.ToString("D4",c));
        return b.Build();
    }
}
