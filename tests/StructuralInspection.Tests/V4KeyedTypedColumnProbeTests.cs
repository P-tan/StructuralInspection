using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class KeyedColumnProbeRow(string id,double area)
{
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref KeyedColumnProbeCounter.Keys);return id; } }
    public double Area { get { Interlocked.Increment(ref KeyedColumnProbeCounter.Values);return area; } }
}

[GenerateInspection]
public sealed record KeyedColumnProbeRoot(IReadOnlyList<KeyedColumnProbeRow> Rows);

internal static class KeyedColumnProbeCounter
{
    internal static int Keys,Values;
    internal static void Reset() { Keys=0;Values=0; }
}

public sealed class V4KeyedTypedColumnProbeTests
{
    private static InspectionOptions Options()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<KeyedColumnProbeRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"ignore-case");
        return builder.Build();
    }

    private static ProbeKeyedFlatComparison<KeyedColumnProbeRow,string> Compare(
        KeyedColumnProbeRoot before,KeyedColumnProbeRoot after,InspectionOptions options)
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<KeyedColumnProbeRow>));
        return new(Assert.IsType<GeneratedSchema<KeyedColumnProbeRow>>(descriptor.GetValue(null)),
            before.Rows,after.Rows,new PathSegment.Member("Rows","Rows",typeof(KeyedColumnProbeRoot)),
            typeof(IReadOnlyList<KeyedColumnProbeRow>),typeof(KeyedColumnProbeRoot),
            "Id",StringComparer.OrdinalIgnoreCase,"ignore-case",options);
    }

    [Fact]
    public void Keyed_changes_preserve_identity_order_boundary_and_share_key_getters()
    {
        var before=new KeyedColumnProbeRoot([new("A",1),new("B",2),new("C",3)]);
        var after=new KeyedColumnProbeRoot([new("b",20),new("a",1),new("D",4)]);
        var options=Options();
        var expected=before.Compare(after,options);
        KeyedColumnProbeCounter.Reset();
        var actual=Compare(before,after,options);
        Assert.Equal(0,KeyedColumnProbeCounter.Keys);
        Assert.Equal(0,KeyedColumnProbeCounter.Values);
        var removed=Assert.IsType<Change.Removed>(actual.Changes.First());
        Assert.Equal(2,removed.BeforeIndex);
        Assert.Equal(6,KeyedColumnProbeCounter.Keys);
        Assert.Equal(0,KeyedColumnProbeCounter.Values);
        Assert.Same(removed,actual.Changes.First());
        var changes=actual.Changes.ToArray();
        Assert.Equal(expected.Changes.ToArray(),changes);
        Assert.Single(changes,c=>c is Change.Added);
        Assert.Single(changes,c=>c is Change.Reordered);
        Assert.Equal(6,KeyedColumnProbeCounter.Keys);
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
        Assert.Equal(6,KeyedColumnProbeCounter.Keys);
        Assert.Equal(6,KeyedColumnProbeCounter.Values);
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(6,KeyedColumnProbeCounter.Values);
    }

    [Fact]
    public void Duplicate_key_is_rejected_before_any_payload_and_failure_is_cached()
    {
        var before=new KeyedColumnProbeRoot([new("A",1),new("a",2)]);
        var after=new KeyedColumnProbeRoot([new("B",1)]);
        KeyedColumnProbeCounter.Reset();
        var actual=Compare(before,after,Options());
        Assert.Throws<ArgumentException>(()=>actual.Changes.Any());
        Assert.Equal(2,KeyedColumnProbeCounter.Keys);
        Assert.Equal(0,KeyedColumnProbeCounter.Values);
        Assert.Throws<ArgumentException>(()=>actual.Changes.Any());
        Assert.Equal(2,KeyedColumnProbeCounter.Keys);
    }
}
