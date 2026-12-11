using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only prototype: identity override is independent of runtime path.
// No public FieldId attribute or permanent encoding is introduced.
public sealed class V4ExplicitFieldIdProbeTests
{
    [GenerateInspection]
    public sealed record OldModel(double Area);
    [GenerateInspection]
    public sealed record NewModel(Results Result);
    public sealed record Results(double IntegratedArea);

    private static CatalogPlan<T> Create<T>(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stable_absolute_id_can_refer_to_moved_member_without_changing_its_origin(bool reflection)
    {
        var old=Create<OldModel>(reflection);
        var current=Create<NewModel>(reflection);
        var oldManifest=old.CreateManifest("analysis",_=>new("double",false),_=>throw new InvalidOperationException());
        var newManifest=current.CreateManifest("analysis",_=>new("double",false),_=>throw new InvalidOperationException());
        var field=Assert.Single(newManifest.Fields);
        var retained=new CatalogManifest("analysis",[field with {Id="auto:m:Area"}]);
        Assert.Empty(oldManifest.CheckCompatibility(retained));
        Assert.NotEmpty(oldManifest.CheckCompatibility(newManifest));
        var selected=current.Prepare(field.Id);
        var result=Assert.Single(selected.Read(current.Open(new(new(42)))));
        Assert.Equal(42d,Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(new[]{"Result","IntegratedArea"},result.Path.OfType<PathSegment.Member>().Select(p=>p.Id));
    }
}
