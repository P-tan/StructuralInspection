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

    private static QualityRoot Sample(Random random)
    {
        double[] weights=[double.NaN,double.PositiveInfinity,double.NegativeInfinity,-0.0,0.0,double.MaxValue,double.Epsilon,1.25];
        var rows=Enumerable.Range(0,6).Where(_=>random.Next(2)==0).OrderBy(_=>random.Next())
            .Select(i=>new QualityRow(i,random.Next(2)==0?"a":"A",random.Next(3)==0?null:
                new QualityPayload(random.Next(-2,3),weights[random.Next(weights.Length)]))).ToArray();
        var nested=Enumerable.Range(0,3).Where(_=>random.Next(2)==0).ToDictionary(i=>i,i=>
            (IReadOnlyList<int?>)Enumerable.Range(0,random.Next(4)).Select(_=>random.Next(3)==0?(int?)null:random.Next(-2,3)).ToArray());
        return new(rows,(random.Next(3),random.Next(3)),nested);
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

    [Theory]
    [InlineData(17)]
    [InlineData(2026)]
    [InlineData(982451653)]
    public void Mixed_nested_models_obey_equality_inverse_and_backend_parity(int seed)
    {
        var random=new Random(seed);
        var options=Configurations();
        for(int i=0;i<48;i++)
        {
            var a=Sample(random);
            var b=i%3==0?Clone(a):Sample(random);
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
                Assert.True(reverse.ToHashSet().SetEquals(direct.Select(Inverse)),$"seed={seed}, case={i}");
                if(ReferenceEquals(option,InspectionOptions.Empty))Assert.Equal(direct,a.Diff(b).ToArray());
            }
            var caseVariant=Clone(a,true);
            Assert.Empty(a.Diff(caseVariant,options[1]));
            Assert.Equal(a.Inspect(options[1]),caseVariant.Inspect(options[1]));
        }
    }
}
