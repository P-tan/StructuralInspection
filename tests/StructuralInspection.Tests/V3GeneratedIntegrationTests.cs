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
        // Independent fixture oracle: specify events and operand values without
        // deriving the expected change set from any comparison engine.
        var changes=before.CompareStructure(after).Changes.ToArray();
        Assert.Equal(9,changes.Length);
        Assert.Collection(changes,
            x=>Assert.IsType<Delta.Removed>(x),
            x=>Assert.IsType<Delta.Added>(x),
            x=>Assert.IsType<Delta.Added>(x),
            x=>Assert.IsType<Delta.Modified>(x),
            x=>Assert.IsType<Delta.Modified>(x),
            x=>Assert.IsType<Delta.Modified>(x),
            x=>Assert.IsType<Delta.Modified>(x),
            x=>Assert.IsType<Delta.Reordered>(x),
            x=>Assert.IsType<Delta.Modified>(x));
        Assert.Equal(new[]{"Bits","Bits","Bits","Map","Number","Optional","Peaks","Peaks","Set"},
            changes.Select(x=>Assert.IsType<PathSegment.Member>(x.Path.First()).Id));
        Assert.Equal(new object?[]{1,1,null,2d,"x"},changes.OfType<Delta.Modified>()
            .Select(x=>Assert.IsType<Node.Scalar>(x.Before).Value));
        Assert.Equal(new object?[]{2,2,4,3d,"X"},changes.OfType<Delta.Modified>()
            .Select(x=>Assert.IsType<Node.Scalar>(x.After).Value));
        Assert.Equal(V3GeneratedIntegrationModel.Flags.First,
            Assert.IsType<Node.Scalar>(Assert.IsType<Delta.Removed>(changes[0]).Before).Value);
        Assert.Equal(new object[]{V3GeneratedIntegrationModel.Flags.Second,(V3GeneratedIntegrationModel.Flags)4},
            changes.OfType<Delta.Added>().Select(x=>Assert.IsType<Node.Scalar>(x.After).Value));
        var reorder=Assert.Single(changes.OfType<Delta.Reordered>());
        Assert.Equal(new object[]{1,2},reorder.BeforeOrder.Select(k=>k.Value));
        Assert.Equal(new object[]{2,1},reorder.AfterOrder.Select(k=>k.Value));
        var expected=changes;
        Assert.Equal(expected,ReflectionInspection.CompareStructure(before,after).Changes.ToArray());
        Assert.Equal(expected,b.CompareStructure(a).Changes.ToArray());
    }

    [Fact]
    public void Typed_scalar_descriptor_does_not_invoke_legacy_factory()
    {
        int formatCalls=0;
        var schema=GeneratedSchema<int>.Scalar(
            null,
            (v,_)=>{formatCalls++;return $"value:{v}";},null);
        var b=Assert.IsType<Node.Scalar>(schema.Inspect(1));
        var change=Assert.IsType<Delta.Modified>(Assert.Single(schema.CompareStructure(1,2).Changes));
        Assert.Equal(0,formatCalls);
        Assert.Equal("value:1",b.Formatter!(b.Value,System.Globalization.CultureInfo.InvariantCulture));
        var a=Assert.IsType<Node.Scalar>(change.After);
        Assert.Equal("value:2",a.Formatter!(a.Value,System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(2,formatCalls);
    }
}
