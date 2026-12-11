using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class TypedColumnProbeRow(double area,string? label,int skip)
{
    public double Area { get { Interlocked.Increment(ref TypedColumnProbeCounter.Area); return area; } }
    public string? Label { get { Interlocked.Increment(ref TypedColumnProbeCounter.Label); return label; } }
    public int Skip => skip;
}
[GenerateInspection]
public sealed record TypedColumnProbeRoot(IReadOnlyList<TypedColumnProbeRow> Rows);
internal static class TypedColumnProbeCounter
{
    internal static int Area,Label;
}

public sealed class V4GeneratedTypedColumnProbeTests
{
    private static GeneratedSchema<TypedColumnProbeRow> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<TypedColumnProbeRow>));
        return Assert.IsType<GeneratedSchema<TypedColumnProbeRow>>(descriptor.GetValue(null));
    }

    private static ProbeFlatComparison<TypedColumnProbeRow> Compare(TypedColumnProbeRoot before,
        TypedColumnProbeRoot after,InspectionOptions options)
        =>new(Schema(),before.Rows,after.Rows,
            new PathSegment.Member("Rows","Rows",typeof(TypedColumnProbeRoot)),
            typeof(IReadOnlyList<TypedColumnProbeRow>),typeof(TypedColumnProbeRoot),options);

    [Fact]
    public void Actual_generated_members_share_typed_cache_and_respect_configuration()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<TypedColumnProbeRow>().Member(x=>x.Skip).Ignore();
        builder.For<TypedColumnProbeRow>().Member(x=>x.Label).Equality(StringComparer.OrdinalIgnoreCase,"ignore-case");
        var options=builder.Build();
        var before=new TypedColumnProbeRoot([new(1,"A",1),new(2,null,2)]);
        var after=new TypedColumnProbeRoot([new(10,"a",8),new(2,"B",9)]);
        var expected=before.Compare(after,options);
        TypedColumnProbeCounter.Area=0;TypedColumnProbeCounter.Label=0;
        var actual=Compare(before,after,options);
        Assert.Equal(0,TypedColumnProbeCounter.Area+TypedColumnProbeCounter.Label);
        var first=Assert.IsType<Change.Modified>(actual.Changes.First());
        Assert.Equal(2,TypedColumnProbeCounter.Area);
        Assert.Equal(0,TypedColumnProbeCounter.Label);
        var seq=Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(actual.Before).Children[0]);
        var row=Assert.IsType<InspectionNode.Group>(seq.Children[0]);
        Assert.Same(first.Before,row.Children[0]);
        Assert.Equal(0,TypedColumnProbeCounter.Label);
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(4,TypedColumnProbeCounter.Area);
        Assert.Equal(4,TypedColumnProbeCounter.Label);
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
        Assert.Equal(expected.Before.GetHashCode(),actual.Before.GetHashCode());
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(4,TypedColumnProbeCounter.Area);
        Assert.Equal(4,TypedColumnProbeCounter.Label);
    }

    [Fact]
    public void Inspect_before_compare_and_compare_before_inspect_share_scalar_nodes()
    {
        var before=new TypedColumnProbeRoot([new(1,"A",1),new(2,"B",2)]);
        var after=new TypedColumnProbeRoot([new(10,"A",1),new(20,"B",2)]);
        var actual=Compare(before,after,InspectionOptions.Empty);
        TypedColumnProbeCounter.Area=0;TypedColumnProbeCounter.Label=0;
        var left=Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(actual.Before).Children[0]);
        var right=Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(actual.After).Children[0]);
        var scalar=Assert.IsType<InspectionNode.Group>(left.Children[0]).Children[0];
        Assert.Equal(1,TypedColumnProbeCounter.Area);
        var change=Assert.IsType<Change.Modified>(actual.Changes.First());
        Assert.Same(scalar,change.Before);
        Assert.Same(change.After,Assert.IsType<InspectionNode.Group>(right.Children[0]).Children[0]);
        Assert.Equal(2,TypedColumnProbeCounter.Area);
        Assert.Equal(0,TypedColumnProbeCounter.Label);
        var all=actual.Changes.ToArray();
        Assert.Equal(2,all.Length);
        Assert.Same(change,all[0]);
        Assert.Equal(4,TypedColumnProbeCounter.Area);
        Assert.Equal(4,TypedColumnProbeCounter.Label);
        Assert.Equal(before.Inspect(),actual.Before);
        Assert.Equal(after.Inspect(),actual.After);
    }
}
