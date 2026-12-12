using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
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
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(empty,cyclic).Changes.ToArray());
        Assert.Equal(1,cyclic.Reads);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(cyclic,empty).Changes.ToArray());
        Assert.Equal(2,cyclic.Reads);
    }

    [Fact]
    public void Cross_operand_reference_does_not_count_as_active_ancestor()
    {
        var a=new Node();
        var b=new Node{Children=[a]};
        var forward=Assert.IsType<Added>(Assert.Single(ReflectionInspection.CompareStructure(a,b).Changes));
        var reverse=Assert.IsType<Removed>(Assert.Single(ReflectionInspection.CompareStructure(b,a).Changes));
        Assert.Equal(forward.After,reverse.Before);
        Assert.Equal(forward.Path,reverse.Path);
        Assert.Equal(forward,Assert.Single(ReflectionInspection.Inspect(a).CompareStructure(ReflectionInspection.Inspect(b)).Changes));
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
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(empty,cyclic).Changes.ToArray());
        Assert.Equal(1,cyclic.Reads);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(cyclic,empty).Changes.ToArray());
        Assert.Equal(2,cyclic.Reads);
        var ordered=new MapNode{Children=new OrderedDictionary<int,MapNode>()};
        var boundary=Assert.IsType<Modified>(Assert.Single(ReflectionInspection.CompareStructure(ordered,cyclic).Changes));
        Assert.Throws<InvalidOperationException>(()=>boundary.After.EnumerateNodes().ToArray());
        Assert.Equal(3,cyclic.Reads);
        var valid=new MapNode{Children=new Dictionary<int,MapNode>{{1,empty}}};
        var added=Assert.IsType<Added>(Assert.Single(ReflectionInspection.CompareStructure(empty,valid).Changes));
        Assert.Equal(added,Assert.Single(ReflectionInspection.Inspect(empty).CompareStructure(ReflectionInspection.Inspect(valid)).Changes));
    }

    [Fact]
    public void Shared_matching_projects_the_corresponding_operand()
    {
        Scalar Before(int x,PathSegment s)=>Scalar.Create(s,$"before:{x}");
        Scalar After(int x,PathSegment s)=>Scalar.Create(s,$"after:{x}");
        IEnumerable<Change> Diff(int[] a,int[] b)=>
            InspectionRuntime.InspectSequenceV3(BclCollectionPolicies.Instance,a,PathSegment.Root.Instance,
                typeof(int[]),Before,null,true).CompareStructure(
            InspectionRuntime.InspectSequenceV3(BclCollectionPolicies.Instance,b,PathSegment.Root.Instance,
                typeof(int[]),After,null,true)).Changes;
        var changes=Diff([1,2],[3]).ToArray();
        Assert.Equal(Before(1,new Index(0)),Assert.IsType<Modified>(changes[0]).Before);
        Assert.Equal(After(3,new Index(0)),Assert.IsType<Modified>(changes[0]).After);
        Assert.Equal(Before(2,new Index(1)),Assert.IsType<Removed>(changes[1]).Before);
        var added=Assert.IsType<Added>(Assert.Single(Diff([],[3])));
        Assert.Equal(After(3,new Index(0)),added.After);
    }
}
