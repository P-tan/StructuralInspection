using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

// Executable feasibility probes, not final runtime APIs.
public sealed class V2AccessorLifetimeSpikeTests
{
    private readonly struct Sample(int value)
    {
        public int Value { get; } = value;
        public readonly int Field = value + 1;
    }

    private delegate TValue StructGetter<T, TValue>(ref T receiver) where T : struct;

    [Fact]
    public void Reflection_struct_getter_can_use_a_typed_byref_delegate()
    {
        var property = typeof(Sample).GetProperty(nameof(Sample.Value))!;
        var getter = property.GetMethod!.CreateDelegate<StructGetter<Sample, int>>();
        var value = new Sample(17);
        Assert.Equal(17, getter(ref value));
        Assert.Equal(17, (int)property.GetValue(value)!);
        var field = typeof(Sample).GetField(nameof(Sample.Field))!;
        Assert.Equal(18, (int)field.GetValue(value)!);
    }

    private sealed record Metadata(Type Type, PropertyInfo[] Properties);
    private static readonly ConditionalWeakTable<Type, Metadata> Cache = new();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Context, WeakReference Type) LoadAndUnload()
    {
        var context = new AssemblyLoadContext("v2-metadata-probe", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(typeof(InspectionNode.Scalar).Assembly.Location);
        var type = assembly.GetType(typeof(InspectionNode.Scalar).FullName!, throwOnError: true)!;
        var metadata = Cache.GetValue(type, t => new Metadata(t, t.GetProperties()));
        Assert.Same(type, metadata.Type);
        Assert.NotEmpty(metadata.Properties);
        var references = (new WeakReference(context), new WeakReference(type));
        context.Unload();
        return references;
    }

    [Fact]
    public void Weak_type_cache_does_not_root_collectible_load_context()
    {
        var (context, type) = LoadAndUnload();
        // Bounded full collections, no sleeps or elapsed-time assertions.
        for (int i = 0; i < 20 && (context.IsAlive || type.IsAlive); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.False(context.IsAlive);
        Assert.False(type.IsAlive);
    }

    private sealed class Node
    {
        public Node? Left { get; set; }
        public Node? Right { get; set; }
    }

    private static int Visit(Node? node, int maxDepth)
    {
        var active = new HashSet<Node>(ReferenceEqualityComparer.Instance);
        return Walk(node, 0);
        int Walk(Node? current, int depth)
        {
            if (current is null) return 0;
            if (depth >= maxDepth)
                throw new InvalidOperationException("Depth limit.");
            if (!active.Add(current))
                throw new InvalidOperationException("Active-path cycle.");
            try
            {
                return 1 + Walk(current.Left, depth + 1) + Walk(current.Right, depth + 1);
            }
            finally
            {
                active.Remove(current);
            }
        }
    }

    [Fact]
    public void Active_path_guard_distinguishes_shared_subtrees_from_cycles()
    {
        var child = new Node();
        var root = new Node { Left = child, Right = child };
        Assert.Equal(3, Visit(root, 2));
        child.Left = root;
        Assert.Equal("Active-path cycle.", Assert.Throws<InvalidOperationException>(() => Visit(root, 8)).Message);
    }

    [Fact]
    public void Depth_limit_is_independent_of_cycle_detection()
    {
        var root = new Node { Left = new Node { Left = new Node() } };
        Assert.Equal(3, Visit(root, 3));
        Assert.Equal("Depth limit.", Assert.Throws<InvalidOperationException>(() => Visit(root, 2)).Message);
    }
}
