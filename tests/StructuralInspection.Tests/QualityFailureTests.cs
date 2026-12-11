using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record QualityFaultRoot(IReadOnlyCollection<int> Items);

public sealed class QualityFailureTests
{
    private sealed class Tracked(bool fail):IReadOnlyCollection<int>
    {
        public int Count=>3;
        public int Opens {get;private set;}
        public int Disposals {get;private set;}
        public IEnumerator<int> GetEnumerator()
        {
            Opens++;
            try
            {
                yield return 1;
                if(fail)throw new InvalidOperationException("enumerator failure");
                yield return 2;
                yield return 3;
            }
            finally{Disposals++;}
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
    }
    private sealed class ThrowingComparer:IEqualityComparer<int>
    {
        public bool Equals(int a,int b)=>throw new InvalidOperationException("comparer failure");
        public int GetHashCode(int x)=>x;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Enumerator_failure_releases_both_operands_in_all_direct_paths(bool failBefore)
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<QualityFaultRoot>().Member(x=>x.Items).Include();
        var options=builder.Build();
        foreach(var backend in new Func<QualityFaultRoot,QualityFaultRoot,IEnumerable<Change>>[]{
            (a,b)=>a.Compare(b).Changes,(a,b)=>a.Compare(b,options).Changes,(a,b)=>ReflectionInspection.Compare(a,b,options).Changes})
        {
            var left=new Tracked(failBefore);var right=new Tracked(!failBefore);
            var diff=backend(new(left),new(right));
            Assert.Equal(0,left.Opens);
            Assert.Equal(0,right.Opens);
            Assert.Equal("enumerator failure",Assert.Throws<InvalidOperationException>(()=>diff.ToArray()).Message);
            Assert.Equal(1,left.Disposals);
            Assert.Equal(1,right.Disposals);
            Assert.Throws<InvalidOperationException>(()=>diff.ToArray());
            Assert.Equal(2,left.Disposals);
            Assert.Equal(2,right.Disposals);
        }
    }

    [Fact]
    public void Comparer_failure_releases_enumerators_and_is_deferred()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<int>().Equality(new ThrowingComparer());
        var options=builder.Build();
        foreach(var backend in new Func<QualityFaultRoot,QualityFaultRoot,IEnumerable<Change>>[]{
            (a,b)=>a.Compare(b,options).Changes,(a,b)=>ReflectionInspection.Compare(a,b,options).Changes})
        {
            var left=new Tracked(false);var right=new Tracked(false);
            var diff=backend(new(left),new(right));
            Assert.Equal(0,left.Opens);
            Assert.Equal("comparer failure",Assert.Throws<InvalidOperationException>(()=>diff.Any()).Message);
            Assert.Equal(1,left.Disposals);
            Assert.Equal(1,right.Disposals);
        }
    }

    [Fact]
    public void Interleaved_enumerators_do_not_share_disposal_state()
    {
        var left=new Tracked(false);
        var first=new QualityFaultRoot(left);
        var second=new QualityFaultRoot(new[]{9,8,7});
        var diff=first.Compare(second).Changes;
        using var a=diff.GetEnumerator();
        using var b=diff.GetEnumerator();
        Assert.True(a.MoveNext());
        Assert.True(b.MoveNext());
        Assert.Equal(a.Current,b.Current);
        a.Dispose();
        Assert.Equal(1,left.Disposals);
        Assert.True(b.MoveNext());
        Assert.IsType<Modified>(b.Current);
        b.Dispose();
        Assert.Equal(2,left.Disposals);
    }

}
