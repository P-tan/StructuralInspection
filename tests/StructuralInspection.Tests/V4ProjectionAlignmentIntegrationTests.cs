using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record LazyProjectionConnectionRoot(IReadOnlyList<LazyProjectionConnectionRow> Rows);
public sealed class LazyProjectionConnectionRow(int value)
{
    public int Value { get { Interlocked.Increment(ref LazyProjectionConnectionCounter.Reads);return value; } }
}
internal static class LazyProjectionConnectionCounter
{
    internal static int Reads;
}

public sealed class V4ProjectionAlignmentIntegrationTests
{
    private static GeneratedSchema<LazyProjectionConnectionRoot> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<LazyProjectionConnectionRoot>));
        return Assert.IsType<GeneratedSchema<LazyProjectionConnectionRoot>>(descriptor.GetValue(null));
    }

    [Fact]
    public void Full_projection_can_be_created_without_scanning_the_comparison()
    {
        var before=new LazyProjectionConnectionRoot([new(1),new(2),new(3)]);
        var after=new LazyProjectionConnectionRoot([new(10),new(2),new(30)]);
        var expected=before.Compare(after).Project(changesOnly:false);
        LazyProjectionConnectionCounter.Reads=0;
        var schema=Schema();
        var comparison=SnapshotComparison.CompareDeferredForProbe(
            schema.InspectDeferredForProbe(before),schema.InspectDeferredForProbe(after));
        var actual=ProjectionEngine.ProjectDeferredForProbe(comparison,false);
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        var rows=Assert.Single(actual.After!.Children);
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        var first=rows.Children.First();
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        var value=Assert.Single(first.Children);
        Assert.Equal(2,LazyProjectionConnectionCounter.Reads);
        Assert.Same(value.DirectChange,comparison.Changes.First());
        Assert.Equal(2,LazyProjectionConnectionCounter.Reads);
        Assert.Equal(expected.Changes,actual.Changes);
        Assert.Equal(6,LazyProjectionConnectionCounter.Reads);
        Assert.Equal(expected.After!.EnumerateRows().Select(r=>(r.Depth,r.Node.Origin.Path,r.Node.Value)),
            actual.After.EnumerateRows().Select(r=>(r.Depth,r.Node.Origin.Path,r.Node.Value)));
        Assert.Equal(6,LazyProjectionConnectionCounter.Reads);
    }

    [Fact]
    public void Changes_only_projection_reuses_existing_events_and_leaves_added_payload_unread()
    {
        var before=new LazyProjectionConnectionRoot([]);
        var after=new LazyProjectionConnectionRoot([new(1),new(2),new(3)]);
        LazyProjectionConnectionCounter.Reads=0;
        var schema=Schema();
        var comparison=SnapshotComparison.CompareDeferredForProbe(
            schema.InspectDeferredForProbe(before),schema.InspectDeferredForProbe(after));
        var actual=ProjectionEngine.ProjectDeferredForProbe(comparison,true);
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        var rows=Assert.Single(actual.After!.Children).Children.ToArray();
        Assert.Equal(3,rows.Length);
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        Assert.Equal(3,comparison.Changes.Count());
        Assert.All(rows,row=>Assert.IsType<Change.Added>(row.DirectChange));
        Assert.Same(comparison.Changes.First(),rows[0].DirectChange);
        Assert.Equal(0,LazyProjectionConnectionCounter.Reads);
        _=actual.Changes;
        Assert.Equal(3,LazyProjectionConnectionCounter.Reads);
    }
}
