using System.Diagnostics;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V3InspectionDebugViewTests
{
    private sealed class UnsafeValue
    {
        public override string ToString() => throw new InvalidOperationException("Must not invoke ToString");
        public override bool Equals(object? obj) => throw new InvalidOperationException("Must not compare");
        public override int GetHashCode() => throw new InvalidOperationException("Must not hash");
    }

    [Fact]
    public void Preview_uses_only_safe_values_and_bounds_strings()
    {
        Assert.Equal("null", InspectionDebugView.Value(null));
        Assert.Equal("42", InspectionDebugView.Value(42));
        Assert.Equal("<UnsafeValue>", InspectionDebugView.Value(new UnsafeValue()));
        Assert.Equal("\"a\\nb\\t\"", InspectionDebugView.Value("a\nb\t"));
        var longText = InspectionDebugView.Value(new string('x', 10000));
        Assert.Equal(51, longText.Length);
        Assert.EndsWith("…\"", longText);
    }

    [Fact]
    public void Path_preview_reads_only_bounded_suffix()
    {
        var path = InspectionPath.Root;
        Assert.Equal("$", InspectionDebugView.Path(path));
        for (int i = 0; i < 10000; i++)
            path = path.Append(new Segment.Member("P" + i));
        Assert.Equal("$….P9994.P9995.P9996.P9997.P9998.P9999", InspectionDebugView.Path(path));
        Assert.Equal("<absent>", InspectionDebugView.OptionalPath(null));
    }

    [Fact]
    public void Debugger_display_never_invokes_custom_formatter()
    {
        var scalar = new Node.Scalar(new Segment.Member("Value"), new UnsafeValue(),
            InspectionIdentity.CreateTyped<UnsafeValue>(null),
            (_, _) => throw new InvalidOperationException("Must not format"));
        Assert.Equal(".Value = <UnsafeValue> (UnsafeValue)", InspectionDebugView.Node(scalar));
        var group = new Node.Group(Segment.Root.Instance, GroupKind.Object, [scalar]);
        Assert.Equal("$ (Object, Count = 1)", InspectionDebugView.Node(group));
        Assert.Equal(0, default(InspectionArray<Node>).Count);
    }

    [Fact]
    public void Changes_and_projection_preserve_original_information()
    {
        Node.Group Snapshot(int value) => new(Segment.Root.Instance, GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Value"), value)]);
        var comparison = Snapshot(1).Compare(Snapshot(2));
        Assert.Equal("Modified $.Value: 1 -> 2", InspectionDebugView.Change(Assert.Single(comparison.Changes)));
        var projected = comparison.Project();
        var row = Assert.Single(projected.EnumerateRows(), x => x.AfterDepth == 1);
        Assert.Equal("Node $.Value (Count = 0)", InspectionDebugView.Projected(row.After!));
        Assert.Equal("Before = $.Value, After = $.Value", InspectionDebugView.Row(row));
    }

    [Fact]
    public void Public_result_types_have_debugger_display_metadata()
    {
        foreach (var type in new[] { typeof(Node.Scalar), typeof(Node.Group), typeof(InspectionPath),
            typeof(InspectionArray<int>), typeof(Change.Added), typeof(Change.Removed),
            typeof(Change.Modified), typeof(Change.Reordered), typeof(Comparison),
            typeof(ProjectedNode), typeof(ProjectedComparison), typeof(ComparisonRow), typeof(ProjectionSource) })
            Assert.Single(type.GetCustomAttributes(typeof(DebuggerDisplayAttribute), false));
    }
}
