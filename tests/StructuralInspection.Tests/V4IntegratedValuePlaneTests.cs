using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record IntegratedPlaneRoot(IReadOnlyList<IntegratedPlaneRow?> Rows);
public sealed class IntegratedPlaneRow(int value,string? label,bool fail = false)
{
    public int A
    {
        get
        {
            Interlocked.Increment(ref IntegratedPlaneCounter.A);
            if (fail) throw new InvalidOperationException("Fixture getter failed.");
            return value;
        }
    }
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

    private static InspectionNode Inspect(IntegratedPlaneRoot root, InspectionOptions options, bool reflection)
        => reflection ? ReflectionInspection.InspectDeferredForProbe(root, options)
            : Schema().InspectDeferredForProbe(root, options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_sequence_shares_values_and_skips_unchanged_rows(bool reflection)
    {
        var before=new IntegratedPlaneRoot([new(1,"A"),new(2,"B"),new(3,null)]);
        var after=new IntegratedPlaneRoot([new(1,"a"),new(20,"B"),new(3,null)]);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x=>x.B).Equality(StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var expected=before.Compare(after,options);
        IntegratedPlaneCounter.Reset();
        var left=Inspect(before,options,reflection);
        var right=Inspect(after,options,reflection);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dense_changes_share_scalar_events_and_comparer_decisions_across_access_orders(bool reflection)
    {
        var before = new IntegratedPlaneRoot([new(1, "x"), new(2, "y"), new(3, "z")]);
        var after = new IntegratedPlaneRoot([new(10, "X"), new(20, "Y"), new(30, "Z")]);
        var comparer = new CountingComparer();
        var builder = InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x => x.A).Equality(comparer, "counting");
        var options = builder.Build();
        var expected = before.Compare(after, options);
        comparer.Calls = 0;
        IntegratedPlaneCounter.Reset();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            Inspect(before, options, reflection),
            Inspect(after, options, reflection));

        var first = actual.Changes.First();
        Assert.Equal(1, comparer.Calls);
        Assert.Equal(2, IntegratedPlaneCounter.A);
        Assert.Equal(0, IntegratedPlaneCounter.B);
        var projection = ProjectionEngine.ProjectDeferredForProbe(actual, false);
        var rows = Assert.Single(projection.After!.Children).Children.ToArray();
        var scalar = rows[0].Children.First();
        Assert.Same(first, scalar.DirectChange);
        var captured = actual.Changes;
        var all = captured.ToArray();
        Assert.Same(actual.Changes, actual.Changes);
        Assert.Equal(6, all.Length);
        Assert.Equal(all, captured.ToArray());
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Concurrent_enumeration_and_inspection_share_values_and_events(bool reflection)
    {
        var before = new IntegratedPlaneRoot(Enumerable.Range(0, 96).Select(i => new IntegratedPlaneRow(i, null)).ToArray());
        var after = new IntegratedPlaneRoot(Enumerable.Range(0, 96).Select(i => new IntegratedPlaneRow(-i-1, null)).ToArray());
        var comparer = new CountingComparer();
        var builder = InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x => x.A).Equality(comparer, "counting");
        var options = builder.Build();
        var expected = before.Compare(after, options);
        comparer.Calls = 0;
        IntegratedPlaneCounter.Reset();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            Inspect(before, options, reflection), Inspect(after, options, reflection));

        var first = Task.Run(() => actual.Changes.ToArray());
        var second = Task.Run(() => actual.Changes.ToArray());
        var scalar = Task.Run(() => actual.Before.EnumerateScalars().Count());
        var results = await Task.WhenAll(first, second);
        Assert.Equal(192, await scalar);
        Assert.Equal(96, results[0].Length);
        for (int i = 0; i < results[0].Length; i++)
            Assert.Same(results[0][i], results[1][i]);
        Assert.Equal(96, comparer.Calls);
        Assert.Equal(192, IntegratedPlaneCounter.A);
        Assert.Equal(192, IntegratedPlaneCounter.B);
        Assert.Equal(expected.Changes.ToArray(), results[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Getter_failure_is_shared_by_comparison_and_inspection_without_retry(bool reflection)
    {
        var before = new IntegratedPlaneRoot([new(1,null),new(2,null,true)]);
        var after = new IntegratedPlaneRoot([new(10,null),new(20,null)]);
        IntegratedPlaneCounter.Reset();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            Inspect(before,InspectionOptions.Empty,reflection),Inspect(after,InspectionOptions.Empty,reflection));
        var first = actual.Changes.First();
        Assert.Equal(2,IntegratedPlaneCounter.A);
        var error = Assert.Throws<InvalidOperationException>(()=>actual.Changes.ToArray());
        int reads = IntegratedPlaneCounter.A;
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>actual.Changes.ToArray()));
        var rows = Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(actual.Before).Children[0]);
        var row = Assert.IsType<InspectionNode.Group>(rows.Children[1]);
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>row.Children[0]));
        Assert.Equal(reads,IntegratedPlaneCounter.A);
        Assert.Same(first,actual.Changes.First());
    }

    private sealed class FailingComparer : IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x,int y)
        {
            Interlocked.Increment(ref Calls);
            if (x==2) throw new InvalidOperationException("Fixture comparer failed.");
            return x==y;
        }
        public int GetHashCode(int value) => value;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Comparer_failure_is_terminal_but_does_not_invalidate_the_inspected_value(bool reflection)
    {
        var comparer = new FailingComparer();
        var builder = InspectionOptions.CreateBuilder();
        builder.For<IntegratedPlaneRow>().Member(x=>x.A).Equality(comparer,"failure");
        var options = builder.Build();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            Inspect(new([new(1,null),new(2,null)]),options,reflection),
            Inspect(new([new(10,null),new(20,null)]),options,reflection));
        var error = Assert.Throws<InvalidOperationException>(()=>actual.Changes.ToArray());
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>actual.Changes.ToArray()));
        var rows = Assert.IsType<InspectionNode.Group>(Assert.IsType<InspectionNode.Group>(actual.Before).Children[0]);
        var row = Assert.IsType<InspectionNode.Group>(rows.Children[1]);
        Assert.Equal(2,Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(row.Children[0]).Value));
        Assert.Equal(2,comparer.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Generic_scalar_boundary_memoizes_the_same_comparer_failure(bool reflection)
    {
        var comparer = new FailingComparer();
        var builder = InspectionOptions.CreateBuilder();
        builder.For<int>().Equality(comparer,"failure");
        var options = builder.Build();
        var schema = GeneratedSchema<int>.Scalar(null,null,null);
        var before = reflection ? ReflectionInspection.InspectDeferredForProbe(2,options)
            : schema.InspectDeferredForProbe(2,options);
        var after = reflection ? ReflectionInspection.InspectDeferredForProbe(20,options)
            : schema.InspectDeferredForProbe(20,options);
        var actual = SnapshotComparison.CompareDeferredForProbe(before,after);
        var error = Assert.Throws<InvalidOperationException>(()=>actual.Changes.ToArray());
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>actual.Changes.Any()));
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>actual.Materialize()));
        Assert.Equal(1,comparer.Calls);
        Assert.Equal(2,Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(actual.Before).Value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_rows_and_length_changes_use_generic_boundary_semantics(bool reflection)
    {
        var before=new IntegratedPlaneRoot([null,new(1,null)]);
        var after=new IntegratedPlaneRoot([new(2,null),new(1,null),null]);
        var expected=before.Compare(after);
        var actual=SnapshotComparison.CompareDeferredForProbe(
            Inspect(before,InspectionOptions.Empty,reflection),Inspect(after,InspectionOptions.Empty,reflection));
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
    }
}
