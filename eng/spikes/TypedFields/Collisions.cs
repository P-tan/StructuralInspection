using StructuralInspection;
using TypedSpike;

[GenerateTypedFields, GenerateFieldCatalog("legacy")]
public sealed partial record Legacy(int Fields);

[GenerateTypedFields, GenerateFieldCatalog("run")]
public sealed partial record Run(IReadOnlyList<Peak> Peaks);
public sealed record Peak(int Reference);

internal static class Program
{
    public static void Main() { }
}
