using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class GenericLazyProbeRoot
{
    public required IReadOnlyList<GenericLazyProbeRow> Rows { get; init; }
    public required IReadOnlyDictionary<string,GenericLazyProbeRow> Map { get; init; }
    public required IReadOnlySet<string?> Set { get; init; }
    public required IReadOnlyList<double> Signal { get; init; }
    public required GenericLazyProbeRow? Optional { get; init; }
    public int Z { get { Interlocked.Increment(ref GenericLazyProbeCounter.Z);return 42; } }
}

public sealed class GenericLazyProbeRow(string id,double area)
{
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref GenericLazyProbeCounter.Keys); return id; } }
    public double Area { get { Interlocked.Increment(ref GenericLazyProbeCounter.Area);return area; } }
}

[GenerateInspection]
public sealed class GenericLazyCycleProbe
{
    public GenericLazyCycleProbe? Next { get; set; }
}

internal static class GenericLazyProbeCounter
{
    internal static int Area,Z,Keys;
    internal static void Reset(){ Area=0;Z=0;Keys=0; }
}

public sealed class V4SchemaDrivenLazyProbeTests
{
    private static GeneratedSchema<T> Schema<T>()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null));
    }

    private static GenericLazyProbeRoot Root(bool changed)
        =>new()
        {
            Rows=changed?[new("b",20),new("a",1),new("D",4)]:[new("A",1),new("B",2),new("C",3)],
            Map=new Dictionary<string,GenericLazyProbeRow>(StringComparer.OrdinalIgnoreCase)
                { [changed?"map":"MAP"]=new("M",changed?10:1) },
            Set=new HashSet<string?>(StringComparer.OrdinalIgnoreCase) {null,changed?"other":"original"},
            Signal=changed?[1,3,4]:[1,2],
            Optional=changed?new("O",1):null
        };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_schema_lazily_inspects_nested_shapes_and_preserves_eager_semantics(bool reflection)
    {
        var before=Root(false);
        var after=Root(true);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GenericLazyProbeRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var options=builder.Build();
        var expected=before.Compare(after,options);
        GenericLazyProbeCounter.Reset();
        var schema=Schema<GenericLazyProbeRoot>();
        var left=reflection?ReflectionInspection.InspectDeferredForProbe(before,options):schema.InspectDeferredForProbe(before,options);
        var right=reflection?ReflectionInspection.InspectDeferredForProbe(after,options):schema.InspectDeferredForProbe(after,options);
        Assert.Equal(0,GenericLazyProbeCounter.Area+GenericLazyProbeCounter.Z);
        var comparison=SnapshotComparison.CompareDeferredForProbe(left,right);
        var first=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Equal("Map",Assert.IsType<PathSegment.Member>(first.Path.First()).Id);
        Assert.Equal(2,GenericLazyProbeCounter.Area);
        Assert.Equal(0,GenericLazyProbeCounter.Z);
        Assert.Same(first,comparison.Changes.First());
        Assert.Equal(expected.Changes.ToArray(),comparison.Changes.ToArray());
        Assert.Equal(expected.Before,left);
        Assert.Equal(expected.After,right);
        Assert.Equal(expected.Before.GetHashCode(),left.GetHashCode());
        Assert.Equal(expected.After.GetHashCode(),right.GetHashCode());
        int reads=GenericLazyProbeCounter.Area;
        Assert.Equal(expected.Changes,comparison.Materialize().Changes);
        _=comparison.Materialize().Project();
        Assert.Equal(reads,GenericLazyProbeCounter.Area);
        Assert.Equal(2,GenericLazyProbeCounter.Z);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Declared_or_configured_key_and_scalar_comparison_share_the_same_typed_value_cache(bool configured, bool reflection)
    {
        // Isolate key reads from map/optional payload expansion.
        GenericLazyProbeRoot KeyedRoot(bool changed) => new()
        {
            Rows = changed ? [new("b", 20), new("a", 1), new("D", 4)] : [new("A", 1), new("B", 2), new("C", 3)],
            Map = new Dictionary<string,GenericLazyProbeRow>(),
            Set = new HashSet<string?>(),
            Signal = [],
            Optional = null
        };
        var before = KeyedRoot(false);
        var after = KeyedRoot(true);
        var builder = InspectionOptions.CreateBuilder();
        if (configured) builder.For<GenericLazyProbeRow>().Key(x => x.Id, StringComparer.OrdinalIgnoreCase, "case");
        var options = builder.Build();
        var expected = before.Compare(after, options);
        GenericLazyProbeCounter.Reset();
        var schema = Schema<GenericLazyProbeRoot>();
        var actual = SnapshotComparison.CompareDeferredForProbe(
            reflection ? ReflectionInspection.InspectDeferredForProbe(before, options) : schema.InspectDeferredForProbe(before, options),
            reflection ? ReflectionInspection.InspectDeferredForProbe(after, options) : schema.InspectDeferredForProbe(after, options));

        var left = Assert.IsType<InspectionNode.Group>(actual.Before);
        var right = Assert.IsType<InspectionNode.Group>(actual.After);
        var oldRows = Assert.IsType<InspectionNode.Group>(left.Children.Single(n => ((PathSegment.Member)n.Segment).Id == "Rows"));
        var newRows = Assert.IsType<InspectionNode.Group>(right.Children.Single(n => ((PathSegment.Member)n.Segment).Id == "Rows"));
        Assert.NotNull(oldRows.IntegratedRowsForProbe);
        Assert.NotNull(newRows.IntegratedRowsForProbe);
        int reads = GenericLazyProbeCounter.Keys;
        // Selecting Rows may evaluate other root members to identify them,
        // but no payload getter on the keyed rows is needed for identity.
        Assert.Equal(6, reads);
        var all = actual.Changes.ToArray();
        int keysAfterComparison = GenericLazyProbeCounter.Keys;
        _ = actual.Materialize();
        _ = ProjectionEngine.ProjectDeferredForProbe(actual, false).Changes;
        Assert.Equal(keysAfterComparison, GenericLazyProbeCounter.Keys);
        Assert.Equal(expected.Changes.ToArray(), all);
        Assert.Equal(6, keysAfterComparison);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cycles_are_detected_when_the_path_is_evaluated_and_shared_dags_are_valid(bool reflection)
    {
        var cyclic=new GenericLazyCycleProbe();
        cyclic.Next=cyclic;
        var schema=Schema<GenericLazyCycleProbe>();
        var root=Assert.IsType<InspectionNode.Group>(reflection
            ? ReflectionInspection.InspectDeferredForProbe(cyclic) : schema.InspectDeferredForProbe(cyclic));
        Assert.Throws<InvalidOperationException>(()=>root.Children[0]);
        Assert.Throws<InvalidOperationException>(()=>root.Children[0]);
        var acyclic=new GenericLazyCycleProbe {Next=new()};
        Assert.Equal(acyclic.Inspect(),reflection
            ? ReflectionInspection.InspectDeferredForProbe(acyclic) : schema.InspectDeferredForProbe(acyclic));
    }
}
