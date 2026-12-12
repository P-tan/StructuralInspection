using System.Collections.Frozen;
using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record AdapterQualityRoot(IReadOnlyDictionary<string,int> Map,IReadOnlySet<string> Set);

public sealed class AdapterQualityTests
{
    private static readonly StringComparer P=StringComparer.OrdinalIgnoreCase;
    private static IReadOnlyDictionary<string,int> Map(int kind,string key,int value)
        => kind switch
        {
            0=>new Dictionary<string,int>(P){{key,value}},
            1=>ImmutableDictionary.Create<string,int>(P).Add(key,value),
            2=>new Dictionary<string,int>(P){{key,value}}.ToFrozenDictionary(P),
            3=>new SortedDictionary<string,int>(P){{key,value}},
            4=>new SortedList<string,int>(P){{key,value}},
            5=>ImmutableSortedDictionary.Create<string,int>(P).Add(key,value),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
    private static IReadOnlySet<string> Set(int kind,string key)
        => kind switch
        {
            0=>new HashSet<string>(P){key},
            1=>ImmutableHashSet.Create(P,key),
            2=>new[]{key}.ToFrozenSet(P),
            3=>new SortedSet<string>(P){key},
            4=>ImmutableSortedSet.Create(P,key),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };

    [Fact]
    public void Supported_unordered_adapters_share_typed_semantics_across_implementations()
    {
        var baseline=new AdapterQualityRoot(Map(0,"a",1),Set(0,"a"));
        var expected=new AdapterQualityRoot(Map(0,"A",2),Set(0,"A"));
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<AdapterQualityRoot>().Member(x=>x.Map).Include();
        var options=builder.Build();
        var bt=baseline.Inspect(options);
        var et=expected.Inspect(options);
        var changes=baseline.CompareStructure(expected).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        for(int i=0;i<6;i++)
        for(int j=0;j<5;j++)
        {
            var a=new AdapterQualityRoot(Map(i,"a",1),Set(j,"a"));
            var b=new AdapterQualityRoot(Map(i,"A",2),Set(j,"A"));
            var at=a.Inspect(options);
            var after=b.Inspect(options);
            Assert.Equal(bt,at);
            Assert.Equal(et,after);
            Assert.Equal(bt.GetHashCode(),at.GetHashCode());
            Assert.Equal(et.GetHashCode(),after.GetHashCode());
            Assert.Equal(at,ReflectionInspection.Inspect(a,options));
            Assert.Equal(after,ReflectionInspection.Inspect(b,options));
            Assert.Equal(changes,a.CompareStructure(b).Changes.ToArray());
            Assert.Equal(changes,a.CompareStructure(b,options).Changes.ToArray());
            Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
            Assert.Equal(changes,at.CompareStructure(after).Changes.ToArray());
            Assert.Empty(a.CompareStructure(baseline,options).Changes);
        }
    }

    [Fact]
    public void Sorted_string_policy_without_known_hash_equivalence_is_rejected()
    {
        var a=new AdapterQualityRoot(new SortedDictionary<string,int>(StringComparer.InvariantCulture){{"a",1}},Set(0,"a"));
        var b=new AdapterQualityRoot(Map(0,"a",1),new SortedSet<string>(StringComparer.InvariantCulture){"a"});
        var valid=new AdapterQualityRoot(Map(0,"a",1),Set(0,"a"));
        foreach(var invalid in new[]{a,b})
        {
            Assert.Throws<NotSupportedException>(()=>invalid.Inspect().EnumerateNodes().ToArray());
            Assert.Throws<NotSupportedException>(()=>ReflectionInspection.Inspect(invalid).EnumerateNodes().ToArray());
            Assert.Throws<NotSupportedException>(()=>valid.CompareStructure(invalid).Changes.ToArray());
            Assert.Throws<NotSupportedException>(()=>ReflectionInspection.CompareStructure(valid,invalid).Changes.ToArray());
        }
    }
}
