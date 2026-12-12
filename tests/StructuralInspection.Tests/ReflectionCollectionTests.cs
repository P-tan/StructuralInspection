using System.Collections;
using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ReflectionCollectionSample(
    IReadOnlyList<int> Positional,
    IReadOnlyList<Peak> Keyed,
    IReadOnlyDictionary<string,string> Map,
    IReadOnlySet<string?> Set,
    IReadOnlyDictionary<string,HashSet<int>> Multi,
    IReadOnlyList<QueueRow> Queue,
    SignedFlags Flags);

public sealed record QueueRow(int Element,int Priority);

public sealed class ReflectionCollectionTests
{
    [Fact]
    public void Reflection_generator_and_tree_agree_on_collection_changes()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        var a=new ReflectionCollectionSample([1,2,3],
            [new Peak(1,10),new Peak(2,20),new Peak(3,30)],
            new OrderedDictionary<string,string>(p) { ["a"]="X",["b"]="Y" },
            new HashSet<string?>(p){null,"a"},
            new Dictionary<string,HashSet<int>>(p) { ["a"]=[1],["b"]=[2] },
            [new(1,1),new(2,2)],SignedFlags.All);
        var b=new ReflectionCollectionSample([1,4],
            [new Peak(3,35),new Peak(1,10),new Peak(4,40)],
            new OrderedDictionary<string,string>(p) { ["B"]="y",["A"]="Z" },
            new HashSet<string?>(p){"A","b"},
            new Dictionary<string,HashSet<int>>(p) { ["A"]=[3],["b"]=[2] },
            [new(3,1),new(2,2)],SignedFlags.High);
        var before=ReflectionInspection.Inspect(a);
        var after=ReflectionInspection.Inspect(b);
        Assert.Equal(a.Inspect(),before);
        Assert.Equal(b.Inspect(),after);
        Assert.Equal(a.Inspect().GetHashCode(),before.GetHashCode());
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.NotEmpty(changes);
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        Assert.Equal(changes,before.CompareStructure(after).Changes.ToArray());
    }

    [Fact]
    public void Explicit_scalar_equality_overrides_native_collection_value_defaults()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(StringComparer.Ordinal,"ordinal");
        var options=builder.Build();
        var a=new ValueArray<string>(["a"],StringComparer.OrdinalIgnoreCase);
        var b=new ValueArray<string>(["A"],StringComparer.OrdinalIgnoreCase);
        var change=Assert.IsType<Modified>(Assert.Single(ReflectionInspection.CompareStructure(a,b,options).Changes));
        Assert.Equal("ordinal",Assert.IsType<Scalar>(change.After).Policy.ExplicitId);
        Assert.Equal(change,Assert.Single(ReflectionInspection.Inspect(a,options).CompareStructure(ReflectionInspection.Inspect(b,options)).Changes));
        Assert.Single(ReflectionInspection.CompareStructure(a,b).Changes);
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
    public void Positional_compare_captures_and_disposes_both_sources_once()
    {
        var a=new Tracked(1,2,3);
        var b=new Tracked(4,2,5);
        var changes=ReflectionInspection.CompareStructure<IReadOnlyCollection<int>>(a,b).Changes;
        Assert.Equal(0,a.Reads);
        Assert.True(changes.Any());
        Assert.Equal(3,a.Reads);
        Assert.Equal(3,b.Reads);
        Assert.Equal(1,a.Disposals);
        Assert.Equal(1,b.Disposals);
        Assert.Equal(2,changes.Count());
        Assert.Equal(1,a.Disposals);
        Assert.Equal(1,b.Disposals);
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
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(a).EnumerateNodes().ToArray());
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(new Node(),b).Changes.ToArray());
    }

    [Fact]
    public void Positional_override_disables_attribute_identity()
    {
        var a=new[]{new Peak(1,10),new Peak(2,20)};
        var b=new[]{a[1],a[0]};
        Assert.IsType<Reordered>(Assert.Single(ReflectionInspection.CompareStructure(a,b).Changes));
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Peak>().Positional();
        var options=builder.Build();
        Assert.Equal(GroupKind.Sequence,Assert.IsType<Group>(ReflectionInspection.Inspect(a,options)).Kind);
        Assert.DoesNotContain(ReflectionInspection.CompareStructure(a,b,options).Changes,c=>c is Reordered);
    }
}
