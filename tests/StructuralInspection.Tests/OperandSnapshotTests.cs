using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class OperandSnapshotTests
{
    private sealed class Node
    {
        private IReadOnlyList<Node> children=[];
        [InspectionIgnore] public int Reads;
        public IReadOnlyList<Node> Children
        {
            get { Reads++; return children; }
            set => children=value;
        }
    }

    [Fact]
    public void Added_and_removed_cycles_reject_active_ancestor_before_reentering_getters()
    {
        var cyclic=new Node();
        cyclic.Children=[cyclic];
        var empty=new Node();
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(empty,cyclic).ToArray());
        Assert.Equal(1,cyclic.Reads);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(cyclic,empty).ToArray());
        Assert.Equal(2,cyclic.Reads);
    }

    [Fact]
    public void Cross_operand_reference_does_not_count_as_active_ancestor()
    {
        var a=new Node();
        var b=new Node{Children=[a]};
        var forward=Assert.IsType<Added>(Assert.Single(ReflectionInspection.Diff(a,b)));
        var reverse=Assert.IsType<Removed>(Assert.Single(ReflectionInspection.Diff(b,a)));
        Assert.Equal(forward.After,reverse.Before);
        Assert.Equal(forward.Path,reverse.Path);
        Assert.Equal(forward,Assert.Single(ReflectionInspection.Inspect(a).Diff(ReflectionInspection.Inspect(b))));
    }

    private sealed class MapNode
    {
        private IReadOnlyDictionary<int,MapNode> children=new Dictionary<int,MapNode>();
        [InspectionIgnore] public int Reads;
        public IReadOnlyDictionary<int,MapNode> Children
        {
            get { Reads++; return children; }
            set => children=value;
        }
    }

    [Fact]
    public void Keyed_addition_and_policy_transition_retain_operand_ancestors()
    {
        var cyclic=new MapNode();
        cyclic.Children=new Dictionary<int,MapNode>{{1,cyclic}};
        var empty=new MapNode();
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(empty,cyclic).ToArray());
        Assert.Equal(1,cyclic.Reads);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(cyclic,empty).ToArray());
        Assert.Equal(2,cyclic.Reads);
        var ordered=new MapNode{Children=new ValueOrderedDictionary<int,MapNode>([])};
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(ordered,cyclic).ToArray());
        Assert.Equal(3,cyclic.Reads);
        var valid=new MapNode{Children=new Dictionary<int,MapNode>{{1,empty}}};
        var added=Assert.IsType<Added>(Assert.Single(ReflectionInspection.Diff(empty,valid)));
        Assert.Equal(added,Assert.Single(ReflectionInspection.Inspect(empty).Diff(ReflectionInspection.Inspect(valid))));
    }

    [Fact]
    public void Shared_matching_projects_the_corresponding_operand()
    {
        var root=ValueStack<PathSegment>.Empty;
        Scalar Before(int x)=>Scalar.Create($"before:{x}");
        Scalar After(int x)=>Scalar.Create($"after:{x}");
        var changes=InspectionRuntime.DiffScalarSequence(new[]{1,2},new[]{3},root,Before,After).ToArray();
        Assert.Equal(Scalar.Create("before:1"),Assert.IsType<Modified>(changes[0]).Before);
        Assert.Equal(Scalar.Create("after:3"),Assert.IsType<Modified>(changes[0]).After);
        Assert.Equal(Scalar.Create("before:2"),Assert.IsType<Removed>(changes[1]).Before);
        var added=Assert.IsType<Added>(Assert.Single(InspectionRuntime.DiffScalarSequence(Array.Empty<int>(),new[]{3},root,Before,After)));
        Assert.Equal(Scalar.Create("after:3"),added.After);
    }
}
