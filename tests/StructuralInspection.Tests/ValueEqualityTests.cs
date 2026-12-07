using ValueCollections;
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
        var x=Assert.Single(a.Diff(a with {Value=2}));
        var y=Assert.Single(b.Diff(b with {Value=2}));
        Assert.Equal(x,y); Assert.Equal(x.GetHashCode(),y.GetHashCode());
        Assert.IsType<ValueStack<PathSegment>>(x.Path);
        Assert.IsType<ValueArray<PathSegment>>(x.Path.RootFirst());
    }

    [Fact]
    public void Sequence_order_is_semantic_and_unordered_group_display_order_is_preserved()
    {
        NamedValue a=new(new Element(1),new Scalar(2)), b=new(new Element(3),new Scalar(4));
        ValueArray<NamedValue> left=[a,b],right=[b,a];
        var map=new Group(GroupKind.Map,left);var other=new Group(GroupKind.Map,right);
        Assert.Equal(map,other);Assert.Equal(map.GetHashCode(),other.GetHashCode());
        Assert.Equal(a,map.Children[0]);Assert.Equal(b,other.Children[0]);
        Assert.NotEqual(new Group(GroupKind.KeyedSequence,left),new Group(GroupKind.KeyedSequence,right));
        var p0 = new NamedValue(new Index(0), new Scalar(2));
        var p1 = new NamedValue(new Index(1), new Scalar(4));
        Assert.NotEqual(new Group(GroupKind.Sequence, [p0,p1]),
            new Group(GroupKind.Sequence, [new NamedValue(p0.Name,p1.Value),new NamedValue(p1.Name,p0.Value)]));
        Assert.NotEqual(map,new Group(GroupKind.Set,left));
    }
}
