using System.Collections.Immutable;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record PolicySample(IReadOnlyDictionary<string,string> Map,IReadOnlySet<string> Set,IReadOnlyList<string> List);
[GenerateInspection]
public sealed record OrderedSample(IReadOnlyDictionary<string,int> Map);
[GenerateInspection]
public sealed record MultiSample(IValueMultiMap<string,string> Map);
[GenerateInspection]
public sealed record KeyedPolicySample(IReadOnlyList<Peak> Items);
[GenerateInspection]
public sealed record StructuralPolicySample(IReadOnlyDictionary<int,Peak> Map);

public sealed class CollectionPolicyTests
{
    private static readonly StringComparer P=StringComparer.OrdinalIgnoreCase;
    private static PolicySample Sample(string key,string value)=>new(
        new ValueDictionary<string,string>([new(key,value)],P,P),
        new ValueFrozenSet<string>([key],P),new ValueArray<string>([value],P));

    [Fact]
    public void Equivalent_representatives_share_tree_and_path_identity()
    {
        var a=Sample("a","x");var b=Sample("A","X") with { Set=a.Set };
        Assert.Empty(a.Diff(b));Assert.Equal(a.Inspect(),b.Inspect());Assert.Equal(a.Inspect().GetHashCode(),b.Inspect().GetHashCode());
        var c=Sample("A","y") with { Set=a.Set };var d=Sample("a","Y") with { Set=a.Set };
        var left=a.Diff(c).ToArray();var right=b.Diff(d).ToArray();
        Assert.Equal(2,left.Length);Assert.Equal(left,right);
        Assert.Equal(left[0].GetHashCode(),right[0].GetHashCode());
        var element=Assert.IsType<Element>(left.Single(x=>x.Path.Peek() is Element).Path.Peek());
        Assert.Equal("A",element.Key);
    }

    [Fact]
    public void Empty_policy_changes_are_not_silently_ignored()
    {
        var a=new PolicySample(new ValueDictionary<string,string>([],P,P),new ValueSet<string>([],P),new ValueArray<string>([],P));
        var b=new PolicySample(ValueDictionary<string,string>.Empty,ValueSet<string>.Empty,ValueArray<string>.Empty);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        var changes=a.Diff(b).ToArray();Assert.Equal(3,changes.Length);
        Assert.All(changes,c=>{Assert.Equal(ChangeKind.Modified,c.Kind);Assert.IsType<Group>(c.Before);Assert.IsType<Group>(c.After);});
    }

    [Fact]
    public void Native_dictionary_and_set_use_real_comparer()
    {
        var a=new PolicySample(new Dictionary<string,string>(P){{"a","x"}},new HashSet<string>(P){"a"},["x"]);
        var b=new PolicySample(new Dictionary<string,string>(P){{"A","x"}},new HashSet<string>(P){"A"},["x"]);
        var setChange=Assert.IsType<Modified>(Assert.Single(a.Diff(b)));
        Assert.Equal("A",Assert.IsType<Element>(setChange.Path.Peek()).Key);
        Assert.Equal("a",Assert.IsType<Scalar>(setChange.Before).Value);
        Assert.Equal("A",Assert.IsType<Scalar>(setChange.After).Value);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(setChange,Assert.Single(a.Inspect().Diff(b.Inspect())));
        var c=b with{Map=new Dictionary<string,string>(P){{"A","y"}}};
        Assert.Equal(ChangeKind.Modified,Assert.Single(b.Diff(c)).Kind);
    }

    [Fact]
    public void Ordered_maps_have_order_sensitive_trees_and_reorder_changes()
    {
        var a=new OrderedSample(new ValueOrderedDictionary<string,int>([new("a",1),new("b",2)],P));
        var b=new OrderedSample(new ValueOrderedDictionary<string,int>([new("B",2),new("A",1)],P));
        Assert.NotEqual(a.Inspect(),b.Inspect());
        var change=Assert.Single(a.Diff(b));Assert.Equal(ChangeKind.Reordered,change.Kind);
        Assert.Equal(GroupKind.KeyedSequence,Assert.IsType<Group>(Assert.IsType<Group>(a.Inspect()).Children[0].Value).Kind);
        var unordered=new OrderedSample(new ValueDictionary<string,int>([new("a",1),new("b",2)],P));
        Assert.Equal(ChangeKind.Modified,Assert.Single(a.Diff(unordered)).Kind);
    }

    [Fact]
    public void Multimap_nested_sets_and_empty_policies_are_preserved()
    {
        var a=new MultiSample(new ValueMultiMap<string,string>([new("a","x")],P,P));
        var b=new MultiSample(new ValueMultiMap<string,string>([new("A","X")],P,P));
        Assert.IsType<Modified>(Assert.Single(a.Diff(b)));
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(a.Diff(b).ToArray(),a.Inspect().Diff(b.Inspect()).ToArray());
        var c=new MultiSample(new ValueMultiMap<string,string>([new("A","z")],P,P));
        Assert.Equal(2,a.Diff(c).Count());
        var empty=new MultiSample(new ValueMultiMap<string,string>([],P,P));
        Assert.Equal(ChangeKind.Modified,Assert.Single(empty.Diff(new MultiSample(ValueMultiMap<string,string>.Empty))).Kind);
    }

    [Fact]
    public void Unknown_policies_and_keyed_sequence_conflicts_fail_explicitly()
    {
        var a=new OrderedSample(new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(new Dictionary<string,int>(P)));
        Assert.Throws<NotSupportedException>(()=>a.Inspect());
        var custom=new ValueArray<Peak>([new Peak(1,1)],new PeakComparer());
        var b=new KeyedPolicySample(custom);
        Assert.Throws<NotSupportedException>(()=>b.Inspect());
        Assert.Throws<NotSupportedException>(()=>b.Diff(new KeyedPolicySample([new Peak(1,2)])).ToArray());
    }
    [Fact]
    public void Native_structural_value_comparer_does_not_force_atomic_decomposition()
    {
        var comparer=new PeakComparer();
        var a=new StructuralPolicySample(new ValueDictionary<int,Peak>([new(1,new Peak(1,10))],
            EqualityComparer<int>.Default,comparer));
        var b=new StructuralPolicySample(new ValueDictionary<int,Peak>([new(1,new Peak(1,20))],
            EqualityComparer<int>.Default,comparer));
        var change=Assert.IsType<Modified>(Assert.Single(a.Diff(b)));
        Assert.Equal("Area",Assert.IsType<Member>(change.Path.Peek()).Id);
        Assert.Equal(change,Assert.Single(a.Inspect().Diff(b.Inspect())));
        Assert.NotEqual(a.Inspect(),b.Inspect());
        var group=Assert.IsType<Group>(Assert.IsType<Group>(a.Inspect()).Children[0].Value);
        Assert.IsType<Group>(group.Children[0].Value);
        Assert.Null(group.CustomValueComparer);
    }

    [Fact]
    public void Empty_keyed_groups_retain_declared_key_domain()
    {
        var ints=InspectionRuntime.InspectKeyed(Array.Empty<int>(),static x=>x,
            static x=>Scalar.Create(x),GroupKind.Map);
        var longs=InspectionRuntime.InspectKeyed(Array.Empty<long>(),static x=>x,
            static x=>Scalar.Create(x),GroupKind.Map);
        Assert.Equal(typeof(int),ints.KeyType);
        Assert.Equal(typeof(long),longs.KeyType);
        Assert.NotEqual(ints,longs);
        Assert.Equal(CollectionPolicyChange.KeyEquality,Assert.Single(ints.Diff(longs)).PolicyChanges);
    }

    private sealed class PeakComparer:IEqualityComparer<Peak>
    {
        public bool Equals(Peak? a,Peak? b)=>a?.Id==b?.Id;
        public int GetHashCode(Peak p)=>p.Id;
    }
}
