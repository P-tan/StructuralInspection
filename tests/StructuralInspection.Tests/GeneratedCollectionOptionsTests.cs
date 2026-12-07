using ValueCollections;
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
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedKeyItem>().Key(x=>x.Channel,x=>x.Name,policyId:"pair-v1");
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
        var diff=before.Diff(after,options).ToArray();
        Assert.Equal(diff,ReflectionInspection.Diff(before,after,options).ToArray());
        Assert.Equal(diff,bt.Diff(at).ToArray());
        var reorder=Assert.IsType<Reordered>(Assert.Single(diff,c=>c is Reordered));
        Assert.Equal("pair-v1",reorder.AfterOrder[0].ExplicitEqualityPolicyId);
        Assert.Equal(typeof((int,string)),reorder.AfterOrder[0].KeyType);
        Assert.Throws<ArgumentException>(()=>new GeneratedKeyRoot([new(1,null!,1)],[]).Inspect(options));
        Assert.Throws<ArgumentException>(()=>new GeneratedKeyRoot([new(1,"a",1),new(1,"a",2)],[]).Inspect(options));
    }

    [Fact]
    public void All_collection_shapes_share_generated_and_reflection_semantics()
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
        var builder=InspectionOptions.CreateBuilder();
        builder.For<ReflectionCollectionSample>().Member(x=>x.Map).DisplayName("Map label");
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal(a.Inspect(),before);
        Assert.Equal(b.Inspect(),after);
        Assert.Equal(ReflectionInspection.Inspect(a,options),before);
        Assert.Equal(ReflectionInspection.Inspect(b,options),after);
        var changes=a.Diff(b,options).ToArray();
        Assert.Equal(a.Diff(b).ToArray(),changes);
        Assert.Equal(ReflectionInspection.Diff(a,b,options).ToArray(),changes);
        Assert.Equal(before.Diff(after).ToArray(),changes);
    }
}
