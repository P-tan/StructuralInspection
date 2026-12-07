using System.Collections;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ReflectionCollectionSample(
    IReadOnlyList<int> Positional,
    IReadOnlyList<Peak> Keyed,
    IReadOnlyDictionary<string,string> Map,
    IReadOnlySet<string?> Set,
    IValueMultiMap<string,int> Multi,
    IValuePriorityQueue<int,int> Queue,
    SignedFlags Flags);

public sealed class ReflectionCollectionTests
{
    [Fact]
    public void Reflection_generator_and_tree_agree_on_collection_changes()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        var a=new ReflectionCollectionSample([1,2,3],
            [new Peak(1,10),new Peak(2,20),new Peak(3,30)],
            new ValueOrderedDictionary<string,string>([new("a","X"),new("b","Y")],p,p),
            new HashSet<string?>(p){null,"a"},
            new ValueMultiMap<string,int>([new("a",1),new("b",2)],p),
            new ValuePriorityQueue<int,int>([(1,1),(2,2)]),SignedFlags.All);
        var b=new ReflectionCollectionSample([1,4],
            [new Peak(3,35),new Peak(1,10),new Peak(4,40)],
            new ValueOrderedDictionary<string,string>([new("B","y"),new("A","Z")],p,p),
            new HashSet<string?>(p){"A","b"},
            new ValueMultiMap<string,int>([new("A",3),new("b",2)],p),
            new ValuePriorityQueue<int,int>([(3,1),(2,2)]),SignedFlags.High);
        var before=ReflectionInspection.Inspect(a);
        var after=ReflectionInspection.Inspect(b);
        Assert.Equal(a.Inspect(),before);
        Assert.Equal(b.Inspect(),after);
        Assert.Equal(a.Inspect().GetHashCode(),before.GetHashCode());
        var changes=a.Diff(b).ToArray();
        Assert.NotEmpty(changes);
        Assert.Equal(changes,ReflectionInspection.Diff(a,b).ToArray());
        Assert.Equal(changes,before.Diff(after).ToArray());
    }

    [Fact]
    public void Explicit_scalar_equality_overrides_native_collection_value_defaults()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<string>().Equality(StringComparer.Ordinal,"ordinal");
        var options=builder.Build();
        var a=new ValueArray<string>(["a"],StringComparer.OrdinalIgnoreCase);
        var b=new ValueArray<string>(["A"],StringComparer.OrdinalIgnoreCase);
        var change=Assert.IsType<Modified>(Assert.Single(ReflectionInspection.Diff(a,b,options)));
        Assert.Equal("ordinal",Assert.IsType<Scalar>(change.After).ExplicitEqualityPolicyId);
        Assert.Equal(change,Assert.Single(ReflectionInspection.Inspect(a,options).Diff(ReflectionInspection.Inspect(b,options))));
        Assert.Empty(ReflectionInspection.Diff(a,b));
    }

    private sealed class Tracked(params int[] values):IReadOnlyCollection<int>
    {
        public int Count=>values.Length;
        public int Reads { get; private set; }
        public int Disposals { get; private set; }
        public IEnumerator<int> GetEnumerator()
        {
            try { foreach(var v in values){ Reads++;yield return v; } }
            finally { Disposals++; }
        }
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    [Fact]
    public void Positional_diff_stops_early_and_disposes_both_inputs()
    {
        var a=new Tracked(1,2,3);
        var b=new Tracked(4,2,5);
        var changes=ReflectionInspection.Diff<IReadOnlyCollection<int>>(a,b);
        Assert.Equal(0,a.Reads);
        Assert.True(changes.Any());
        Assert.Equal(1,a.Reads);
        Assert.Equal(1,b.Reads);
        Assert.Equal(1,a.Disposals);
        Assert.Equal(1,b.Disposals);
        Assert.Equal(2,changes.Count());
        Assert.Equal(2,a.Disposals);
        Assert.Equal(2,b.Disposals);
    }

    private sealed class Node
    {
        public IReadOnlyList<Node> Children { get; set; }=[];
    }

    [Fact]
    public void Collection_cycles_fail_and_shared_children_are_allowed()
    {
        var leaf=new Node();
        var dag=new Node{Children=[leaf,leaf]};
        Assert.IsType<Group>(ReflectionInspection.Inspect(dag));
        var a=new Node();a.Children=[a];
        var b=new Node();b.Children=[b];
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(a));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(a,b).ToArray());
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Diff(new Node(),b).ToArray());
    }

    [Fact]
    public void Positional_override_disables_attribute_identity()
    {
        var a=new[]{new Peak(1,10),new Peak(2,20)};
        var b=new[]{a[1],a[0]};
        Assert.IsType<Reordered>(Assert.Single(ReflectionInspection.Diff(a,b)));
        var builder=InspectionOptions.CreateBuilder();
        builder.For<Peak>().Positional();
        var options=builder.Build();
        Assert.Equal(GroupKind.Sequence,Assert.IsType<Group>(ReflectionInspection.Inspect(a,options)).Kind);
        Assert.DoesNotContain(ReflectionInspection.Diff(a,b,options),c=>c is Reordered);
    }
}
