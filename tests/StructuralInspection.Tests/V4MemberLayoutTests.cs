using Xunit;
using Scalar = StructuralInspection.InspectionNode.Scalar;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("member-layout"), GenerateInspection]
public sealed partial class MemberLayoutSample(int first, int last, bool fail = false)
{
    private int reads;
    public int Z => last;
    public int Guard
    {
        get
        {
            reads++;
            return fail ? throw new InvalidOperationException("Guard") : 0;
        }
    }
    public int B => 2;
    public int C => 3;
    public int D => 4;
    public int E => 5;
    public int F => 6;
    public int G => 7;
    public int H => 8;
    [InspectionId("A")] public int Renamed => first;
    public int GuardReads() => reads;
}

public sealed class V4MemberLayoutTests
{
    private static InspectionPath Path(string id) => InspectionPath.Root.Append(new PathSegment.Member(id));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selecting_every_member_shares_only_layout_and_keeps_nested_restrictions(bool reflection)
    {
        var input = new MemberLayoutSample(1, 2, fail: true);
        var source = Assert.IsType<InspectionNode.Group>(
            reflection ? ReflectionInspection.Inspect(input) : input.Inspect());
        int calls = 0;
        var slots = Enumerable.Range(0, source.Children.Count).ToArray();
        var selected = source.SelectMembers(slots, i =>
        {
            calls++;
            return Scalar.Create(source.MemberIdentity(i), 42);
        });
        Assert.NotNull(source.Layout);
        Assert.Same(source.Layout, selected.Layout);
        Assert.Equal(0, calls);
        Assert.True(selected.TryGetNode(Path("Guard"), out var result));
        Assert.Equal(42, Assert.IsType<Scalar>(result).Value);
        Assert.Equal(1, calls);
        Assert.Equal(0, input.GuardReads());
        slots[^1] = slots[0];
        Assert.Throws<ArgumentException>(() => source.SelectMembers(slots, i => source.Children[i]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lookup_and_alignment_share_a_failure_only_within_one_snapshot(bool reflection)
    {
        Comparison CompareStructure(MemberLayoutSample left, MemberLayoutSample right) =>
            reflection ? ReflectionInspection.CompareStructure(left, right) : left.CompareStructure(right);

        var failing = new MemberLayoutSample(1, 2, fail: true);
        var comparison = CompareStructure(failing, new(3, 4));
        Assert.False(comparison.Before.TryGetNode(Path("Renamed"), out _));
        Assert.False(comparison.Before.TryGetNode(Path("a"), out _));
        Assert.True(comparison.Before.TryGetNode(Path("A"), out var first));
        Assert.Same(first, Assert.IsType<Change.Modified>(comparison.Changes.First()).Before);
        Assert.Equal(0, failing.GuardReads());
        var error = Assert.Throws<InvalidOperationException>(() => comparison.Before.TryGetNode(Path("Guard"), out _));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => comparison.Changes.ToArray()));
        Assert.Equal(1, failing.GuardReads());

        var next = CompareStructure(new(5, 6), new(5, 7));
        var change = Assert.IsType<Change.Modified>(Assert.Single(next.Changes));
        Assert.Equal(Path("Z"), change.Path);
        Assert.Equal(6, Assert.IsType<Scalar>(change.Before).Value);
        Assert.Equal(7, Assert.IsType<Scalar>(change.After).Value);
        Assert.True(comparison.Before.TryGetNode(Path("Z"), out var original));
        Assert.Equal(2, Assert.IsType<Scalar>(original).Value);
    }

    [Fact]
    public void Different_member_orders_and_omissions_align_by_ordinal_id()
    {
        var original = new MemberLayoutSample(10, 20);
        Assert.Empty(original.Inspect().CompareStructure(ReflectionInspection.Inspect(original)).Changes);

        var left = InspectionConfiguration.CreateBuilder();
        left.For<MemberLayoutSample>().Member(x => x.B).Ignore();
        var right = InspectionConfiguration.CreateBuilder();
        right.For<MemberLayoutSample>().Member(x => x.C).Ignore();
        var before = original.Inspect(left.Build());
        var after = ReflectionInspection.Inspect(new MemberLayoutSample(11, 21), right.Build());

        var changes = before.CompareStructure(after).Changes.ToArray();
        Assert.Equal(new[] { Path("A"), Path("B"), Path("C"), Path("Z") }, changes.Select(c => c.Path));
        Assert.Equal(11, Assert.IsType<Scalar>(Assert.IsType<Change.Modified>(changes[0]).After).Value);
        Assert.Equal(2, Assert.IsType<Scalar>(Assert.IsType<Change.Added>(changes[1]).After).Value);
        Assert.Equal(3, Assert.IsType<Scalar>(Assert.IsType<Change.Removed>(changes[2]).Before).Value);
        Assert.Equal(20, Assert.IsType<Scalar>(Assert.IsType<Change.Modified>(changes[3]).Before).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prepared_subset_preserves_read_order_and_uses_only_selected_members(bool reflection)
    {
        var catalog = reflection ? ReflectionInspection.CreateFieldCatalog<MemberLayoutSample>(new("member-layout"))
            : MemberLayoutSample.CreateFieldCatalog();
        string[] ids = ["H", "Z", "D", "A", "F", "B", "G", "E", "C"];
        var selected = catalog.Prepare(ids.Select(id =>
            new FieldSelection(new(catalog.Id, new("auto:m:" + id)))).ToArray());

        foreach (var seed in new[] { 10, 20 })
        {
            var before = new MemberLayoutSample(seed, seed + 1, fail: true);
            var after = new MemberLayoutSample(seed + 2, seed + 3, fail: true);
            var read = selected.Read(before).ToArray();
            Assert.Equal(ids.Select(Path), read.Select(value => value.Path));
            Assert.Equal(new object?[] { 8, seed + 1, 4, seed, 6, 2, 7, 5, 3 },
                read.Select(value => Assert.IsType<FieldValue.Present>(value).Scalar.Value));
            var comparison = selected.CompareStructure(before, after);
            Assert.False(comparison.Before.TryGetNode(Path("Guard"), out _));
            Assert.Equal(new[] { Path("A"), Path("Z") }, comparison.Changes.Select(c => c.Path));
            Assert.True(comparison.After.TryGetNode(Path("Z"), out var last));
            Assert.Equal(seed + 3, Assert.IsType<Scalar>(last).Value);
            Assert.Equal(0, before.GuardReads() + after.GuardReads());
        }
    }
}
