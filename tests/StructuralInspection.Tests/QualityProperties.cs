using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public readonly record struct QualityPayload(int Count,double Weight);
public sealed record QualityRow([property:InspectionKey] int Id,string Tag,QualityPayload? Payload);
[GenerateInspection]
public sealed record QualityRoot(IReadOnlyList<QualityRow> Rows,(int,int) Pair,
    IReadOnlyDictionary<int,IReadOnlyList<int?>> Nested);

public sealed class QualityProperties
{
    private sealed class PairComparer : IEqualityComparer<(int,string)>
    {
        public bool Equals((int,string) a,(int,string) b)=>a.Item1==b.Item1&&StringComparer.OrdinalIgnoreCase.Equals(a.Item2,b.Item2);
        public int GetHashCode((int,string) value)=>HashCode.Combine(value.Item1,StringComparer.OrdinalIgnoreCase.GetHashCode(value.Item2));
    }

    // Stable, independently shrinkable slots preserve the previous mixed-domain
    // coverage: six distinct row keys, permutations, nullable payloads and maps.
    private const int SampleLength=62;
    public const int InputLength=2*SampleLength+1;
    public const int InputRange=240000;
    private static int Slot(int[] input,int offset)=>offset<input.Length?input[offset]:0;

    public static class Inputs
    {
        public static Arbitrary<int[]> MixedInput()=>
            Arb.From(Gen.ArrayOf(Gen.Choose(0,InputRange-1),InputLength),
                ArbMap.Default.ArbFor<int[]>().Shrinker);
    }

    private static QualityRoot Sample(int[] input,int offset)
    {
        int Read(int i,int n)=>Slot(input,offset+i)%n;
        double[] weights=[double.NaN,double.PositiveInfinity,double.NegativeInfinity,-0.0,0.0,double.MaxValue,double.Epsilon,1.25];
        var rows=Enumerable.Range(0,6).Where(i=>Read(6*i,2)!=0)
            .OrderBy(i=>Read(6*i+1,InputRange))
            .Select(i=>new QualityRow(i,Read(6*i+2,2)==0?"a":"A",Read(6*i+3,3)==0?null:
                new QualityPayload(Read(6*i+4,5)-2,weights[Read(6*i+5,8)]))).ToArray();
        var nested=Enumerable.Range(0,3).Where(i=>Read(36+8*i,2)!=0).ToDictionary(i=>i,i=>
            (IReadOnlyList<int?>)Enumerable.Range(0,Read(36+8*i+1,4)).Select(j=>
                Read(36+8*i+2+2*j,3)==0?(int?)null:Read(36+8*i+3+2*j,5)-2).ToArray());
        return new(rows,(Read(60,3),Read(61,3)),nested);
    }

    private static QualityRoot Clone(QualityRoot x,bool changeTag=false)
        => new(x.Rows.Select(r=>r with {Tag=changeTag?r.Tag.ToUpperInvariant():r.Tag}).ToArray(),x.Pair,
            x.Nested.Reverse().ToDictionary(p=>p.Key,p=>(IReadOnlyList<int?>)p.Value.ToArray()));

    private static Change Inverse(Change change)=>change switch
    {
        Added a=>new Removed(a.Path,a.After,a.AfterIndex),
        Removed r=>new Added(r.Path,r.Before,r.BeforeIndex),
        Modified m=>new Modified(m.Path,m.After,m.Before),
        Reordered r=>new Reordered(r.Path,r.AfterOrder,r.BeforeOrder),
        _=>throw new InvalidOperationException()
    };

    private static InspectionOptions[] Configurations()
    {
        var composite=InspectionOptions.CreateBuilder();
        composite.For<QualityRow>().Key(x=>x.Id,x=>x.Tag,new PairComparer(),"case-insensitive-pair");
        composite.For<QualityRow>().Member(x=>x.Tag).Ignore();
        composite.For<double>().Formatter((_,_)=>"constant");
        var positional=InspectionOptions.CreateBuilder();
        positional.For<QualityRow>().Positional();
        positional.For<QualityPayload>().Member(x=>x.Weight).Ignore();
        var atomic=InspectionOptions.CreateBuilder();
        atomic.For<QualityPayload?>().Atomic();
        atomic.For<QualityRow>().Member(x=>x.Tag).Ignore().DisplayName("");
        return [InspectionOptions.Empty,composite.Build(),positional.Build(),atomic.Build()];
    }

    private static readonly InspectionOptions[] Options=Configurations();

    [Property(MaxTest=144,Replay="123,457",Arbitrary=new[]{typeof(Inputs)})]
    public void Mixed_nested_models_obey_equality_inverse_and_backend_parity(int[] input)
        => CheckMixed(input);

    // Temporary comparison baseline: identical domain mapping, number of
    // cases, and assertions, differing only in the input generation/runner.
    [Fact]
    [Trait("QualityExperiment","RandomBaseline")]
    public void Random_baseline()
    {
        foreach(int seed in new[]{17,2026,982451653})
        {
            var random=new Random(seed);
            for(int i=0;i<48;i++)
                CheckMixed(Enumerable.Range(0,InputLength).Select(_=>random.Next(InputRange)).ToArray());
        }
    }

    private static void CheckMixed(int[] input)
    {
        var options=Options;
        var a=Sample(input,0);
        var b=Slot(input,2*SampleLength)%3==0?Clone(a):Sample(input,SampleLength);
        var clone=Clone(a);
        foreach(var option in options)
        {
            var at=a.Inspect(option);var bt=b.Inspect(option);var ct=clone.Inspect(option);
            Assert.Equal(at,ReflectionInspection.Inspect(a,option));
            Assert.Equal(bt,ReflectionInspection.Inspect(b,option));
            Assert.Equal(at,ct);
            Assert.Equal(at.GetHashCode(),ct.GetHashCode());
            Assert.Empty(a.Diff(clone,option));
            var direct=a.Diff(b,option).ToArray();
            Assert.Equal(direct,ReflectionInspection.Diff(a,b,option).ToArray());
            Assert.Equal(direct,at.Diff(bt).ToArray());
            Assert.Equal(at.Equals(bt),direct.Length==0);
            Assert.Equal(at.Equals(bt),bt.Equals(at));
            Assert.Equal(at.Equals(bt),ct.Equals(bt));
            if(at.Equals(bt))Assert.Equal(at.GetHashCode(),bt.GetHashCode());
            Assert.Equal(direct.Length,direct.Select(c=>c.Path).Distinct().Count());
            var reverse=b.Diff(a,option).ToArray();
            Assert.Equal(direct.Length,reverse.Length);
            Assert.True(reverse.ToHashSet().SetEquals(direct.Select(Inverse)),"Inverse changes must agree.");
            if(ReferenceEquals(option,InspectionOptions.Empty))Assert.Equal(direct,a.Diff(b).ToArray());
        }
        var caseVariant=Clone(a,true);
        Assert.Empty(a.Diff(caseVariant,options[1]));
        Assert.Equal(a.Inspect(options[1]),caseVariant.Inspect(options[1]));
    }
}
