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

    private sealed class CountingComparer : IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x, int y)
        {
            Interlocked.Increment(ref Calls);
            return x == y;
        }
        public int GetHashCode(int value) => value;
    }

    [Fact]
    public void Dense_changes_share_scalar_events_and_comparer_decisions_across_access_orders()
    {
        var before = new IntegratedPlaneRoot([new(1, "x"), new(2, "y"), new(3, "z")]);
        var after = new IntegratedPlaneRoot([new(10, "X"), new(20, "Y"), new(30, "Z")]);
        var comparer = new CountingComparer();
        var builder = InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x => x.A).Equality(comparer, "counting");
        var options = builder.Build();
        var schema = Schema();
        var expected = before.Compare(after, options);
        comparer.Calls = 0;
        IntegratedPlaneCounter.Reset();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            schema.InspectDeferredForProbe(before, options),
            schema.InspectDeferredForProbe(after, options));

        var first = actual.Changes.First();
        Assert.Equal(1, comparer.Calls);
        Assert.Equal(2, IntegratedPlaneCounter.A);
        Assert.Equal(0, IntegratedPlaneCounter.B);
        var projection = ProjectionEngine.ProjectDeferredForProbe(actual, false);
        var rows = Assert.Single(projection.After!.Children).Children.ToArray();
        var scalar = rows[0].Children.First();
        Assert.Same(first, scalar.DirectChange);
        var all = actual.Changes.ToArray();
        Assert.Equal(6, all.Length);
        Assert.Equal(3, comparer.Calls);
        Assert.Equal(6, IntegratedPlaneCounter.A);
        Assert.Equal(6, IntegratedPlaneCounter.B);
        var materialized = actual.Materialize();
        for (int i = 0; i < all.Length; i++)
            Assert.Same(all[i], materialized.Changes[i]);
        _ = projection.Changes;
        Assert.Equal(3, comparer.Calls);
        Assert.Equal(6, IntegratedPlaneCounter.A);
        Assert.Equal(6, IntegratedPlaneCounter.B);
        Assert.Equal(expected.Changes.ToArray(), all);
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
