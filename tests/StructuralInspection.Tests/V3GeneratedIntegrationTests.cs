using StructuralInspection.Generated;
using ValueCollections;
using Xunit;
using Node=StructuralInspection.InspectionNode;
using Delta=StructuralInspection.Change;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3GeneratedIntegrationModel(
    int Number,
    V3GeneratedIntegrationModel.Flags Bits,
    IReadOnlyList<Peak> Peaks,
    IReadOnlyDictionary<string,int> Map,
    IReadOnlySet<string> Set,
    int? Optional)
{
    [System.Flags]
    public enum Flags : byte { First=1, Second=2 }
}

public sealed class V3GeneratedIntegrationTests
{
    [Fact]
    public void Actual_emitted_schema_agrees_with_reflection_and_snapshot()
    {
        var c=StringComparer.OrdinalIgnoreCase;
        var before=new V3GeneratedIntegrationModel(1,V3GeneratedIntegrationModel.Flags.First,
            [new(1,1),new(2,2)],new Dictionary<string,int>(c) { ["A"]=1 },
            new HashSet<string>(c) { "x" },null);
        var after=before with {
            Number=2,Bits=V3GeneratedIntegrationModel.Flags.Second|(V3GeneratedIntegrationModel.Flags)4,
            Peaks=[new(2,3),new(1,1)],Map=new Dictionary<string,int>(c) { ["a"]=2 },
            Set=new HashSet<string>(c) { "X" },Optional=4
        };
        var b=before.Inspect();
        var a=after.Inspect();
        Assert.Equal(b,ReflectionInspection.Inspect(before));
        Assert.Equal(a,ReflectionInspection.Inspect(after));
        // Keep an independent transition oracle while the old direct
        // kernels are still present. Do not compare the unified engine
        // with itself as a substitute for v3 compatibility.
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",System.Reflection.BindingFlags.NonPublic)!;
        var field=Assert.Single(storage.GetFields(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<V3GeneratedIntegrationModel>));
        var schema=Assert.IsType<GeneratedSchema<V3GeneratedIntegrationModel>>(field.GetValue(null));
        var generatedPlan=schema.Bind(new GeneratedPlanContext(InspectionOptions.Empty),default);
        var reflectionPlan=new ReflectionPlanBuilder(InspectionOptions.Empty).Build(typeof(V3GeneratedIntegrationModel));
        var expected=generatedPlan.DiffNodes(before,after,InspectionPath.Root,new TraversalState(),new TraversalState()).ToArray();
        Assert.NotEmpty(expected);
        Assert.Equal(expected,reflectionPlan.DiffNodes(before,after,InspectionPath.Root,new TraversalState(),new TraversalState()).ToArray());
        Assert.Equal(expected,before.Compare(after).Changes.ToArray());
        Assert.Equal(expected,ReflectionInspection.Compare(before,after).Changes.ToArray());
        Assert.Equal(expected,b.Compare(a).Changes.ToArray());
    }

    [Fact]
    public void Typed_scalar_descriptor_does_not_invoke_legacy_factory()
    {
        int formatCalls=0;
        var schema=GeneratedSchema<int>.Scalar(
            null,
            (v,_)=>{formatCalls++;return $"value:{v}";},null);
        var b=Assert.IsType<Node.Scalar>(schema.Inspect(1));
        var change=Assert.IsType<Delta.Modified>(Assert.Single(schema.Compare(1,2).Changes));
        Assert.Equal(0,formatCalls);
        Assert.Equal("value:1",b.Formatter!(b.Value,System.Globalization.CultureInfo.InvariantCulture));
        var a=Assert.IsType<Node.Scalar>(change.After);
        Assert.Equal("value:2",a.Formatter!(a.Value,System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(2,formatCalls);
    }
}
