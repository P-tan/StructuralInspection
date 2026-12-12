using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class MutationGapTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(9)]
    public void Deferred_objects_reject_duplicate_member_ids_without_reading_children(int width)
    {
        var members = Enumerable.Range(1, width).Select(i => new Member($"m{i}")).ToArray();
        members[^1] = new Member("m1", originalName: "Alias");
        Assert.Throws<ArgumentException>(() => Group.DeferredObject(PathSegment.Root.Instance,
            [.. members], _ => throw new InvalidOperationException(), typeof(object)));
    }

    [Fact]
    public void Sparse_positional_comparison_visits_each_selected_origin_once_in_original_order()
    {
        // The oracle scans the original positions, independently of the merge of the two selections.
        const int width = 4;
        static Group Select(int mask, int offset)
        {
            var sequence = new Group(PathSegment.Root.Instance, GroupKind.Sequence,
                [.. Enumerable.Range(0, width).Select(i => Scalar.Create(new Index(i), offset + i))]);
            var slots = Enumerable.Range(0, width).Where(i => (mask & (1 << i)) != 0).ToArray();
            return sequence.SelectElements(slots, i => sequence.Children[i]);
        }

        for (int before = 0; before < 1 << width; before++)
        for (int after = 0; after < 1 << width; after++)
        {
            using var changes = Select(before, 10).CompareStructure(Select(after, 20)).Changes.GetEnumerator();
            for (int i = 0; i < width; i++)
            {
                bool left = (before & (1 << i)) != 0, right = (after & (1 << i)) != 0;
                if (!left && !right) continue;
                Assert.True(changes.MoveNext());
                Assert.Equal(InspectionPath.Root.Append(new Index(i)), changes.Current.Path);
                if (!left) Assert.Equal(i, Assert.IsType<Added>(changes.Current).AfterIndex);
                else if (!right) Assert.Equal(i, Assert.IsType<Removed>(changes.Current).BeforeIndex);
                else
                {
                    var modified = Assert.IsType<Modified>(changes.Current);
                    Assert.Equal(10 + i, Assert.IsType<Scalar>(modified.Before).Value);
                    Assert.Equal(20 + i, Assert.IsType<Scalar>(modified.After).Value);
                }
            }
            Assert.False(changes.MoveNext());
        }
    }

    [Fact]
    public void Shared_subtree_is_skipped_during_comparison_but_can_still_be_inspected()
    {
        int reads = 0;
        var leaf = new Member("leaf");
        var shared = Group.DeferredObject(new Member("shared"), [leaf], _ =>
        {
            reads++;
            return Scalar.Create(leaf, 42);
        }, typeof(object));
        Group Root(int n) => new(PathSegment.Root.Instance, GroupKind.Object,
            [shared, Scalar.Create(new Member("other"), n)]);
        var comparison = Root(1).CompareStructure(Root(2));
        Assert.IsType<Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(0, reads);
        Assert.Equal(42, Assert.IsType<Scalar>(shared.Children[0]).Value);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Shared_child_alignment_does_not_invoke_a_user_comparer()
    {
        var child = Scalar.Create(new Member("shared"), 1, new ThrowingComparer());
        Group Root() => new(PathSegment.Root.Instance, GroupKind.Object, [child]);
        Assert.Empty(Root().CompareStructure(Root()).Changes);
    }

    [Fact]
    public void Tree_diff_rejects_each_null_operand_at_call()
    {
        InspectionNode value=Scalar.Create(PathSegment.Root.Instance,1);
        Assert.Throws<ArgumentNullException>(()=>{_=((InspectionNode)null!).CompareStructure(value).Changes;});
        Assert.Throws<ArgumentNullException>(()=>{_=value.CompareStructure(null!).Changes;});
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void Snapshot_comparison_rejects_each_non_root_operand_at_call(
        bool compare, bool nonRootBefore, bool nonRootAfter)
    {
        InspectionNode before = Scalar.Create(nonRootBefore
            ? new Member("Value") : PathSegment.Root.Instance, 1);
        InspectionNode after = Scalar.Create(nonRootAfter
            ? new Member("Value") : PathSegment.Root.Instance, 2);
        var error = Assert.Throws<ArgumentException>(() =>
        {
            if (compare) _ = before.CompareStructure(after);
            else _ = before.CompareStructure(after).Changes;
        });
        Assert.Contains("root", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Shared_snapshot_short_circuits_without_comparer_invocation()
    {
        var comparer=new ThrowingComparer();
        var value=Scalar.Create(PathSegment.Root.Instance,1,comparer);
        Assert.Empty(value.CompareStructure(value).Changes);
    }

    private sealed class ThrowingComparer : IEqualityComparer<int>
    {
        public bool Equals(int x,int y)=>throw new InvalidOperationException("Must not compare a shared snapshot.");
        public int GetHashCode(int x)=>x;
    }

    [Fact]
    public void Shared_keyed_sequence_short_circuits_before_key_extraction_or_enumeration()
    {
        var source=new[]{1};
        var schema=StructuralInspection.Generated.GeneratedSchemaFactory.KeyedSequence<int[],int,int>(
            x=>x,()=>StructuralInspection.Generated.GeneratedSchema<int>.Scalar(null,null,null),
            _=>throw new InvalidOperationException("Must not extract a key from the same snapshot."));
        Assert.Empty(schema.CompareStructure(source,source).Changes);
    }

    [Fact]
    public void Keyed_added_and_removed_payloads_use_the_corresponding_operand_projection()
    {
        var before=new Dictionary<int,int>{{1,10}};
        var after=new Dictionary<int,int>{{2,20}};
        var left=InspectionRuntime.InspectMapV3(BclCollectionPolicies.Instance,before,PathSegment.Root.Instance,
            typeof(Dictionary<int,int>),static (x,s)=>Scalar.Create(s,$"before:{x}"),false,null,null,null,true);
        var right=InspectionRuntime.InspectMapV3(BclCollectionPolicies.Instance,after,PathSegment.Root.Instance,
            typeof(Dictionary<int,int>),static (x,s)=>Scalar.Create(s,$"after:{x}"),false,null,null,null,true);
        var changes=left.CompareStructure(right).Changes.ToArray();
        Assert.Collection(changes,
            x=>Assert.Equal(Scalar.Create(Element.Create(1),"before:10"),Assert.IsType<Removed>(x).Before),
            x=>Assert.Equal(Scalar.Create(Element.Create(2),"after:20"),Assert.IsType<Added>(x).After));
    }
}
