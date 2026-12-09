using StructuralInspection.V3;
using ValueCollections;
using Xunit;
using Node=StructuralInspection.V3.InspectionNode;
using Delta=StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3GeneratedIntegrationModel(
    int Number,
    V3GeneratedIntegrationModel.Flags Bits,
    IReadOnlyList<Peak> Peaks,
    IReadOnlyDictionary<string,int> Map,
    IReadOnlySet<string> Set,
    ValueMultiMap<string,string> MultiMap,
    ValuePriorityQueue<string,string> Queue,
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
            new HashSet<string>(c) { "x" },new([new("A","x")],c,c),
            new([("A","p"),("B","P")],c,c,c),null);
        var after=before with {
            Number=2,Bits=V3GeneratedIntegrationModel.Flags.Second|(V3GeneratedIntegrationModel.Flags)4,
            Peaks=[new(2,3),new(1,1)],Map=new Dictionary<string,int>(c) { ["a"]=2 },
            Set=new HashSet<string>(c) { "X" },MultiMap=new([new("a","X")],c,c),
            Queue=new([("a","P"),("C","p")],c,c,c),Optional=4
        };
        var schema=GeneratedInspectionExtensions.GetSchemaForMigration(before);
        var b=schema.InspectV3(before);
        var a=schema.InspectV3(after);
        Assert.Equal(b,ReflectionInspection.InspectV3(before));
        Assert.Equal(a,ReflectionInspection.InspectV3(after));
        var expected=b.Diff(a).ToArray();
        Assert.NotEmpty(expected);
        Assert.Equal(expected,schema.DiffV3(before,after).ToArray());
        Assert.Equal(expected,ReflectionInspection.DiffV3(before,after).ToArray());
        Assert.Equal(expected,b.Compare(a).Changes.ToArray());
    }

    [Fact]
    public void Typed_scalar_descriptor_does_not_invoke_legacy_factory()
    {
        int formatCalls=0;
        var schema=GeneratedSchema<int>.Scalar(
            _=>throw new InvalidOperationException("Legacy scalar must not be created."),null,true,
            (v,_)=>{formatCalls++;return $"value:{v}";},null);
        var b=Assert.IsType<Node.Scalar>(schema.InspectV3(1));
        var change=Assert.IsType<Delta.Modified>(Assert.Single(schema.DiffV3(1,2)));
        Assert.Equal(0,formatCalls);
        Assert.Equal("value:1",b.Formatter!(b.Value,System.Globalization.CultureInfo.InvariantCulture));
        var a=Assert.IsType<Node.Scalar>(change.After);
        Assert.Equal("value:2",a.Formatter!(a.Value,System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(2,formatCalls);
    }
}
