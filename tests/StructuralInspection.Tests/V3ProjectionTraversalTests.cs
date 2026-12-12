using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionTraversalTests
{
    private static Node Value(string id, int value = 1) =>
        Node.Scalar.Create(new Segment.Member(id), value);
    private static Node.Group Object(params Node[] nodes) =>
        new(Segment.Root.Instance, GroupKind.Object, [..nodes]);
    private static string Id(ProjectedNode? node) =>
        node?.Origin.Node.Segment is Segment.Member member ? member.Id : "-";

    // Independently enumerate all partial permutations over three identities.
    private static IEnumerable<string[]> Orders(string[] available)
    {
        yield return [];
        foreach (var id in available)
            foreach (var tail in Orders(available.Where(x => x != id).ToArray()))
                yield return [id, ..tail];
    }

    private static IEnumerable<string> Expected(string[] primary, string[] secondary)
    {
        foreach (var id in primary)
        {
            // Direct specification using a search of the next matching identity,
            // rather than the implementation's indexed pending-run algorithm.
            foreach (var (extra, index) in secondary.Select((x, i) => (x, i)))
                if (!primary.Contains(extra) &&
                    secondary.Skip(index + 1).FirstOrDefault(primary.Contains) == id)
                    yield return extra;
            yield return id;
        }
        foreach (var (extra, index) in secondary.Select((x, i) => (x, i)))
            if (!primary.Contains(extra) &&
                !secondary.Skip(index + 1).Any(primary.Contains))
                yield return extra;
    }

    [Fact]
    public void All_small_partial_permutations_preserve_priority_and_align_exactly_once()
    {
        var orders = Orders(["A", "B", "C"]).ToArray();
        foreach (var before in orders)
        foreach (var after in orders)
        {
            var b = Object(before.Select(x => Value(x)).ToArray());
            var a = Object(after.Select(x => Value(x, 2)).ToArray());
            var view = b.CompareStructure(a).Project(changesOnly: false);
            foreach (var order in new[] { ComparisonRowOrder.After, ComparisonRowOrder.Before })
            {
                var rows = view.EnumerateRows(order).ToArray();
                var root = rows[0];
                Assert.Equal(0, root.BeforeDepth);
                Assert.Equal(0, root.AfterDepth);
                Assert.Same(view.Before, root.Before);
                Assert.Same(view.After, root.After);
                var children = rows.Skip(1).ToArray();
                var primary = order == ComparisonRowOrder.After ? after : before;
                var secondary = order == ComparisonRowOrder.After ? before : after;
                Assert.Equal(Expected(primary, secondary), children.Select(r => Id(r.After ?? r.Before)));
                Assert.Equal(before.Order(), children.Where(r => r.Before is not null).Select(r => Id(r.Before)).Order());
                Assert.Equal(after.Order(), children.Where(r => r.After is not null).Select(r => Id(r.After)).Order());
                Assert.Equal(primary, children.Where(r => order == ComparisonRowOrder.After ? r.After is not null : r.Before is not null)
                    .Select(r => Id(order == ComparisonRowOrder.After ? r.After : r.Before)));
                foreach (var row in children)
                {
                    Assert.Equal(row.Before is null ? (int?)null : 1, row.BeforeDepth);
                    Assert.Equal(row.After is null ? (int?)null : 1, row.AfterDepth);
                    if (row.Before is { } left && row.After is { } right)
                        Assert.Same(left.Source, right.Source);
                    else Assert.NotNull(row.Before ?? row.After);
                }
            }
            Assert.Equal(view.EnumerateRows(ComparisonRowOrder.After).Select(x => (x.Before, x.After)),
                view.EnumerateRows().Select(x => (x.Before, x.After)));
        }
    }

    [Fact]
    public void Single_traversal_includes_root_and_preserves_relative_depth()
    {
        var view = Object(new Node.Group(new Segment.Member("Group"), GroupKind.Object,
            [Value("Leaf")]), Value("Tail")).Project()!;
        var rows = view.EnumerateRows().ToArray();
        Assert.Equal(new[] { "-", "Group", "Leaf", "Tail" }, rows.Select(x => Id(x.Node)));
        Assert.Equal(new[] { 0, 1, 2, 1 }, rows.Select(x => x.Depth));
        Assert.Equal(new[] { 0, 1 }, rows[1].Node.EnumerateRows().Select(x => x.Depth));
    }

    [Fact]
    public void Hidden_side_is_not_a_missing_original()
    {
        var comparison = new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationSample>().Member(x => x.Signal).Ignore();
        var view = comparison.Project(builder.Build(), null);
        var row = Assert.Single(view.EnumerateRows(), x => x.AfterDepth == 1);
        Assert.Null(row.Before);
        Assert.Null(row.BeforeDepth);
        Assert.NotNull(row.After!.Source.Before);
        Assert.Same(Assert.Single(comparison.Changes), row.After.DirectChange);
    }

    [Fact]
    public void Asymmetric_map_entries_only_match_same_role()
    {
        var b = new V3PresentationCollections(new Dictionary<string, int> { ["A"] = 1 }, [], []);
        var a = new V3PresentationCollections(new Dictionary<string, int> { ["A"] = 2 }, [], []);
        var comparison = b.CompareStructure(a);
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x => x.Map).AsEntries();
        var view = comparison.Project(null, builder.Build());
        var rows = view.EnumerateRows().ToArray();
        var synthetic = rows.Where(x => x.After?.Role is ProjectionRole.MapEntry or ProjectionRole.MapKey).ToArray();
        Assert.Equal(2, synthetic.Length);
        Assert.All(synthetic, x => { Assert.Null(x.Before); Assert.Null(x.After!.DirectChange); });
        var value = Assert.Single(rows, x => x.After?.DirectChange is Change.Modified);
        Assert.NotNull(value.Before);
        Assert.Equal(2, value.BeforeDepth);
        Assert.Equal(3, value.AfterDepth);
        Assert.Same(value.Before!.Source, value.After!.Source);
    }

    [Fact]
    public void Invalid_arguments_fail_before_enumeration()
    {
        Assert.Throws<ArgumentNullException>(() => ((ProjectedNode)null!).EnumerateRows());
        Assert.Throws<ArgumentNullException>(() => ((ProjectedComparison)null!).EnumerateRows());
        var comparison = Object().CompareStructure(Object()).Project();
        Assert.Throws<ArgumentOutOfRangeException>(() => comparison.EnumerateRows((ComparisonRowOrder)123));
    }
}
