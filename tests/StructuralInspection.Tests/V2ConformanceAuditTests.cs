using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ConformanceRoot(IReadOnlyList<ConformanceItem> Items);
public sealed record ConformanceItem([property:InspectionKey] int Id,int Value);

[GenerateInspection]
public sealed record ConformanceMultiInt(IValueMultiMap<string,int> Items);
[GenerateInspection]
public sealed record ConformanceMultiDouble(IValueMultiMap<string,double> Items);

public sealed class V2ConformanceAuditTests
{
    private static readonly ValueStack<PathSegment> ItemsPath=ValueStack<PathSegment>.Empty.Push(new Member("Items"));
    private static IEnumerable<ConformanceItem[]> Inputs(int[] keys)
    {
        yield return [];
        foreach(var key in keys)
        foreach(var rest in Inputs(keys.Where(k=>k!=key).ToArray()))
        for(int value=0;value<2;value++)
            yield return [new(key,value),..rest];
    }

    private static Group Project(ConformanceItem item)=>new(GroupKind.Object,[
        new NamedValue(new Member("Id"),Scalar.Create(item.Id)),
        new NamedValue(new Member("Value"),Scalar.Create(item.Value))]);

    // Independent quadratic reference over domain records. No production
    // matching, generated projection, or tree comparison is used.
    internal static Change[] Oracle(ConformanceItem[] before,ConformanceItem[] after)
    {
        var expected=new List<Change>();
        for(int i=0;i<before.Length;i++)
        {
            var item=before[i];
            if(!after.Any(x=>x.Id==item.Id))
                expected.Add(new Removed(ItemsPath.Push(Element.Create(item.Id)),Project(item),i));
        }
        for(int i=0;i<after.Length;i++)
        {
            var item=after[i];
            int previous=Array.FindIndex(before,x=>x.Id==item.Id);
            var path=ItemsPath.Push(Element.Create(item.Id));
            if(previous<0)expected.Add(new Added(path,Project(item),i));
            else if(before[previous].Value!=item.Value)
                expected.Add(new Modified(path.Push(new Member("Value")),Scalar.Create(before[previous].Value),Scalar.Create(item.Value)));
        }
        var oldOrder=before.Where(x=>after.Any(y=>y.Id==x.Id)).Select(x=>x.Id).ToArray();
        var newOrder=after.Where(x=>before.Any(y=>y.Id==x.Id)).Select(x=>x.Id).ToArray();
        if(!oldOrder.SequenceEqual(newOrder))
            expected.Add(new Reordered(ItemsPath,oldOrder.Select(x=>Element.Create(x)).ToValueArray(),
                newOrder.Select(x=>Element.Create(x)).ToValueArray()));
        return expected.ToArray();
    }

    [Fact]
    public void Exhaustive_keyed_domain_agrees_with_independent_oracle_in_four_paths()
    {
        var inputs=Inputs([0,1,2]).ToArray();
        Assert.Equal(79,inputs.Length);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<ConformanceItem>().Key(x=>x.Id);
        var options=builder.Build();
        var roots=inputs.Select(x=>new ConformanceRoot(x)).ToArray();
        var trees=roots.Select(x=>x.Inspect()).ToArray();
        for(int i=0;i<roots.Length;i++)
        {
            Assert.Equal(trees[i],roots[i].Inspect(options));
            Assert.Equal(trees[i],ReflectionInspection.Inspect(roots[i],options));
            for(int j=0;j<roots.Length;j++)
            {
                var expected=Oracle(inputs[i],inputs[j]);
                Assert.Equal(expected,roots[i].Diff(roots[j]).ToArray());
                Assert.Equal(expected,roots[i].Diff(roots[j],options).ToArray());
                Assert.Equal(expected,ReflectionInspection.Diff(roots[i],roots[j],options).ToArray());
                Assert.Equal(expected,trees[i].Diff(trees[j]).ToArray());
                Assert.Equal(expected.Length==0,trees[i].Equals(trees[j]));
                if(expected.Length==0)Assert.Equal(trees[i].GetHashCode(),trees[j].GetHashCode());
            }
        }
    }

    [Fact]
    public void Empty_multimap_does_not_preserve_unobserved_default_inner_type()
    {
        var a=new ConformanceMultiInt(new ValueMultiMap<string,int>([]));
        var b=new ConformanceMultiDouble(new ValueMultiMap<string,double>([]));
        var at=a.Inspect();
        var bt=b.Inspect();
        Assert.Equal(at,bt);
        Assert.Equal(at.GetHashCode(),bt.GetHashCode());
        Assert.Empty(at.Diff(bt));
        Assert.Equal(at,ReflectionInspection.Inspect(a));
        Assert.Equal(bt,ReflectionInspection.Inspect(b));
        Assert.Empty(a.Diff(new ConformanceMultiInt(new ValueMultiMap<string,int>([]))));
        var custom=new ConformanceMultiInt(new ValueMultiMap<string,int>([],StringComparer.OrdinalIgnoreCase));
        var change=Assert.IsType<Modified>(Assert.Single(a.Diff(custom)));
        Assert.Equal(CollectionPolicyChange.KeyEquality,change.PolicyChanges);
        Assert.Equal(change,Assert.Single(at.Diff(custom.Inspect())));
        Assert.Equal(change,Assert.Single(ReflectionInspection.Diff(a,custom)));
    }
}
