using StructuralInspection.Generated;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Delta = StructuralInspection.Change;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionCollectionTests
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;

    private static Node.Group List(string keys) => new(Segment.Root.Instance, GroupKind.KeyedSequence,
        [.. keys.Select(k => Node.Scalar.Create(Segment.Key.Create(k.ToString(), Keys), 1))],
        InspectionIdentity.CreateTyped<string>(Keys));

    private static ProjectionRule AsList(ProjectionOrigin origin) =>
        origin.Path.IsRoot ? new(Shape: ProjectionShape.AsList) : new();

    [Theory]
    [InlineData("ABC","CBA","ABC","ABC",ProjectionVisibility.Visible)]
    [InlineData("ABC","CBA","AC","AC",ProjectionVisibility.PartiallyVisible)]
    [InlineData("ABC","CBA","A","BC",ProjectionVisibility.Hidden)]
    [InlineData("ABC","BAC","A","AB",ProjectionVisibility.Hidden)]
    public void Reorder_visibility_minimal_regressions(string before,string after,
        string leftKeys,string rightKeys,ProjectionVisibility expected)
    {
        var comparison=List(before).CompareStructure(List(after));
        ProjectionRule Filter(ProjectionOrigin origin,string keys) =>
            origin.Node.Segment is Segment.Key {Value:string key}
                ? new(Ignore:!keys.Contains(key,StringComparison.Ordinal)) : AsList(origin);
        var view=ProjectionEngine.Project(comparison,true,o=>Filter(o,leftKeys),o=>Filter(o,rightKeys));
        var item=Assert.Single(view.Changes);
        Assert.Equal(expected,item.Visibility);
        Assert.Same(Assert.Single(comparison.Changes),item.Change);
    }

    [Fact]
    public void Reorder_visibility_uses_only_pairs_present_on_both_sides()
    {
        const string original = "ABC";
        foreach (var permutation in new[] { "ACB", "BAC", "BCA", "CAB", "CBA" })
        {
            var comparison = List(original).CompareStructure(List(permutation));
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
            return root.ChildArray.Select((row,index) =>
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
        var comparison = List("ABC").CompareStructure(List("Dba"));
        var view = ProjectionEngine.Project(comparison,true,AsList,AsList);
        Assert.Equal(3,view.Changes.Count());
        Assert.All(view.Changes, item => Assert.Equal(ProjectionVisibility.Visible,item.Visibility));
        var b = view.Before!.ChildArray;
        var a = view.After!.ChildArray;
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
        var comparison = Map("A",null).CompareStructure(Map("a",1));
        var view = ProjectionEngine.Project(comparison,false,Entries,Entries);
        var left = view.Before!.ChildArray[0];
        var right = view.After!.ChildArray[0];
        Assert.Same(left.Source,right.Source);
        Assert.Equal(ProjectionRole.MapEntry,left.Role);
        Assert.Null(left.DirectChange);
        Assert.Equal(ProjectionRole.MapKey,left.ChildArray[0].Role);
        Assert.Null(left.ChildArray[0].DirectChange);
        Assert.Equal("A",left.ChildArray[0].Value);
        Assert.Equal("a",right.ChildArray[0].Value);
        Assert.Null(left.ChildArray[1].Value);
        Assert.Equal(1,right.ChildArray[1].Value);
        Assert.Same(Assert.Single(comparison.Changes),right.ChildArray[1].DirectChange);
        Assert.Same(right.Origin.Path,right.ChildArray[0].Origin.Path);
        Assert.Empty(view.After.ChildArray[1].ChildArray[1].ChildArray);
        Assert.Single(ProjectionEngine.Project(comparison,true,Entries,Entries).After!.ChildArray);
        Assert.Equal(2,ProjectionEngine.Project(comparison.After,Entries)!.ChildArray.Length);
    }
}
