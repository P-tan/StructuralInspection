using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ValueTreeDiffTests
{
    private static readonly ValueStack<PathSegment> Root = ValueStack<PathSegment>.Empty;

    private static Group Sequence(int[] values) => new(GroupKind.Sequence,
        values.Select((v,i)=>new NamedValue(new Index(i),Scalar.Create(v))).ToValueArray());

    private static Group Keyed((int Key,int Value)[] values, GroupKind kind=GroupKind.KeyedSequence) =>
        Group.CreateKeyed<int>(kind,values.Select(x=>new NamedValue(Element.Create(x.Key),Scalar.Create(x.Value))).ToValueArray());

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
                var path=Root.Push(new Index(i));
                if(i>=before.Length)expected.Add(new Added(path,Scalar.Create(after[i]),i));
                else if(i>=after.Length)expected.Add(new Removed(path,Scalar.Create(before[i]),i));
                else if(before[i]!=after[i])expected.Add(new Modified(path,Scalar.Create(before[i]),Scalar.Create(after[i])));
            }

            var actual=b.Diff(a).ToArray();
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
                    expected.Add(new Removed(Root.Push(Element.Create(old.Key)),Scalar.Create(old.Value),ordered?i:null));
            }
            for(int i=0;i<after.Length;i++)
            {
                var current=after[i];
                int oldIndex=Array.FindIndex(before,x=>x.Key==current.Key);
                var path=Root.Push(Element.Create(current.Key));
                if(oldIndex<0)
                    expected.Add(new Added(path,Scalar.Create(current.Value),ordered?i:null));
                else if(before[oldIndex].Value!=current.Value)
                    expected.Add(new Modified(path,Scalar.Create(before[oldIndex].Value),Scalar.Create(current.Value)));
            }

            if(ordered)
            {
                var oldOrder=before.Where(x=>after.Any(y=>y.Key==x.Key)).Select(x=>x.Key).ToArray();
                var newOrder=after.Where(x=>before.Any(y=>y.Key==x.Key)).Select(x=>x.Key).ToArray();
                if(!oldOrder.SequenceEqual(newOrder))
                    expected.Add(new Reordered(Root,oldOrder.Select(x=>Element.Create(x)).ToValueArray(),
                        newOrder.Select(x=>Element.Create(x)).ToValueArray()));
            }

            var actual=b.Diff(a).ToArray();
            Assert.Equal(expected.ToArray(),actual);
            Assert.Equal(b.Equals(a),actual.Length==0);
            if(b.Equals(a))Assert.Equal(b.GetHashCode(),a.GetHashCode());
        }
    }

    [Fact]
    public void Objects_use_local_identity_and_ordinal_change_order()
    {
        var a=new Group(GroupKind.Object,[
            new NamedValue(new Member("z"),Scalar.Create(0)),
            new NamedValue(new Member("b"),Scalar.Create(2))]);
        var b=new Group(GroupKind.Object,[
            new NamedValue(new Member("b"),Scalar.Create(3)),
            new NamedValue(new Member("a"),Scalar.Create(1))]);
        Assert.Collection(a.Diff(b),
            x=>Assert.Equal(new Added(Root.Push(new Member("a")),Scalar.Create(1)),x),
            x=>Assert.Equal(new Modified(Root.Push(new Member("b")),Scalar.Create(2),Scalar.Create(3)),x),
            x=>Assert.Equal(new Removed(Root.Push(new Member("z")),Scalar.Create(0)),x));
    }

    [Fact]
    public void Identity_and_value_equality_are_independent()
    {
        var a=new Group(GroupKind.Set,[new NamedValue(Element.Create("abc",StringComparer.OrdinalIgnoreCase),Scalar.Create("abc"))]);
        var b=new Group(GroupKind.Set,[new NamedValue(Element.Create("ABC",StringComparer.OrdinalIgnoreCase),Scalar.Create("ABC"))]);
        var diff=Assert.IsType<Modified>(Assert.Single(a.Diff(b)));
        Assert.Equal("ABC",Assert.IsType<Element>(diff.Path.Peek()).Key);
        Assert.NotEqual(a,b);
        var c=new Group(GroupKind.Set,[new NamedValue(Element.Create("abc",StringComparer.OrdinalIgnoreCase),Scalar.Create("ABC"))]);
        Assert.Equal(b,c);
        Assert.Empty(b.Diff(c));
    }

    [Fact]
    public void Shape_and_policy_transitions_are_node_wide()
    {
        ValueTree a=Scalar.Create<int?>(null);
        ValueTree b=Sequence([]);
        Assert.Equal(new Modified(Root,a,b),Assert.Single(a.Diff(b)));
        var old=Scalar.Create("x",StringComparer.Ordinal);
        var current=Scalar.Create("x",StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new Modified(Root,old,current),Assert.Single(old.Diff(current)));
        var m=Keyed([],GroupKind.Map);
        var s=Keyed([],GroupKind.Set);
        Assert.Equal(CollectionPolicyChange.Domain,Assert.Single(m.Diff(s)).PolicyChanges);
    }

    [Fact]
    public void Enumeration_can_stop_and_restart()
    {
        var before=Sequence([1,2,3]);
        var after=Sequence([2,3,4]);
        var changes=before.Diff(after);
        Assert.Equal(3,changes.Count());
        Assert.True(changes.Any());
        Assert.Equal(changes.ToArray(),changes.ToArray());
    }
}
