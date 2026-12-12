using System.Collections.Immutable;
using StructuralInspection;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Key = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record Document(
    [property: InspectionId("threshold")] double Threshold,
    IReadOnlyList<Peak> Peaks,
    IReadOnlyDictionary<string, int> Settings,
    IReadOnlySet<int> Flags,
    IReadOnlyCollection<int> Points,
    int? Optional,
    [property: InspectionIgnore] string Transient);

public sealed class InspectionTests
{
    private static Document Sample => new(1, ImmutableList.Create(new Peak(1, 10), new Peak(2, 20), new Peak(3, 30)),
        ImmutableDictionary<string, int>.Empty.Add("a", 1),
        ImmutableHashSet.Create(1, 2), ImmutableArray.Create(1, 2), null, "ignore");

    [Fact]
    public void Inspect_preserves_types_and_member_ids()
    {
        var group = Assert.IsType<Group>(Sample.Inspect());
        Assert.Equal(GroupKind.Object, group.Kind);
        Assert.Equal(6, group.Children.Count);
        var threshold = group.Children.Single(x => x.Segment == new Member("threshold"));
        Assert.Equal(1d, Assert.IsType<Scalar>(threshold).Value);
        var peaks = Assert.IsType<Group>(group.Children.Single(x => x.Segment is Member m && m.Id == "Peaks"));
        Assert.Equal(Key.Create(2), peaks.Children[1].Segment);
    }

    [Fact]
    public void Equal_values_and_ignored_member_produce_no_diff()
    {
        var b = Sample;
        var a = Sample with { Transient = "other" };
        Assert.Empty(b.CompareStructure(a).Changes);
        Assert.Empty(b.CompareStructure(b).Changes);
    }

    [Fact]
    public void Keyed_changes_distinguish_add_remove_modify()
    {
        var b = Sample;
        var a = b with { Peaks = new[] { new Peak(1, 10), new Peak(2, 25), new Peak(4, 40) } };
        var c = b.CompareStructure(a).Changes;
        Assert.Equal(3, c.Count());
        var removed = Assert.Single(c.OfType<Removed>());
        Assert.Equal(Key.Create(3), removed.Path.LastSegment);
        Assert.Equal(2, removed.BeforeIndex);
        var added = Assert.Single(c.OfType<Added>());
        Assert.Equal(Key.Create(4), added.Path.LastSegment);
        var modified = Assert.Single(c.OfType<Modified>());
        Assert.Equal(Key.Create(2), modified.Path.ElementAt(1));
        Assert.Equal(20d, Assert.IsType<Scalar>(modified.Before).Value);
    }

    [Fact]
    public void Relative_reordering_and_insert_are_distinct()
    {
        var b = Sample;
        Assert.DoesNotContain(b.CompareStructure(b with { Peaks = new[] { new Peak(9, 9) }.Concat(b.Peaks).ToArray() }).Changes,
            x => x is Reordered);
        var changes = b.CompareStructure(b with { Peaks = new[] { b.Peaks[2], b.Peaks[0], b.Peaks[1] } }).Changes;
        Assert.IsType<Reordered>(Assert.Single(changes));
    }

    [Fact]
    public void Dictionary_set_position_and_nullable_are_supported()
    {
        var b = Sample;
        var a = b with { Settings = new Dictionary<string, int> { ["a"] = 3 }, Flags = new HashSet<int> { 2, 3 },
            Points = new[] { 1, 7, 8 }, Optional = 5 };
        var changes = b.CompareStructure(a).Changes;
        Assert.Equal(6, changes.Count());
        Assert.Contains(changes, x => x.Path.LastSegment == Key.Create("a") && x is Modified);
        Assert.Contains(changes, x => x.Path.LastSegment == new Index(1) && x is Modified);
        var optional = Assert.IsType<Modified>(changes.Single(x => x.Path.LastSegment is Member m && m.Id == "Optional"));
        Assert.Null(Assert.IsType<Scalar>(optional.Before).Value);
    }

    [Fact]
    public void Duplicate_keys_are_rejected()
    {
        var b = Sample with { Peaks = new[] { new Peak(1, 2), new Peak(1, 3) } };
        Assert.Throws<ArgumentException>(() => b.Inspect().EnumerateNodes().ToArray());
        Assert.Throws<ArgumentException>(() => Sample.CompareStructure(b).Changes.ToArray());
    }
}
