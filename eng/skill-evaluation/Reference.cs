using System.ComponentModel.DataAnnotations;
using StructuralInspection;

[GenerateInspection]
public sealed record Method(
    [property: ProjectionIgnore] int ManagementId,
    [property: InspectionIgnore] int CacheRevision,
    [property: ProjectionFlatten(ComposeName=true,Separator="/")] Detector Detector,
    [property: ProjectionAsList] IReadOnlyList<Peak> Peaks);
public sealed record Detector(double Wavelength);
public sealed record Peak([property: InspectionKey, ProjectionIgnore] int Id,
    [property: Display(Name="Area"), DisplayFormat(DataFormatString="{0:F3} mg/L")] double Area);
public static class Solution
{
    public static bool HasChanges(Method before,Method after) => before.CompareStructure(after).HasChanges;
    public static Comparison Compare(Method before,Method after) => before.CompareStructure(after);
    public static ProjectedComparison Project(Comparison comparison,bool changesOnly) => comparison.Project(changesOnly:changesOnly);
    public static string Name(ProjectedNode row,PresentationContext context) => row.GetDisplayName(context);
    public static string? Value(ProjectedNode row,PresentationContext context) => row.GetDisplayValue(context);
    public static string? Key(ProjectedNode row,PresentationContext context) => row.GetDisplayKey(context);
    public static bool Collision(ProjectedNode row,PresentationContext context) => row.GetChangeDisplay(context)?.HasDisplayCollision == true;
}
