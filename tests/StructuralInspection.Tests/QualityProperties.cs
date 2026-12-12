using System.Globalization;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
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
    private const int InputLength=2*SampleLength+1;
    private const int InputRange=240000;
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
        Reordered r=>new Reordered(r.Path,r.AfterOrder.Storage,r.BeforeOrder.Storage),
        _=>throw new InvalidOperationException()
    };

    private static InspectionConfiguration[] Configurations()
    {
        var composite=InspectionConfiguration.CreateBuilder();
        composite.For<QualityRow>().KeyBy(x=>(x.Id,x.Tag),new PairComparer(),"case-insensitive-pair");
        composite.For<QualityRow>().Member(x=>x.Tag).Ignore();
        var positional=InspectionConfiguration.CreateBuilder();
        positional.For<QualityRow>().Positional();
        positional.For<QualityPayload>().Member(x=>x.Weight).Ignore();
        var atomic=InspectionConfiguration.CreateBuilder();
        atomic.For<QualityPayload?>().Atomic();
        atomic.For<QualityRow>().Member(x=>x.Tag).Ignore();
        return [InspectionConfiguration.Empty,composite.Build(),positional.Build(),atomic.Build()];
    }

    private static readonly InspectionConfiguration[] Options=Configurations();

    [Property(MaxTest=144,Replay="123,457",Arbitrary=new[]{typeof(Inputs)})]
    public void Mixed_nested_models_obey_equality_inverse_and_backend_parity(int[] input)
        => CheckMixed(input);

    private static IEnumerable<ProjectedNode> Rows(ProjectedNode? node)
    {
        if(node is null)yield break;
        yield return node;
        foreach(var child in node.Children)
        foreach(var row in Rows(child))
            yield return row;
    }

    private static void CheckProjection(InspectionNode before,InspectionNode after,Change[] direct,int[] input)
    {
        var comparison=before.CompareStructure(after);
        Assert.Equal(direct,comparison.Changes.ToArray());
        var full=comparison.Project(changesOnly:false);
        var sparse=comparison.Project();
        var left=Rows(full.Before).ToArray();
        var right=Rows(full.After).ToArray();
        Assert.Equal(before.EnumerateNodes().Count(),left.Length);
        Assert.Equal(after.EnumerateNodes().Count(),right.Length);
        Assert.Equal(left.Length,left.Select(x=>x.Origin.Path).Distinct().Count());
        Assert.Equal(right.Length,right.Select(x=>x.Origin.Path).Distinct().Count());

        var hidden=ProjectionConfiguration.CreateBuilder();
        hidden.At(InspectionPath.Root).Ignore();
        var asymmetric=comparison.Project(hidden.Build(),null,changesOnly:false);
        Assert.Null(asymmetric.Before);
        Assert.Equal(right.Length,Rows(asymmetric.After).Count());
        var allHidden=comparison.Project(hidden.Build());
        Assert.Null(allHidden.Before);
        Assert.Null(allHidden.After);
        Assert.All(allHidden.Changes,x=>Assert.Equal(ProjectionVisibility.Hidden,x.Visibility));

        var formats=PresentationConfiguration.CreateBuilder();
        formats.For<double>().Formatter((v,c)=>v.ToString("F2",c));
        formats.For<int>().Formatter((v,c)=>v.ToString("D3",c));
        var presentation=formats.Build();
        var contexts=new[]{PresentationContext.ForCulture(CultureInfo.InvariantCulture),
            PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"))};
        foreach(var view in new[]{full,sparse,asymmetric,allHidden})
        {
            Assert.Equal(comparison.Changes.Count(),view.Changes.Count());
            for(int i=0;i<view.Changes.Count();i++)
                Assert.Same(comparison.Changes.ElementAt(i),view.Changes.ElementAt(i).Change);
            CheckSide(view.Before,before,true);
            CheckSide(view.After,after,false);
        }
        // The unfiltered view must retain every original difference, including reorders.
        Assert.All(full.Changes,x=>Assert.Equal(ProjectionVisibility.Visible,x.Visibility));
        Assert.All(sparse.Changes,x=>Assert.Equal(ProjectionVisibility.Visible,x.Visibility));
        var beforeRows=left.ToDictionary<ProjectedNode,ProjectionSource>(x=>x.Source,ReferenceEqualityComparer.Instance);
        foreach(var row in right)
            if(row.Source.Before is not null)
            {
                Assert.True(beforeRows.TryGetValue(row.Source,out var opposite));
                Assert.Same(row.Source.Before,opposite!.Origin.Node);
                Assert.Equal(row.Source.BeforePath,opposite.Origin.Path);
            }
        Assert.Equal(direct,comparison.Changes.ToArray());
        Assert.Equal(direct,before.CompareStructure(after).Changes.ToArray());

        void CheckSide(ProjectedNode? root,InspectionNode snapshot,bool isBefore)
        {
            foreach(var row in Rows(root))
            {
                var origin=row.Origin;
                Assert.True(snapshot.TryGetNode(origin.Path,out var original));
                Assert.Same(origin.Node,original);
                Assert.Same(origin.Node,isBefore?row.Source.Before:row.Source.After);
                Assert.Equal(origin.Path,isBefore?row.Source.BeforePath:row.Source.AfterPath);
                if(row.DirectChange is {} change)
                    Assert.Contains(comparison.Changes,c=>ReferenceEquals(c,change));
                if(row.Source.RelatedChange is {} related)
                    Assert.Contains(comparison.Changes,c=>ReferenceEquals(c,related));
                // Check the persistent Path laws on real generated paths.
                var segments=origin.Path.ToArray();
                var split=Slot(input,segments.Length)%(segments.Length+1);
                var prefix=InspectionPath.Create(segments.Take(split));
                var suffix=InspectionPath.Create(segments.Skip(split));
                Assert.True(origin.Path.StartsWith(prefix));
                Assert.Equal(suffix,origin.Path.RelativeTo(prefix));
                var rebuilt=prefix.Concat(suffix);
                Assert.Equal(origin.Path,rebuilt);
                Assert.Equal(origin.Path.GetHashCode(),rebuilt.GetHashCode());
                Assert.Equal(segments.Reverse(),origin.Path.LeafFirst());
                foreach(var context in contexts)
                {
                    _=row.GetDisplayName(context,presentation);
                    _=row.GetDisplayValue(context,presentation);
                    _=row.GetDisplayKey(context,presentation);
                    _=row.GetChangeDisplay(context,presentation);
                }
                Assert.Same(original,row.Origin.Node);
            }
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
            Assert.Empty(a.CompareStructure(clone,option).Changes);
            var direct=a.CompareStructure(b,option).Changes.ToArray();
            Assert.Equal(direct,ReflectionInspection.CompareStructure(a,b,option).Changes.ToArray());
            Assert.Equal(direct,at.CompareStructure(bt).Changes.ToArray());
            CheckProjection(at,bt,direct,input);
            Assert.Equal(at.Equals(bt),direct.Length==0);
            Assert.Equal(at.Equals(bt),bt.Equals(at));
            Assert.Equal(at.Equals(bt),ct.Equals(bt));
            if(at.Equals(bt))Assert.Equal(at.GetHashCode(),bt.GetHashCode());
            Assert.Equal(direct.Length,direct.Select(c=>c.Path).Distinct().Count());
            var reverse=b.CompareStructure(a,option).Changes.ToArray();
            Assert.Equal(direct.Length,reverse.Length);
            Assert.True(reverse.ToHashSet().SetEquals(direct.Select(Inverse)),"Inverse changes must agree.");
            if(ReferenceEquals(option,InspectionConfiguration.Empty))Assert.Equal(direct,a.CompareStructure(b).Changes.ToArray());
        }
        var caseVariant=Clone(a,true);
        Assert.Empty(a.CompareStructure(caseVariant,options[1]).Changes);
        Assert.Equal(a.Inspect(options[1]),caseVariant.Inspect(options[1]));
    }
}
