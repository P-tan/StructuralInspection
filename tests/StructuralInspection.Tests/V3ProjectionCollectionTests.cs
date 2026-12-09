using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionCollectionTests
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;

    private static Node.Group List(string keys) => new(Segment.Root.Instance, GroupKind.KeyedSequence,
        [.. keys.Select(k => Node.Scalar.Create(Segment.Key.Create(k.ToString(), Keys), 1))],
        InspectionIdentity.CreateTyped<string>(Keys));

    private static ProjectionRule AsList(ProjectionOrigin origin) =>
        origin.Path.IsRoot ? new(Shape: ProjectionShape.AsList) : new();

    [Fact]
    public void Reorder_visibility_uses_only_pairs_present_on_both_sides()
    {
        const string original = "ABC";
        foreach (var permutation in new[] { "ACB", "BAC", "BCA", "CAB", "CBA" })
        {
            var comparison = List(original).Compare(List(permutation));
            var change = Assert.IsType<Delta.Reordered>(Assert.Single(comparison.Changes));
            for (int left = 0; left < 8; left++)
            for (int right = 0; right < 8; right++)
            {
                bool Visible(char c, int mask) => (mask & (1 << (c - 'A'))) != 0;
                ProjectionRule Rule(ProjectionOrigin origin, int mask) =>
                    origin.Node.Segment is Segment.Key { Value: string key }
                        ? new(Ignore: !Visible(key[0], mask)) : AsList(origin);
                var view = ProjectionEngine.Project(comparison, true, o => Rule(o,left), o => Rule(o,right));
                var expected = original.Where(k => Visible(k,left & right)).ToArray();
                var actual = permutation.Where(k => Visible(k,left & right)).ToArray();
                var visibility = expected.SequenceEqual(actual) ? ProjectionVisibility.Hidden :
                    expected.Length == 3 ? ProjectionVisibility.Visible : ProjectionVisibility.PartiallyVisible;
                var item = Assert.Single(view.Changes);
                Assert.Same(change, item.Change);
                Assert.Equal(visibility, item.Visibility);
                Assert.Equal(original.Where(k => Visible(k,left)).ToArray(), Rows(view.Before!));
                Assert.Equal(permutation.Where(k => Visible(k,right)).ToArray(), Rows(view.After!));
            }
        }

        static char[] Rows(ProjectedNode root)
        {
            Assert.Equal(ProjectionShape.AsList, root.Shape);
            return root.Children.Select((row,index) =>
            {
                Assert.Equal(index,row.Index);
                Assert.Null(row.DirectChange);
                return Assert.IsType<string>(Assert.IsType<Segment.Key>(row.Origin.Node.Segment).Value)[0];
            }).ToArray();
        }
    }

    [Fact]
    public void Insertions_and_removals_are_not_reorder_participants()
    {
        var comparison = List("ABC").Compare(List("Dba"));
        var view = ProjectionEngine.Project(comparison,true,AsList,AsList);
        Assert.Equal(3,view.Changes.Length);
        Assert.All(view.Changes, item => Assert.Equal(ProjectionVisibility.Visible,item.Visibility));
        var b = view.Before!.Children;
        var a = view.After!.Children;
        Assert.Same(b[0].Source,a[2].Source);
        Assert.Equal(0,a[2].Source.BeforeIndex);
        Assert.Equal(2,a[2].Source.AfterIndex);
        Assert.IsType<Delta.Added>(a[0].DirectChange);
        Assert.IsType<Delta.Removed>(b[2].DirectChange);
    }

    [Fact]
    public void Entries_keep_actual_keys_null_values_and_empty_groups_without_synthetic_deltas()
    {
        Node.Group Map(string key, int? value) => new(Segment.Root.Instance, GroupKind.Map,
            [Node.Scalar.Create(Segment.Key.Create(key,Keys),value),
             new Node.Group(Segment.Key.Create("empty",Keys),GroupKind.Object,[])],
            InspectionIdentity.CreateTyped<string>(Keys));
        ProjectionRule Entries(ProjectionOrigin o) => o.Path.IsRoot ? new(Shape: ProjectionShape.AsEntries) : new();
        var comparison = Map("A",null).Compare(Map("a",1));
        var view = ProjectionEngine.Project(comparison,false,Entries,Entries);
        var left = view.Before!.Children[0];
        var right = view.After!.Children[0];
        Assert.Same(left.Source,right.Source);
        Assert.Equal(ProjectionRole.MapEntry,left.Role);
        Assert.Null(left.DirectChange);
        Assert.Equal(ProjectionRole.MapKey,left.Children[0].Role);
        Assert.Null(left.Children[0].DirectChange);
        Assert.Equal("A",left.Children[0].Value);
        Assert.Equal("a",right.Children[0].Value);
        Assert.Null(left.Children[1].Value);
        Assert.Equal(1,right.Children[1].Value);
        Assert.Same(Assert.Single(comparison.Changes),right.Children[1].DirectChange);
        Assert.Same(right.Origin.Path,right.Children[0].Origin.Path);
        Assert.Empty(view.After.Children[1].Children[1].Children);
        Assert.Single(ProjectionEngine.Project(comparison,true,Entries,Entries).After!.Children);
        Assert.Equal(2,ProjectionEngine.Project(comparison.After,Entries)!.Children.Length);
    }
}
