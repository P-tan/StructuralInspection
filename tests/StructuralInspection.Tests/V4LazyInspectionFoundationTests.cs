using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record LazyFoundationRoot(IReadOnlyList<LazyFoundationRow> Rows,
    IReadOnlyDictionary<string,LazyFoundationRow> Map, IReadOnlySet<string?> Set,
    IReadOnlyList<double> Signal, LazyFoundationRow? Optional);

public sealed class LazyFoundationRow(string id, int area)
{
    [InspectionKey]
    public string Id => id;
    public int Area { get { Interlocked.Increment(ref LazyFoundationCounts.Reads); return area; } }
}

[GenerateInspection]
public sealed class LazyFoundationCycle
{
    public LazyFoundationCycle? Left { get; set; }
    public LazyFoundationCycle? Right { get; set; }
}

internal static class LazyFoundationCounts
{
    internal static int Reads;
}

public sealed class V4LazyInspectionFoundationTests
{
    private static GeneratedSchema<T> Schema<T>()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null));
    }

    private static InspectionNode InspectDeferred<T>(T input, bool reflection, InspectionConfiguration? options=null)
        => reflection ? ReflectionInspection.Inspect(input,options) : Schema<T>().Inspect(input,options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bound_plan_shares_lazy_nodes_and_preserves_materialized_values(bool reflection)
    {
        var input=new LazyFoundationRoot([new("a",1),new("b",2)],
            new Dictionary<string,LazyFoundationRow>(StringComparer.OrdinalIgnoreCase){["M"]=new("m",3)},
            new HashSet<string?>(StringComparer.OrdinalIgnoreCase){null,"A"}, [1,2,3], new("o",4));
        var expected=input.Inspect();
        _=expected.EnumerateNodes().ToArray();
        LazyFoundationCounts.Reads=0;
        var actual=InspectDeferred(input,reflection);
        Assert.Equal(0,LazyFoundationCounts.Reads);
        var path=InspectionPath.Root.Append(new PathSegment.Member("Rows"))
            .Append(PathSegment.Key.Create("b")).Append(new PathSegment.Member("Area"));
        Assert.True(actual.TryGetNode(path,out var area));
        Assert.Equal(2,Assert.IsType<InspectionNode.Scalar>(area).Value);
        Assert.Equal(1,LazyFoundationCounts.Reads);
        Parallel.For(0,128,_=>
        {
            Assert.True(actual.TryGetNode(path,out var again));
            Assert.Same(area,again);
        });
        Assert.Equal(1,LazyFoundationCounts.Reads);
        Assert.Equal(expected,actual);
        Assert.Equal(expected.GetHashCode(),actual.GetHashCode());
        Assert.Equal(4,LazyFoundationCounts.Reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Path_local_cycle_failure_is_cached_and_shared_children_are_valid(bool reflection)
    {
        var cyclic=new LazyFoundationCycle();
        cyclic.Left=cyclic;
        var root=Assert.IsType<InspectionNode.Group>(InspectDeferred(cyclic,reflection));
        var error=Assert.Throws<InvalidOperationException>(()=>root.Children[0]);
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>root.Children[0]));
        var shared=new LazyFoundationCycle();
        var valid=new LazyFoundationCycle { Left=shared, Right=shared };
        Assert.Equal(valid.Inspect(),InspectDeferred(valid,reflection));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deferred_depth_limit_is_path_local_and_failure_is_cached(bool reflection)
    {
        var root = new LazyFoundationCycle();
        var tail = root;
        for (int i = 1; i <= 256; i++) tail = tail.Left = new LazyFoundationCycle();
        root.Right = tail;
        var tree = Assert.IsType<InspectionNode.Group>(InspectDeferred(root, reflection));
        var current = tree;
        for (int i = 1; i < 256; i++)
            current = Assert.IsType<InspectionNode.Group>(current.Children[0]);
        var error = Assert.Throws<InvalidOperationException>(() => current.Children[0]);
        Assert.Equal("Inspection depth limit exceeded.", error.Message);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => current.Children[0]));
        Assert.IsType<InspectionNode.Group>(tree.Children[1]);
    }

    [Fact]
    public void Slots_cache_null_and_failure_and_release_the_factory()
    {
        int calls=0;
        var list=new DeferredInspectionList<string?>(2,i=>
        {
            calls++;
            return i==0 ? null : throw new InvalidOperationException("fixture");
        });
        Assert.True(list.HoldsFactory);
        Assert.Null(list[0]);
        Assert.Null(list[0]);
        var error=Assert.Throws<InvalidOperationException>(()=>list[1]);
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>list[1]));
        Assert.Equal(2,calls);
        Assert.False(list.HoldsFactory);
    }
}
