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
    [Fact]
    public void Tree_diff_rejects_each_null_operand_at_call()
    {
        InspectionNode value=Scalar.Create(PathSegment.Root.Instance,1);
        Assert.Throws<ArgumentNullException>(()=>{_=((InspectionNode)null!).Compare(value).Changes;});
        Assert.Throws<ArgumentNullException>(()=>{_=value.Compare(null!).Changes;});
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
            if (compare) _ = before.Compare(after);
            else _ = before.Compare(after).Changes;
        });
        Assert.Contains("root", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Shared_snapshot_short_circuits_without_comparer_invocation()
    {
        var comparer=new ThrowingComparer();
        var value=Scalar.Create(PathSegment.Root.Instance,1,comparer);
        Assert.Empty(value.Compare(value).Changes);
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
        Assert.Empty(schema.Compare(source,source).Changes);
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
        var changes=left.Compare(right).Changes.ToArray();
        Assert.Collection(changes,
            x=>Assert.Equal(Scalar.Create(Element.Create(1),"before:10"),Assert.IsType<Removed>(x).Before),
            x=>Assert.Equal(Scalar.Create(Element.Create(2),"after:20"),Assert.IsType<Added>(x).After));
    }
}
