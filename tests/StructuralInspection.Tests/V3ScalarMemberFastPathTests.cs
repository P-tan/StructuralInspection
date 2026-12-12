using Xunit;
using Node=StructuralInspection.InspectionNode;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class ScalarMemberFastPathSample(int a,int b)
{
    private int reads;
    public int A { get { reads++;return a; } }
    public int B { get { reads++;return b; } }
    public int Reads()=>reads;
}

public sealed class V3ScalarMemberFastPathTests
{
    private sealed class CountingComparer:IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x,int y){Calls++;return x==y;}
        public int GetHashCode(int value)=>value;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scalar_member_short_circuit_is_lazy_and_reads_each_operand_once(bool reflection)
    {
        var before=new ScalarMemberFastPathSample(1,2);
        var after=new ScalarMemberFastPathSample(3,2);
        var comparer=new CountingComparer();
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<int>().Equality(comparer);
        var options=builder.Build();
        var comparison=reflection?ReflectionInspection.CompareStructure(before,after,options):before.CompareStructure(after,options);
        var diff=comparison.Changes;
        Assert.Equal(0,before.Reads());
        Assert.Equal(0,after.Reads());
        Assert.Equal(0,comparer.Calls);
        Assert.True(comparison.HasChanges);
        Assert.Equal(1,before.Reads());
        Assert.Equal(1,after.Reads());
        Assert.Equal(1,comparer.Calls);
        var change=Assert.IsType<Change.Modified>(Assert.Single(diff));
        Assert.Equal(2,before.Reads());
        Assert.Equal(2,after.Reads());
        Assert.Equal(2,comparer.Calls);
        Assert.Same(change, diff.First());
        Assert.True(comparison.Before.TryGetNode(change.Path,out var oldNode));
        Assert.True(comparison.After.TryGetNode(change.Path,out var newNode));
        Assert.Same(change.Before,oldNode);
        Assert.Same(change.After,newNode);
        Assert.Equal("A",Assert.IsType<PathSegment.Member>(change.Path.LastSegment).Id);
        Assert.Equal(1,Assert.IsType<Node.Scalar>(change.Before).Value);
        Assert.Equal(3,Assert.IsType<Node.Scalar>(change.After).Value);
        Assert.Equal(change,Assert.Single(before.Inspect(options).CompareStructure(after.Inspect(options)).Changes));
        Assert.Equal(change,Assert.Single(ReflectionInspection.CompareStructure(before,after,options).Changes));
    }
}
