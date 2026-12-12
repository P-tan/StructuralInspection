using StructuralInspection;

namespace Chromatography;

[GenerateFieldCatalog("run", TypedFields = true)]
public sealed partial record Run(IReadOnlyList<Peak> Peaks, IReadOnlyList<Step> Steps);

public sealed record Peak([property: InspectionKey] int Id, decimal Area, string Name);
public sealed record Step(decimal Flow);

[GenerateFieldCatalog("calibrated", TypedFields = true)]
public sealed partial record CalibratedPeak(decimal Amount);
