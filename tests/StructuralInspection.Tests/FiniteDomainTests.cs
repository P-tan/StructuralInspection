using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;
namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record FiniteSequence(IReadOnlyList<int> Values);

public sealed class FiniteDomainTests
{
    private static int[][] Words()=>Enumerable.Range(0,4)
        .SelectMany(n=>Enumerable.Range(0,(int)Math.Pow(3,n)).Select(code=>
            Enumerable.Range(0,n).Select(i=>code/(int)Math.Pow(3,i)%3).ToArray())).ToArray();

    [Fact]
    public void Every_small_sequence_pair_matches_independent_positional_model()
    {
        var words=Words();
        foreach(var a in words)
        foreach(var b in words)
        {
            var left=new FiniteSequence(a);var right=new FiniteSequence(b);
            var changes=left.CompareStructure(right).Changes.ToArray();
            Assert.Equal(a.SequenceEqual(b),changes.Length==0);
            Assert.Equal(a.SequenceEqual(b),left.Inspect().Equals(right.Inspect()));
            if(changes.Length==0)Assert.Equal(left.Inspect().GetHashCode(),right.Inspect().GetHashCode());
            var expected=new List<(int Index,Type Kind,int? Before,int? After)>();
            for(int i=0;i<Math.Max(a.Length,b.Length);i++)
            {
                if(i>=a.Length)expected.Add((i,typeof(Added),null,b[i]));
                else if(i>=b.Length)expected.Add((i,typeof(Removed),a[i],null));
                else if(a[i]!=b[i])expected.Add((i,typeof(Modified),a[i],b[i]));
            }
            Assert.Equal(expected.Count,changes.Length);
            for(int i=0;i<changes.Length;i++)
            {
                var c=changes[i];var e=expected[i];
                Assert.Equal(e.Index,Assert.IsType<Index>(c.Path.LastSegment!).Position);
                Assert.Equal(e.Kind,c.GetType());
                Assert.Equal(e.Before,c switch { Modified { Before: Scalar bs }=>(int?)bs.Value, Removed { Before: Scalar rs }=>(int?)rs.Value,_=>null });
                Assert.Equal(e.After,c switch { Modified { After: Scalar ass }=>(int?)ass.Value, Added { After: Scalar ads }=>(int?)ads.Value,_=>null });
            }
            Assert.Equal(changes,left.CompareStructure(right).Changes.ToArray());
        }
    }
}
