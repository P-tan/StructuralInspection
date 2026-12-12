using System.Collections.Immutable;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Key = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;

using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ConformanceRoot(IReadOnlyList<ConformanceItem> Items);
public sealed record ConformanceItem([property:InspectionKey] int Id,int Value);

[GenerateInspection]
public sealed record ConformanceMultiInt(IReadOnlyDictionary<string,HashSet<int>> Items);
[GenerateInspection]
public sealed record ConformanceMultiDouble(IReadOnlyDictionary<string,HashSet<double>> Items);

public sealed class V2ConformanceAuditTests
{
    private static readonly InspectionPath ItemsPath=InspectionPath.Root.Append(new Member("Items"));
    private static IEnumerable<ConformanceItem[]> Inputs(int[] keys)
    {
        yield return [];
        foreach(var key in keys)
        foreach(var rest in Inputs(keys.Where(k=>k!=key).ToArray()))
        for(int value=0;value<2;value++)
            yield return [new(key,value),..rest];
    }

    private static Group Project(ConformanceItem item)=>new(Key.Create(item.Id),GroupKind.Object,[
        Scalar.Create(new Member("Id"),item.Id),
        Scalar.Create(new Member("Value"),item.Value)]);

    // Independent quadratic reference over domain records. No production
    // matching, generated projection, or tree comparison is used.
    internal static Change[] Oracle(ConformanceItem[] before,ConformanceItem[] after)
    {
        var expected=new List<Change>();
        for(int i=0;i<before.Length;i++)
        {
            var item=before[i];
            if(!after.Any(x=>x.Id==item.Id))
                expected.Add(new Removed(ItemsPath.Append(Key.Create(item.Id)),Project(item),i));
        }
        for(int i=0;i<after.Length;i++)
        {
            var item=after[i];
            int previous=Array.FindIndex(before,x=>x.Id==item.Id);
            var path=ItemsPath.Append(Key.Create(item.Id));
            if(previous<0)expected.Add(new Added(path,Project(item),i));
            else if(before[previous].Value!=item.Value)
                expected.Add(new Modified(path.Append(new Member("Value")),Scalar.Create(new Member("Value"),before[previous].Value),Scalar.Create(new Member("Value"),item.Value)));
        }
        var oldOrder=before.Where(x=>after.Any(y=>y.Id==x.Id)).Select(x=>x.Id).ToArray();
        var newOrder=after.Where(x=>before.Any(y=>y.Id==x.Id)).Select(x=>x.Id).ToArray();
        if(!oldOrder.SequenceEqual(newOrder))
            expected.Add(new Reordered(ItemsPath,oldOrder.Select(x=>Key.Create(x)).ToImmutableArray(),
                newOrder.Select(x=>Key.Create(x)).ToImmutableArray()));
        return expected.ToArray();
    }

    [Fact]
    public void Exhaustive_keyed_domain_agrees_with_independent_oracle_in_four_paths()
    {
        var inputs=Inputs([0,1,2]).ToArray();
        Assert.Equal(79,inputs.Length);
        var builder=InspectionConfiguration.CreateBuilder();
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
                Assert.Equal(expected,roots[i].CompareStructure(roots[j]).Changes.ToArray());
                Assert.Equal(expected,roots[i].CompareStructure(roots[j],options).Changes.ToArray());
                Assert.Equal(expected,ReflectionInspection.CompareStructure(roots[i],roots[j],options).Changes.ToArray());
                Assert.Equal(expected,trees[i].CompareStructure(trees[j]).Changes.ToArray());
                Assert.Equal(expected.Length==0,trees[i].Equals(trees[j]));
                if(expected.Length==0)Assert.Equal(trees[i].GetHashCode(),trees[j].GetHashCode());
            }
        }
    }

    [Fact]
    public void Empty_map_of_sets_does_not_preserve_unobserved_inner_type()
    {
        var a=new ConformanceMultiInt(new Dictionary<string,HashSet<int>>());
        var b=new ConformanceMultiDouble(new Dictionary<string,HashSet<double>>());
        var at=a.Inspect();
        var bt=b.Inspect();
        Assert.Equal(at,bt);
        Assert.Equal(at.GetHashCode(),bt.GetHashCode());
        Assert.Empty(at.CompareStructure(bt).Changes);
        Assert.Equal(at,ReflectionInspection.Inspect(a));
        Assert.Equal(bt,ReflectionInspection.Inspect(b));
        Assert.Empty(a.CompareStructure(new ConformanceMultiInt(new Dictionary<string,HashSet<int>>())).Changes);
        var custom=new ConformanceMultiInt(new Dictionary<string,HashSet<int>>(StringComparer.OrdinalIgnoreCase));
        var change=Assert.IsType<Modified>(Assert.Single(a.CompareStructure(custom).Changes));
        Assert.Equal(CollectionPolicyChange.KeyEquality,change.PolicyChanges);
        Assert.Equal(change,Assert.Single(at.CompareStructure(custom.Inspect()).Changes));
        Assert.Equal(change,Assert.Single(ReflectionInspection.CompareStructure(a,custom).Changes));
    }
}
