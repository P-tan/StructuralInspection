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
    private static readonly InspectionConfiguration Inspection = CreateInspection();
    private static readonly ProjectionConfiguration Projection = CreateProjection();
    private static InspectionConfiguration CreateInspection()
    {
        var b = InspectionConfiguration.CreateBuilder();
        b.For<Reading>().KeyBy(x => (x.Channel, x.Number));
        b.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        return b.Build();
    }
    private static ProjectionConfiguration CreateProjection()
    {
        var b = ProjectionConfiguration.CreateBuilder();
        b.For<Run>().Member(x => x.Values).AsEntries();
        return b.Build();
    }
    public static Comparison Compare(Run before, Run after) => before.CompareStructure(after, Inspection);
    public static ProjectedComparison Project(Comparison comparison, bool changesOnly) => comparison.Project(Projection, changesOnly: changesOnly);
    public static string Name(ProjectedNode row, PresentationContext context) => row.GetDisplayName(context);
    public static string? Value(ProjectedNode row, PresentationContext context, PresentationConfiguration? options = null) => row.GetDisplayValue(context, options);
    public static PresentationConfiguration OverrideMapValue(ProjectedNode valueCell)
    {
        var b = PresentationConfiguration.CreateBuilder();
        b.At(valueCell.Origin.Path).Formatter<int>((v,c) => v.ToString("D4",c));
        return b.Build();
    }
}
