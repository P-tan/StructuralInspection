using StructuralInspection;

// Generated independently from the consuming application's catalog.
[GenerateFieldCatalog("report", TypedFields = true)]
public sealed partial class ModelReport(int id)
{
    public int DoubleId => id * 2;
}
