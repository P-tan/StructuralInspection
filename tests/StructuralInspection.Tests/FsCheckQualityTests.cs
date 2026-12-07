using FsCheck.Xunit;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class FsCheckQualityTests
{
    private static readonly InspectionOptions Options=CreateOptions();
    private static InspectionOptions CreateOptions()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<ConformanceItem>().Key(x=>x.Id);
        builder.For<LazySample>().Member(x=>x.Values).DisplayName("values");
        return builder.Build();
    }

    private static ConformanceItem[] Rows(int[] values)
        => values.Select(x=>new ConformanceItem(x & 15,x)).DistinctBy(x=>x.Id).ToArray();

    // Shrinking works on the actual array of input values, not a random seed.
    // Deduplication preserves the valid-key precondition during shrinking.
    [Property(MaxTest=100,EndSize=32,Replay="123,457")]
    public void Keyed_diff_matches_independent_oracle(int[] before,int[] after)
    {
        var a=Rows(before);var b=Rows(after);
        var expected=V2ConformanceAuditTests.Oracle(a,b);
        var left=new ConformanceRoot(a);var right=new ConformanceRoot(b);
        var lt=left.Inspect(Options);var rt=right.Inspect(Options);
        Assert.Equal(expected,left.Diff(right).ToArray());
        Assert.Equal(expected,left.Diff(right,Options).ToArray());
        Assert.Equal(expected,ReflectionInspection.Diff(left,right,Options).ToArray());
        Assert.Equal(expected,lt.Diff(rt).ToArray());
        Assert.Equal(expected.Length==0,lt.Equals(rt));
        if(lt.Equals(rt))Assert.Equal(lt.GetHashCode(),rt.GetHashCode());
    }

    [Property(MaxTest=100,EndSize=32,Replay="987,653")]
    public void Positional_diff_matches_independent_index_model(int[] before,int[] after)
    {
        var path=ValueStack<PathSegment>.Empty.Push(new Member("Values"));
        var changes=new List<Change>();
        int common=Math.Min(before.Length,after.Length);
        for(int i=0;i<common;i++)
            if(before[i]!=after[i])
                changes.Add(new Modified(path.Push(new Index(i)),Scalar.Create(before[i]),Scalar.Create(after[i])));
        for(int i=common;i<before.Length;i++)
            changes.Add(new Removed(path.Push(new Index(i)),Scalar.Create(before[i]),i));
        for(int i=common;i<after.Length;i++)
            changes.Add(new Added(path.Push(new Index(i)),Scalar.Create(after[i]),i));
        var expected=changes.ToArray();
        var left=new LazySample(before);var right=new LazySample(after);
        var lt=left.Inspect(Options);var rt=right.Inspect(Options);
        Assert.Equal(expected,left.Diff(right).ToArray());
        Assert.Equal(expected,left.Diff(right,Options).ToArray());
        Assert.Equal(expected,ReflectionInspection.Diff(left,right,Options).ToArray());
        Assert.Equal(expected,lt.Diff(rt).ToArray());
        Assert.Equal(expected.Length==0,lt.Equals(rt));
    }
}
