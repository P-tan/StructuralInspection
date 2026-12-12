using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record EqualitySample(int Value, IReadOnlyDictionary<int,int> Map, IReadOnlySet<int> Set);

public sealed class ValueEqualityTests
{
    [Fact]
    public void Independent_trees_and_changes_are_value_equal()
    {
        var a = new EqualitySample(1,new Dictionary<int,int>{{1,2},{3,4}},new HashSet<int>{1,2});
        var b = new EqualitySample(1,new Dictionary<int,int>{{3,4},{1,2}},new HashSet<int>{2,1});
        Assert.Equal(a.Inspect(),b.Inspect());
        Assert.Equal(a.Inspect().GetHashCode(),b.Inspect().GetHashCode());
        var x=Assert.Single(a.CompareStructure(a with {Value=2}).Changes);
        var y=Assert.Single(b.CompareStructure(b with {Value=2}).Changes);
        Assert.Equal(x,y); Assert.Equal(x.GetHashCode(),y.GetHashCode());
        Assert.IsType<InspectionPath>(x.Path);
        Assert.Equal(new Member("Value"),Assert.Single(x.Path));
    }

    [Fact]
    public void Sequence_order_is_semantic_and_unordered_group_display_order_is_preserved()
    {
        var a=Scalar.Create(Element.Create(1),2);
        var b=Scalar.Create(Element.Create(3),4);
        var root=PathSegment.Root.Instance;
        var policy=InspectionEquality<int>.Default;
        var map=new Group(root,GroupKind.Map,[a,b],policy);
        var other=new Group(root,GroupKind.Map,[b,a],policy);
        Assert.Equal(map,other);Assert.Equal(map.GetHashCode(),other.GetHashCode());
        Assert.Equal(a,map.Children[0]);Assert.Equal(b,other.Children[0]);
        Assert.NotEqual(new Group(root,GroupKind.KeyedSequence,[a,b],policy),new Group(root,GroupKind.KeyedSequence,[b,a],policy));
        var p0=Scalar.Create(new Index(0),2);
        var p1=Scalar.Create(new Index(1),4);
        Assert.NotEqual(new Group(root,GroupKind.Sequence,[p0,p1]),
            new Group(root,GroupKind.Sequence,[Scalar.Create(p0.Segment,4),Scalar.Create(p1.Segment,2)]));
        Assert.NotEqual(map,new Group(root,GroupKind.Set,[a,b],policy));
    }
}
