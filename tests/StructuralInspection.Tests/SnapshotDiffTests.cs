using System.Collections.Immutable;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Index = StructuralInspection.PathSegment.Index;
using Key = StructuralInspection.PathSegment.Key;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class SnapshotDiffTests
{
    private static readonly InspectionPath Root = InspectionPath.Root;
    private static readonly PathSegment RootSegment = PathSegment.Root.Instance;

    private static Group Sequence(int[] values) => new(RootSegment, GroupKind.Sequence,
        [.. values.Select((value, index) => Scalar.Create(new Index(index), value))]);

    private static Group Keyed((int Key, int Value)[] values, GroupKind kind = GroupKind.KeyedSequence) =>
        new(RootSegment, kind, [.. values.Select(x => Scalar.Create(Key.Create(x.Key), x.Value))],
            InspectionIdentity.CreateTyped<int>());

    private static IEnumerable<int[]> Sequences(int maxLength)
    {
        yield return [];
        if(maxLength==0)yield break;
        foreach(var rest in Sequences(maxLength-1))
        for(int value=0;value<3;value++)
            yield return [value,..rest];
    }

    [Fact]
    public void Positional_diff_matches_independent_exhaustive_oracle()
    {
        var inputs=Sequences(4).ToArray();
        Assert.Equal(121,inputs.Length);
        foreach(var before in inputs)
        foreach(var after in inputs)
        {
            var b=Sequence(before);
            var a=Sequence(after);
            var expected=new List<Change>();
            for(int i=0;i<Math.Max(before.Length,after.Length);i++)
            {
                var path=Root.Append(new Index(i));
                if(i>=before.Length)expected.Add(new Added(path,Scalar.Create(new Index(i), after[i]),i));
                else if(i>=after.Length)expected.Add(new Removed(path,Scalar.Create(new Index(i), before[i]),i));
                else if(before[i]!=after[i])expected.Add(new Modified(path,Scalar.Create(new Index(i), before[i]),Scalar.Create(new Index(i), after[i])));
            }

            var actual=b.CompareStructure(a).Changes.ToArray();
            Assert.Equal(expected.ToArray(),actual);
            Assert.Equal(b.Equals(a),actual.Length==0);
            if(b.Equals(a))Assert.Equal(b.GetHashCode(),a.GetHashCode());
        }
    }

    private static IEnumerable<(int Key,int Value)[]> KeyedInputs(int[] keys)
    {
        yield return [];
        foreach(int key in keys)
        foreach(var rest in KeyedInputs(keys.Where(k=>k!=key).ToArray()))
        for(int value=0;value<2;value++)
            yield return [(key,value),..rest];
    }

    [Theory]
    [InlineData(GroupKind.KeyedSequence)]
    [InlineData(GroupKind.Map)]
    [InlineData(GroupKind.Set)]
    public void Identity_diff_matches_independent_exhaustive_oracle(GroupKind kind)
    {
        var inputs=KeyedInputs([0,1,2]).ToArray();
        Assert.Equal(79,inputs.Length);
        bool ordered=kind==GroupKind.KeyedSequence;
        foreach(var before in inputs)
        foreach(var after in inputs)
        {
            var b=Keyed(before,kind);
            var a=Keyed(after,kind);
            var expected=new List<Change>();
            // Independent quadratic reference: search by integer key, not by tree comparer/hash.
            for(int i=0;i<before.Length;i++)
            {
                var old=before[i];
                if(!after.Any(x=>x.Key==old.Key))
                    expected.Add(new Removed(Root.Append(Key.Create(old.Key)),Scalar.Create(Key.Create(old.Key), old.Value),ordered?i:null));
            }
            for(int i=0;i<after.Length;i++)
            {
                var current=after[i];
                int oldIndex=Array.FindIndex(before,x=>x.Key==current.Key);
                var path=Root.Append(Key.Create(current.Key));
                if(oldIndex<0)
                    expected.Add(new Added(path,Scalar.Create(Key.Create(current.Key), current.Value),ordered?i:null));
                else if(before[oldIndex].Value!=current.Value)
                    expected.Add(new Modified(path,Scalar.Create(Key.Create(current.Key), before[oldIndex].Value),Scalar.Create(Key.Create(current.Key), current.Value)));
            }

            if(ordered)
            {
                var oldOrder=before.Where(x=>after.Any(y=>y.Key==x.Key)).Select(x=>x.Key).ToArray();
                var newOrder=after.Where(x=>before.Any(y=>y.Key==x.Key)).Select(x=>x.Key).ToArray();
                if(!oldOrder.SequenceEqual(newOrder))
                    expected.Add(new Reordered(Root,oldOrder.Select(x=>Key.Create(x)).ToImmutableArray(),
                        newOrder.Select(x=>Key.Create(x)).ToImmutableArray()));
            }

            var actual=b.CompareStructure(a).Changes.ToArray();
            Assert.Equal(expected.ToArray(),actual);
            Assert.Equal(b.Equals(a),actual.Length==0);
            if(b.Equals(a))Assert.Equal(b.GetHashCode(),a.GetHashCode());
        }
    }

    [Fact]
    public void Objects_use_local_identity_and_ordinal_change_order()
    {
        var a=new Group(RootSegment, GroupKind.Object,[
            Scalar.Create(new Member("z"), 0),
            Scalar.Create(new Member("b"), 2)]);
        var b=new Group(RootSegment, GroupKind.Object,[
            Scalar.Create(new Member("b"), 3),
            Scalar.Create(new Member("a"), 1)]);
        Assert.Collection(a.CompareStructure(b).Changes,
            x=>Assert.Equal(new Added(Root.Append(new Member("a")),Scalar.Create(new Member("a"), 1)),x),
            x=>Assert.Equal(new Modified(Root.Append(new Member("b")),Scalar.Create(new Member("b"), 2),Scalar.Create(new Member("b"), 3)),x),
            x=>Assert.Equal(new Removed(Root.Append(new Member("z")),Scalar.Create(new Member("z"), 0)),x));
    }

    [Fact]
    public void Identity_and_value_equality_are_independent()
    {
        static Group Set(string identity, string value) => new(RootSegment, GroupKind.Set,
            [Scalar.Create(Key.Create(identity, StringComparer.OrdinalIgnoreCase), value)],
            InspectionIdentity.CreateTyped<string>(StringComparer.OrdinalIgnoreCase));

        var a = Set("abc", "abc");
        var b = Set("ABC", "ABC");
        var diff = Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal("ABC", Assert.IsType<Key>(diff.Path.LastSegment).Value);
        Assert.NotEqual(a,b);
        var c = Set("abc", "ABC");
        Assert.Equal(b,c);
        Assert.Empty(b.CompareStructure(c).Changes);
    }

    [Fact]
    public void Shape_and_policy_transitions_are_node_wide()
    {
        InspectionNode a=Scalar.Create<int?>(RootSegment, null);
        InspectionNode b=Sequence([]);
        Assert.Equal(new Modified(Root,a,b),Assert.Single(a.CompareStructure(b).Changes));
        var old=Scalar.Create(RootSegment, "x",StringComparer.Ordinal);
        var current=Scalar.Create(RootSegment, "x",StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new Modified(Root,old,current),Assert.Single(old.CompareStructure(current).Changes));
        var m=Keyed([],GroupKind.Map);
        var s=Keyed([],GroupKind.Set);
        Assert.Equal(CollectionPolicyChange.Domain,Assert.IsType<Modified>(Assert.Single(m.CompareStructure(s).Changes)).PolicyChanges);
    }

    [Fact]
    public void Enumeration_can_stop_and_restart()
    {
        var before=Sequence([1,2,3]);
        var after=Sequence([2,3,4]);
        var changes=before.CompareStructure(after).Changes;
        Assert.Equal(3,changes.Count());
        Assert.True(changes.Any());
        Assert.Equal(changes.ToArray(),changes.ToArray());
    }
}
