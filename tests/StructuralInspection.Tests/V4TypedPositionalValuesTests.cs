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
        // Distinct bound plans force the generic alignment while retaining
        // identical domain semantics; a captured source now also uses typed rows.
        var builder=InspectionOptions.CreateBuilder();
        builder.For<TypedPositionalRow>().Member(x=>x.A).Include();
        var leftInput=new TypedPositionalRoot(new NonIndexable<TypedPositionalRow?>(left));
        var rightInput=new TypedPositionalRoot(new NonIndexable<TypedPositionalRow?>(right));
        var expected=reflection
            ? ReflectionInspection.Inspect(leftInput).Compare(ReflectionInspection.Inspect(rightInput,builder.Build()))
            : leftInput.Inspect().Compare(rightInput.Inspect(builder.Build()));
        var actual=Compare(new(left),new(right),reflection);
        Assert.Equal(expected.Changes.ToArray(),actual.Changes.ToArray());
        Assert.Equal(expected.Before,actual.Before);
        Assert.Equal(expected.After,actual.After);
        Assert.Equal(expected.Changes.Select(x=>x.Path),actual.Changes.Select(x=>x.Path));
        Assert.Equal(4,actual.Changes.Count());
    }
}

[GenerateInspection]
public sealed record TypedKeyedRoot(IReadOnlyCollection<TypedKeyedRow> Rows);

public sealed class TypedKeyedRow(string id,int area)
{
    private int keyReads,areaReads;
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref keyReads); return id; } }
    public int Area { get { Interlocked.Increment(ref areaReads); return area; } }
    public int KeyReads()=>keyReads;
    public int AreaReads()=>areaReads;
}

public sealed class V4TypedKeyedValuesTests
{
    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public void Keyed_comparison_shares_direct_key_getters_and_preserves_order_and_payload(bool reflection,bool configured)
    {
        TypedKeyedRow[] left=[new("a",1),new("b",2),new("c",3)];
        TypedKeyedRow[] right=[new(configured?"B":"b",20),new("a",1),new("d",4)];
        InspectionOptions? options=null;
        if(configured)
        {
            var builder=InspectionOptions.CreateBuilder();
            builder.For<TypedKeyedRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase);
            options=builder.Build();
        }
        var before=new TypedKeyedRoot(left);
        var after=new TypedKeyedRoot(right);
        var comparison=reflection?ReflectionInspection.Compare(before,after,options):
            configured?before.Compare(after,options!):before.Compare(after);
        Assert.Equal(0,left.Concat(right).Sum(x=>x.KeyReads()));
        var changes=comparison.Changes.ToArray();
        Assert.Single(changes.OfType<Change.Removed>());
        Assert.Single(changes.OfType<Change.Added>());
        Assert.Single(changes.OfType<Change.Reordered>());
        var area=Assert.Single(changes.OfType<Change.Modified>(),c=>c.Path.LastSegment is PathSegment.Member {Id:"Area"});
        Assert.Equal(configured?"B":"b",Assert.IsType<PathSegment.Key>(area.Path.ElementAt(1)).Value);
        Assert.True(comparison.Before.TryGetNode(area.Path,out var old));
        Assert.True(comparison.After.TryGetNode(area.Path,out var current));
        Assert.Same(area.Before,old);
        Assert.Same(area.After,current);
        var projection=comparison.Project(changesOnly:false);
        foreach(var change in changes)
            Assert.Contains(projection.Changes,x=>ReferenceEquals(x.Change,change));
        _=comparison.Before.EnumerateNodes().ToArray();
        _=comparison.After.EnumerateNodes().ToArray();
        Assert.All(left.Concat(right),row=>
        {
            Assert.Equal(1,row.KeyReads());
            Assert.Equal(1,row.AreaReads());
        });
    }
}

[GenerateInspection]
public sealed record TypedScalarRoot(IReadOnlyCollection<int> Values);

public sealed class V4TypedScalarSequenceTests
{
    private sealed class Tracked(int[] values):IReadOnlyList<int>
    {
        private readonly int[] reads=new int[values.Length];
        public int Count=>values.Length;
        public int this[int index]
        {
            get { Interlocked.Increment(ref reads[index]); return values[index]; }
        }
        internal int Reads(int index)=>reads[index];
        public IEnumerator<int> GetEnumerator()=>throw new InvalidOperationException("Indexed source must not be enumerated.");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    private sealed class ModuloComparer : IEqualityComparer<int>
    {
        internal int Calls;
        public bool Equals(int x,int y){Interlocked.Increment(ref Calls);return x%10==y%10;}
        public int GetHashCode(int x)=>x%10;
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public void Scalar_comparison_caches_indexed_values_and_reuses_changed_nodes(bool reflection,bool configured)
    {
        var left=new Tracked([1,2,3]);
        var right=new Tracked([4,12,5]);
        var b=new TypedScalarRoot(left);
        var a=new TypedScalarRoot(right);
        var builder=InspectionOptions.CreateBuilder();
        if(configured)builder.For<int>().Equality(new ModuloComparer());
        var options=builder.Build();
        var comparison=reflection?ReflectionInspection.Compare(b,a,options):b.Compare(a,options);
        Assert.True(comparison.HasChanges);
        Assert.Equal(1,left.Reads(0));
        Assert.Equal(0,left.Reads(1));
        Assert.Equal(0,right.Reads(2));
        var first=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.True(comparison.Before.TryGetNode(first.Path,out var old));
        Assert.True(comparison.After.TryGetNode(first.Path,out var current));
        Assert.Same(first.Before,old);
        Assert.Same(first.After,current);
        var changes=comparison.Changes.ToArray();
        Assert.Equal(configured?2:3,changes.Length);
        var projection=comparison.Project(changesOnly:false);
        foreach(var change in changes)
            Assert.Contains(projection.Changes,x=>ReferenceEquals(x.Change,change));
        for(int i=0;i<3;i++)
        {
            Assert.Equal(1,left.Reads(i));
            Assert.Equal(1,right.Reads(i));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Immutable_array_blocks_preserve_sparse_and_length_changes(bool reflection)
    {
        var left=Enumerable.Range(0,1030).ToArray();
        var right=left.Take(1028).ToArray();
        right[255]=-1;right[256]=-2;right[1027]=-3;
        var b=new TypedScalarRoot(left);
        var a=new TypedScalarRoot(right);
        var comparison=reflection?ReflectionInspection.Compare(b,a):b.Compare(a);
        Assert.True(comparison.HasChanges);
        var changes=comparison.Changes.ToArray();
        Assert.Equal(new[]{255,256,1027,1028,1029},changes.Select(x=>Assert.IsType<PathSegment.Index>(x.Path.LastSegment).Position));
        Assert.Equal(3,changes.OfType<Change.Modified>().Count());
        Assert.Equal(2,changes.OfType<Change.Removed>().Count());
        Parallel.For(0,16,_=>Assert.True(changes.Zip(comparison.Changes).All(x=>ReferenceEquals(x.First,x.Second))));
        foreach(var change in changes.OfType<Change.Modified>())
        {
            Assert.True(comparison.Before.TryGetNode(change.Path,out var old));
            Assert.True(comparison.After.TryGetNode(change.Path,out var current));
            Assert.Same(change.Before,old);Assert.Same(change.After,current);
        }
        var projection=comparison.Project(changesOnly:false);
        foreach(var change in changes)Assert.Contains(projection.Changes,x=>ReferenceEquals(x.Change,change));
        var equal=new TypedScalarRoot((int[])left.Clone());
        var noChanges=reflection?ReflectionInspection.Compare(b,equal):b.Compare(equal);
        Assert.False(noChanges.HasChanges);Assert.Empty(noChanges.Changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Array_custom_equality_is_not_bypassed(bool reflection)
    {
        var comparer=new ModuloComparer();
        var builder=InspectionOptions.CreateBuilder();
        builder.For<int>().Equality(comparer);
        var options=builder.Build();
        var b=new TypedScalarRoot(new[]{1,2,3});
        var a=new TypedScalarRoot(new[]{11,12,4});
        var comparison=reflection?ReflectionInspection.Compare(b,a,options):b.Compare(a,options);
        Assert.True(comparison.HasChanges);
        Assert.Single(comparison.Changes);
        Assert.Equal(3,comparer.Calls);
        _=comparison.Project(changesOnly:false).Changes;
        Assert.Equal(3,comparer.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Floating_point_array_equality_is_not_bitwise(bool reflection)
    {
        var left=new double[600];
        var right=new double[600];
        left[0]=-0d;
        left[300]=double.NaN;
        right[300]=BitConverter.Int64BitsToDouble(unchecked((long)0x7ff8000000000001UL));
        right[599]=double.PositiveInfinity;
        var b=new TypedDoubleRoot(left);
        var a=new TypedDoubleRoot(right);
        var comparison=reflection?ReflectionInspection.Compare(b,a):b.Compare(a);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(599,Assert.IsType<PathSegment.Index>(change.Path.LastSegment).Position);
        Assert.Equal(0d,Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(double.PositiveInfinity,Assert.IsType<InspectionNode.Scalar>(change.After).Value);
    }

}



public sealed class V4DeferredChangeListTests
{
    [Fact]
    public void Concurrent_slots_cache_null_events_and_failures_once()
    {
        var calls=new int[130];
        var failure=new InvalidOperationException("cached failure");
        var cache=new DeferredChangeList(calls.Length,i=>
        {
            Interlocked.Increment(ref calls[i]);
            if(i==64)throw failure;
            if(i%2==0)return null;
            var segment=new PathSegment.Index(i);
            return new Change.Modified(InspectionPath.Root.Append(segment),
                InspectionNode.Scalar.Create(segment,i),InspectionNode.Scalar.Create(segment,-i));
        });
        Parallel.For(0,16,_=>
        {
            for(int i=0;i<calls.Length;i++)
            {
                if(i==64)Assert.Same(failure,Assert.Throws<InvalidOperationException>(()=>cache[i]));
                else if(i%2==0)Assert.Null(cache[i]);
                else Assert.Same(cache[i],cache[i]);
            }
        });
        Assert.All(calls,n=>Assert.Equal(1,n));
        Assert.False(cache.HoldsFactory);
    }

    [Fact]
    public void Partial_access_does_not_evaluate_the_rest_of_a_page()
    {
        var calls=new int[128];
        var cache=new DeferredChangeList(calls.Length,i=>
        {
            calls[i]++;
            return null;
        });
        Assert.Null(cache[65]);
        Assert.Null(cache[65]);
        Assert.Equal(1,calls.Sum());
        Assert.True(cache.HoldsFactory);
    }
}

[GenerateInspection]
public sealed record TypedDoubleRoot(IReadOnlyList<double> Values);
