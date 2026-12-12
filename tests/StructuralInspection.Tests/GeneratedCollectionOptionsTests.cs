using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record GeneratedKeyRoot(IReadOnlyList<GeneratedKeyItem> Items,
    IReadOnlyList<GeneratedKeyItem> Positional);
public sealed record GeneratedKeyItem(int Channel,string Name,double Area);

public sealed class GeneratedCollectionOptionsTests
{
    [Fact]
    public void Configured_composite_keys_have_four_path_parity()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<GeneratedKeyItem>().KeyBy(x=>(x.Channel,x.Name),policyId:"pair-v1");
        builder.For<GeneratedKeyRoot>().Member(x=>x.Positional).Elements<GeneratedKeyItem>().Positional();
        builder.For<GeneratedKeyItem>().Member(x=>x.Name).Ignore();
        var options=builder.Build();
        GeneratedKeyItem[] a=[new(1,"a",10),new(2,"a",20),new(1,"b",30)];
        GeneratedKeyItem[] b=[new(2,"a",25),new(1,"a",10),new(3,"b",40)];
        var before=new GeneratedKeyRoot(a,a);
        var after=new GeneratedKeyRoot(b,b);
        var bt=before.Inspect(options);
        var at=after.Inspect(options);
        Assert.Equal(ReflectionInspection.Inspect(before,options),bt);
        Assert.Equal(ReflectionInspection.Inspect(after,options),at);
        var diff=before.CompareStructure(after,options).Changes.ToArray();
        Assert.Equal(diff,ReflectionInspection.CompareStructure(before,after,options).Changes.ToArray());
        Assert.Equal(diff,bt.CompareStructure(at).Changes.ToArray());
        var reorder=Assert.IsType<Reordered>(Assert.Single(diff,c=>c is Reordered));
        Assert.Equal("pair-v1",reorder.AfterOrder[0].Policy.ExplicitId);
        Assert.Equal(typeof((int,string)),reorder.AfterOrder[0].KeyType);
        Assert.NotNull(new GeneratedKeyRoot([new(1,null!,1)],[]).Inspect(options));
        Assert.Throws<ArgumentException>(()=>new GeneratedKeyRoot([new(1,"a",1),new(1,"a",2)],[]).Inspect(options).EnumerateNodes().ToArray());
    }

    [Fact]
    public void All_collection_shapes_share_generated_and_reflection_semantics()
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
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ReflectionCollectionSample>().Member(x=>x.Map).Include();
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal(a.Inspect(),before);
        Assert.Equal(b.Inspect(),after);
        Assert.Equal(ReflectionInspection.Inspect(a,options),before);
        Assert.Equal(ReflectionInspection.Inspect(b,options),after);
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        Assert.Equal(a.CompareStructure(b).Changes.ToArray(),changes);
        Assert.Equal(ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray(),changes);
        Assert.Equal(before.CompareStructure(after).Changes.ToArray(),changes);
    }
}
