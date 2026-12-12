using Chromatography;
using StructuralInspection;

namespace Reports;

internal static class Selections
{
    internal static PreparedFieldSelection<Run> Report(FieldCatalog<Run> catalog)
    {
        var peaks = Run.Fields.Peaks;
        var steps = Run.Fields.Steps;
#if SI_TREE_STRUCT || SI_TREE_EXTENSION
        return catalog.Prepare(peaks.ByKey(1).Area, peaks.All().Name, steps.ByIndex(0).Flow);
#else
        return catalog.Prepare(peaks.Area.Select(peaks.ByKey(1)), peaks.Name.Select(peaks.All()),
            steps.Flow.Select(steps.ByIndex(0)));
#endif
    }

    internal static PreparedFieldSelection<Run> LargePeaks(FieldCatalog<Run> catalog)
    {
        var peaks = Run.Fields.Peaks;
        var large = peaks.Where(peaks.Area, area => area >= 100m);
#if SI_TREE_STRUCT || SI_TREE_EXTENSION
        return catalog.Prepare(large.Name, large.Area);
#else
        return catalog.Prepare(peaks.Name.Select(large), peaks.Area.Select(large));
#endif
    }
}
