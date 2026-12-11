using System.Collections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record TypedPositionalRoot(IReadOnlyCollection<TypedPositionalRow?> Rows);

public sealed class TypedPositionalRow(int a, double b)
{
    private int aReads, bReads;
    public int A { get { Interlocked.Increment(ref aReads); return a; } }
    public double B { get { Interlocked.Increment(ref bReads); return b; } }
    public int AReads()=>aReads;
    public int BReads()=>bReads;
}

public sealed class V4TypedPositionalValuesTests
{
    private sealed class NonIndexable<T>(T[] items):IReadOnlyCollection<T>
    {
        public int Count=>items.Length;
        public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)items).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    private sealed class Counter : IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x,int y){Interlocked.Increment(ref Calls);return x==y;}
        public int GetHashCode(int value)=>value;
    }

    private static Comparison Compare(TypedPositionalRoot before,TypedPositionalRoot after,bool reflection,InspectionOptions? options=null)
        => reflection ? ReflectionInspection.Compare(before,after,options) :
            options is null ? before.Compare(after) : before.Compare(after,options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Typed_positional_comparison_and_projection_share_values_and_events(bool reflection)
    {
        TypedPositionalRow[] left=[new(1,2),new(3,4),new(5,6)];
        TypedPositionalRow[] right=[new(2,2),new(3,4),new(5,7)];
        var comparer=new Counter();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<int>().Equality(comparer);
        var comparison=Compare(new(left),new(right),reflection,builder.Build());
        Assert.Equal(0,left.Sum(x=>x.AReads()+x.BReads()));
        Assert.True(comparison.HasChanges);
        Assert.Equal(1,comparer.Calls);
        Assert.Equal(1,left[0].AReads());
        Assert.Equal(0,left.Sum(x=>x.BReads()));
        Assert.Equal(0,left[1].AReads());
        var first=Assert.IsType<Change.Modified>(comparison.Changes.First());
        var rows=Assert.IsType<InspectionNode.Group>(Assert.Single(Assert.IsType<InspectionNode.Group>(comparison.Before).Children));
        Assert.NotNull(rows.TypedRows);
        Assert.True(comparison.Before.TryGetNode(first.Path,out var leftNode));
        Assert.True(comparison.After.TryGetNode(first.Path,out var rightNode));
        Assert.Same(first.Before,leftNode);
        Assert.Same(first.After,rightNode);
        Parallel.For(0,16,_=>
        {
            var events=comparison.Changes.ToArray();
            Assert.Equal(2,events.Length);
            Assert.Same(first,events[0]);
        });
        Assert.Equal(3,comparer.Calls);
        var projection=comparison.Project(changesOnly:false);
        foreach(var change in comparison.Changes)
            Assert.Contains(projection.Changes,x=>ReferenceEquals(x.Change,change));
        Assert.Equal(3,comparer.Calls);
        Assert.All(left.Concat(right),row=>
        {
            Assert.Equal(1,row.AReads());
            Assert.Equal(1,row.BReads());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Typed_rows_preserve_general_path_semantics_for_null_length_and_mixed_values(bool reflection)
    {
        TypedPositionalRow?[] left=[new(1,double.NaN),null,new(3,4),new(5,6)];
        TypedPositionalRow?[] right=[new(1,double.NaN),new(1,2),null,new(5,7),new(8,9)];
        var expected=Compare(new(new NonIndexable<TypedPositionalRow?>(left)),
            new(new NonIndexable<TypedPositionalRow?>(right)),reflection);
        var actual=Compare(new(left),new(right),reflection);
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
        Assert.Equal(expected.Changes.Select(x=>x.Path),actual.Changes.Select(x=>x.Path));
        Assert.Equal(4,actual.Changes.Count());
    }
}
