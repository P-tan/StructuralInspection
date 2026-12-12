using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ReflectionConfiguredKeyTests
{
    private sealed record Item(int Channel, string Name, double Area);
    private sealed record Document(IReadOnlyList<Item> Keyed,IReadOnlyList<Item> Positional);

    private sealed class CompositeComparer : IEqualityComparer<(int,string)>
    {
        public bool Equals((int,string) a,(int,string) b)
            => a.Item1==b.Item1&&StringComparer.OrdinalIgnoreCase.Equals(a.Item2,b.Item2);
        public int GetHashCode((int,string) value)
            => HashCode.Combine(value.Item1,value.Item2 is null?0:StringComparer.OrdinalIgnoreCase.GetHashCode(value.Item2));
    }

    [Fact]
    public void Composite_keys_match_typed_values_and_report_survivor_order()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Item>().KeyBy(x=>(x.Channel,x.Name),new CompositeComparer(),"channel-name-v1");
        builder.For<Item>().Member(x=>x.Name).Ignore();
        var options=builder.Build();
        Item[] a=[new(1,"a",10),new(2,"a",20),new(1,"b",30)];
        Item[] b=[new(2,"A",25),new(1,"A",10),new(3,"b",40)];
        var changes=ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray();
        Assert.Collection(changes,
            c=>{
                var removed=Assert.IsType<Removed>(c);
                Assert.Equal((1,"b"),Assert.IsType<(int,string)>(Assert.IsType<Element>(removed.Path.LastSegment!).Value));
                Assert.Equal(2,removed.BeforeIndex);
            },
            c=>{
                var modified=Assert.IsType<Modified>(c);
                Assert.Equal("Area",Assert.IsType<Member>(modified.Path.LastSegment!).Id);
                var key=Assert.IsType<Element>(modified.Path.ToArray()[0]);
                Assert.Equal((2,"A"),Assert.IsType<(int,string)>(key.Value));
                Assert.Equal(typeof((int,string)),key.KeyType);
                Assert.Equal("channel-name-v1",key.Policy.ExplicitId);
            },
            c=>{
                var added=Assert.IsType<Added>(c);
                Assert.Equal(2,added.AfterIndex);
            },
            c=>{
                var reorder=Assert.IsType<Reordered>(c);
                Assert.Equal(new[]{(1,"a"),(2,"a")},reorder.BeforeOrder.Select(x=>Assert.IsType<(int,string)>(x.Value)));
                Assert.Equal(new[]{(2,"A"),(1,"A")},reorder.AfterOrder.Select(x=>Assert.IsType<(int,string)>(x.Value)));
            });
        var before=ReflectionInspection.Inspect(a,options);
        var after=ReflectionInspection.Inspect(b,options);
        Assert.Equal(changes,before.CompareStructure(after).Changes.ToArray());
        Assert.NotEqual(before,after);
        var equal=ReflectionInspection.Inspect(new[]{new Item(1,"A",10),new Item(2,"A",20),new Item(1,"B",30)},options);
        Assert.Equal(before,equal);
        Assert.Equal(before.GetHashCode(),equal.GetHashCode());
    }

    [Fact]
    public void Single_key_and_member_override_use_separate_identity_policies()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Item>().Key(x=>x.Name,StringComparer.OrdinalIgnoreCase,"name-v1");
        builder.For<Document>().Member(x=>x.Positional).Elements<Item>().Positional();
        var options=builder.Build();
        Item[] a=[new(1,"a",10),new(2,"b",20)];
        Item[] b=[a[1],a[0]];
        var left=new Document(a,a);
        var right=new Document(b,b);
        var before=Assert.IsType<Group>(ReflectionInspection.Inspect(left,options));
        Assert.Equal(GroupKind.KeyedSequence,Assert.IsType<Group>(before.Children[0]).Kind);
        Assert.Equal(GroupKind.Sequence,Assert.IsType<Group>(before.Children[1]).Kind);
        var changes=ReflectionInspection.CompareStructure(left,right,options).Changes.ToArray();
        var reorder=Assert.IsType<Reordered>(Assert.Single(changes,c=>c is Reordered));
        Assert.Equal("Keyed",Assert.IsType<Member>(reorder.Path.LastSegment!).Id);
        Assert.Equal(changes,before.CompareStructure(ReflectionInspection.Inspect(right,options)).Changes.ToArray());
        var empty=Assert.IsType<Group>(ReflectionInspection.Inspect(Array.Empty<Item>(),options));
        Assert.Equal(typeof(string),empty.KeyType);
        Assert.Empty(empty.CompareStructure(ReflectionInspection.Inspect(Array.Empty<Item>(),options)).Changes);
    }

    [Fact]
    public void Invalid_keys_fail_during_traversal_and_not_by_silent_positional_fallback()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Item>().KeyBy(x=>(x.Channel,x.Name),new CompositeComparer());
        var options=builder.Build();
        Item[] valid=[new(1,"a",1)];
        Item[] duplicate=[new(1,"a",1),new(1,"A",2)];
        Item[] nullComponent=[new(1,null!,1)];
        Item[] nullElement=[null!];
        Assert.IsType<Group>(ReflectionInspection.Inspect(nullComponent,options));
        foreach(var invalid in new[]{duplicate,nullElement})
        {
            Assert.Throws<ArgumentException>(()=>ReflectionInspection.Inspect(invalid,options));
            var changes=ReflectionInspection.CompareStructure(valid,invalid,options).Changes;
            Assert.Throws<ArgumentException>(()=>changes.ToArray());
        }
    }

    [Fact]
    public void Empty_key_domains_retain_explicit_policy_identity()
    {
        var a=InspectionConfiguration.CreateBuilder();
        var b=InspectionConfiguration.CreateBuilder();
        a.For<Item>().KeyBy(x=>(x.Channel,x.Name),new CompositeComparer(),"a");
        b.For<Item>().KeyBy(x=>(x.Channel,x.Name),new CompositeComparer(),"b");
        var x=ReflectionInspection.Inspect(Array.Empty<Item>(),a.Build());
        var y=ReflectionInspection.Inspect(Array.Empty<Item>(),b.Build());
        Assert.NotEqual(x,y);
        Assert.Equal(CollectionPolicyChange.KeyEquality,Assert.IsType<Modified>(Assert.Single(x.CompareStructure(y).Changes)).PolicyChanges);
    }
}
