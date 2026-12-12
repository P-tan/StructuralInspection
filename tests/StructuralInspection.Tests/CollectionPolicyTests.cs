using System.Collections.Immutable;
using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record PolicySample(IReadOnlyDictionary<string,string> Map,IReadOnlySet<string> Set,IReadOnlyList<string> List);
[GenerateInspection]
public sealed record OrderedSample(IReadOnlyDictionary<string,int> Map);
[GenerateInspection]
public sealed record MultiSample(IReadOnlyDictionary<string,HashSet<string>> Map);
[GenerateInspection]
public sealed record KeyedPolicySample(IReadOnlyList<Peak> Items);
[GenerateInspection]
public sealed record StructuralPolicySample(IReadOnlyDictionary<int,Peak> Map);

public sealed class CollectionPolicyTests
{
    private static readonly StringComparer P=StringComparer.OrdinalIgnoreCase;
    private static PolicySample Sample(string key,string value)=>new(
        ImmutableDictionary.Create<string,string>(P,P).Add(key,value),
        new HashSet<string>(P){key},new ValueArray<string>([value],P));

    [Fact]
    public void Equivalent_representatives_share_tree_and_path_identity()
    {
        var a=Sample("a","x");var b=Sample("A","X") with { Set=a.Set };
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(P);
        var options=builder.Build();
        Assert.Empty(a.CompareStructure(b,options).Changes);Assert.Equal(a.Inspect(options),b.Inspect(options));Assert.Equal(a.Inspect(options).GetHashCode(),b.Inspect(options).GetHashCode());
        var c=Sample("A","y") with { Set=a.Set };var d=Sample("a","Y") with { Set=a.Set };
        var left=a.CompareStructure(c,options).Changes.ToArray();var right=b.CompareStructure(d,options).Changes.ToArray();
        Assert.Equal(2,left.Length);Assert.Equal(left,right);
        Assert.Equal(left[0].GetHashCode(),right[0].GetHashCode());
        var element=Assert.IsType<Element>(left.Single(x=>x.Path.LastSegment! is Element).Path.LastSegment!);
        Assert.Equal("A",element.Value);
    }

    [Fact]
    public void Empty_policy_changes_are_not_silently_ignored()
    {
        var a=new PolicySample(ImmutableDictionary.Create<string,string>(P,P),new HashSet<string>(P),new ValueArray<string>([],P));
        var b=new PolicySample(ImmutableDictionary<string,string>.Empty,new HashSet<string>(),ValueArray<string>.Empty);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        var changes=a.CompareStructure(b).Changes.ToArray();Assert.Equal(2,changes.Length);
        Assert.All(changes,c=>{var m=Assert.IsType<Modified>(c);Assert.IsType<Group>(m.Before);Assert.IsType<Group>(m.After);});
    }

    [Fact]
    public void Native_dictionary_and_set_use_real_comparer()
    {
        var a=new PolicySample(new Dictionary<string,string>(P){{"a","x"}},new HashSet<string>(P){"a"},["x"]);
        var b=new PolicySample(new Dictionary<string,string>(P){{"A","x"}},new HashSet<string>(P){"A"},["x"]);
        var setChange=Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal("A",Assert.IsType<Element>(setChange.Path.LastSegment!).Value);
        Assert.Equal("a",Assert.IsType<Scalar>(setChange.Before).Value);
        Assert.Equal("A",Assert.IsType<Scalar>(setChange.After).Value);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(setChange,Assert.Single(a.Inspect().CompareStructure(b.Inspect()).Changes));
        var c=b with{Map=new Dictionary<string,string>(P){{"A","y"}}};
        Assert.IsType<Modified>(Assert.Single(b.CompareStructure(c).Changes));
    }

    [Fact]
    public void Ordered_maps_have_order_sensitive_trees_and_reorder_changes()
    {
        var a=new OrderedSample(new OrderedDictionary<string,int>(P){{"a",1},{"b",2}});
        var b=new OrderedSample(new OrderedDictionary<string,int>(P){{"B",2},{"A",1}});
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.IsType<Reordered>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal(GroupKind.KeyedSequence,Assert.IsType<Group>(Assert.IsType<Group>(a.Inspect()).Children[0]).Kind);
        var unordered=new OrderedSample(new Dictionary<string,int>(P){{"a",1},{"b",2}});
        Assert.IsType<Modified>(Assert.Single(a.CompareStructure(unordered).Changes));
    }

    [Fact]
    public void Map_of_sets_preserves_nested_membership_and_outer_empty_policy()
    {
        var a=new MultiSample(new Dictionary<string,HashSet<string>>(P){{"a",new HashSet<string>(P){"x"}}});
        var b=new MultiSample(new Dictionary<string,HashSet<string>>(P){{"A",new HashSet<string>(P){"X"}}});
        Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(a.CompareStructure(b).Changes.ToArray(),a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray());
        var c=new MultiSample(new Dictionary<string,HashSet<string>>(P){{"A",new HashSet<string>(P){"z"}}});
        Assert.Equal(2,a.CompareStructure(c).Changes.Count());
        var empty=new MultiSample(new Dictionary<string,HashSet<string>>(P));
        Assert.Equal(CollectionPolicyChange.KeyEquality,Assert.IsType<Modified>(Assert.Single(empty.CompareStructure(new MultiSample(new Dictionary<string,HashSet<string>>())).Changes)).PolicyChanges);
    }

    [Fact]
    public void Unknown_map_policies_fail_and_erased_sequence_uses_declared_identity()
    {
        var a=new OrderedSample(new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(new Dictionary<string,int>(P)));
        Assert.Throws<NotSupportedException>(()=>a.Inspect().EnumerateNodes().ToArray());
        var custom=new ValueArray<Peak>([new Peak(1,1)],new PeakComparer());
        var b=new KeyedPolicySample(custom);
        Assert.Equal(b.Inspect(),new KeyedPolicySample([new Peak(1,1)]).Inspect());
        Assert.IsType<Modified>(Assert.Single(b.CompareStructure(new KeyedPolicySample([new Peak(1,2)])).Changes));
    }
    [Fact]
    public void Native_structural_value_comparer_does_not_force_atomic_decomposition()
    {
        var comparer=new PeakComparer();
        var a=new StructuralPolicySample(ImmutableDictionary.Create<int,Peak>(EqualityComparer<int>.Default,comparer).Add(1,new Peak(1,10)));
        var b=new StructuralPolicySample(ImmutableDictionary.Create<int,Peak>(EqualityComparer<int>.Default,comparer).Add(1,new Peak(1,20)));
        var change=Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal("Area",Assert.IsType<Member>(change.Path.LastSegment!).Id);
        Assert.Equal(change,Assert.Single(a.Inspect().CompareStructure(b.Inspect()).Changes));
        Assert.NotEqual(a.Inspect(),b.Inspect());
        var group=Assert.IsType<Group>(Assert.IsType<Group>(a.Inspect()).Children[0]);
        Assert.IsType<Group>(group.Children[0]);
        Assert.Equal(group,Assert.IsType<Group>(Assert.IsType<Group>(new StructuralPolicySample(new Dictionary<int,Peak>{{1,new Peak(1,10)}}).Inspect()).Children[0]));
    }

    [Fact]
    public void Empty_keyed_groups_retain_declared_key_domain()
    {
        var ints=Assert.IsType<Group>(ReflectionInspection.Inspect(new Dictionary<int,int>()));
        var longs=Assert.IsType<Group>(ReflectionInspection.Inspect(new Dictionary<long,long>()));
        Assert.Equal(typeof(int),ints.KeyType);
        Assert.Equal(typeof(long),longs.KeyType);
        Assert.NotEqual(ints,longs);
        Assert.Equal(CollectionPolicyChange.KeyEquality,Assert.IsType<Modified>(Assert.Single(ints.CompareStructure(longs).Changes)).PolicyChanges);
    }

    private sealed class PeakComparer:IEqualityComparer<Peak>
    {
        public bool Equals(Peak? a,Peak? b)=>a?.Id==b?.Id;
        public int GetHashCode(Peak p)=>p.Id;
    }
}
