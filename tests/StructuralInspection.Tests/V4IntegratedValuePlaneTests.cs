using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record IntegratedPlaneRoot(IReadOnlyList<IntegratedPlaneRow?> Rows);
public sealed class IntegratedPlaneRow(int value,string? label)
{
    public int A { get { Interlocked.Increment(ref IntegratedPlaneCounter.A);return value; } }
    public string? B { get { Interlocked.Increment(ref IntegratedPlaneCounter.B);return label; } }
}
internal static class IntegratedPlaneCounter
{
    internal static int A,B;
    internal static void Reset(){ A=0;B=0; }
}

public sealed class V4IntegratedValuePlaneTests
{
    private static GeneratedSchema<IntegratedPlaneRoot> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<IntegratedPlaneRoot>));
        return Assert.IsType<GeneratedSchema<IntegratedPlaneRoot>>(descriptor.GetValue(null));
    }

    [Fact]
    public void Actual_generated_sequence_shares_values_and_skips_unchanged_rows()
    {
        var before=new IntegratedPlaneRoot([new(1,"A"),new(2,"B"),new(3,null)]);
        var after=new IntegratedPlaneRoot([new(1,"a"),new(20,"B"),new(3,null)]);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x=>x.B).Equality(StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var expected=before.Compare(after,options);
        IntegratedPlaneCounter.Reset();
        var schema=Schema();
        var left=schema.InspectDeferredForProbe(before,options);
        var right=schema.InspectDeferredForProbe(after,options);
        var rows=Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(left).Children[0]);
        Assert.NotNull(rows.IntegratedRowsForProbe);
        Assert.Equal(0,IntegratedPlaneCounter.A+IntegratedPlaneCounter.B);
        var comparison=SnapshotComparison.CompareDeferredForProbe(left,right);
        var first=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Equal(4,IntegratedPlaneCounter.A);
        Assert.Equal(2,IntegratedPlaneCounter.B);
        var row=Assert.IsType<InspectionNode.Group>(rows.Children[1]);
        Assert.Same(first.Before,row.Children[0]);
        Assert.Equal(4,IntegratedPlaneCounter.A);
        Assert.Equal(expected.Changes.ToArray(),comparison.Changes.ToArray());
        Assert.Equal(6,IntegratedPlaneCounter.A);
        Assert.Equal(6,IntegratedPlaneCounter.B);
        var materialized=comparison.Materialize();
        Assert.Same(first,Assert.Single(materialized.Changes));
        Assert.Equal(expected.Before,left);
        Assert.Equal(expected.After,right);
        _=ProjectionEngine.ProjectDeferredForProbe(materialized,true).Changes;
        Assert.Equal(6,IntegratedPlaneCounter.A);
        Assert.Equal(6,IntegratedPlaneCounter.B);
    }

    [Fact]
    public void Null_rows_and_length_changes_use_generic_boundary_semantics()
    {
        var before=new IntegratedPlaneRoot([null,new(1,null)]);
        var after=new IntegratedPlaneRoot([new(2,null),new(1,null),null]);
        var expected=before.Compare(after);
        var schema=Schema();
        var actual=SnapshotComparison.CompareDeferredForProbe(
            schema.InspectDeferredForProbe(before),schema.InspectDeferredForProbe(after));
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
    }
}
