using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V3KeyedIndexTests
{
    private static KeyedIndex<string, string> Index(params string[] keys)
        => KeyedIndex<string, string>.Create(keys, x => x, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Matching_preserves_both_actual_keys_and_positions()
    {
        var before = Index("A", "b", "removed");
        var after = Index("B", "a", "added");
        var matches = before.MatchWith(after).ToArray();
        Assert.Equal(4, matches.Length);
        Assert.Equal("removed", matches[0].Before!.Value.Key);
        Assert.Null(matches[0].After);
        Assert.Equal("b", matches[1].Before!.Value.Key);
        Assert.Equal("B", matches[1].After!.Value.Key);
        Assert.Equal(1, matches[1].Before!.Value.Position);
        Assert.Equal(0, matches[1].After!.Value.Position);
        Assert.Equal("A", matches[2].Before!.Value.Key);
        Assert.Equal("a", matches[2].After!.Value.Key);
        Assert.Null(matches[3].Before);
        Assert.Equal("added", matches[3].After!.Value.Key);
        Assert.True(before.HasRelativeReorder(after));
        Assert.Equal(new[] { "A", "b" }, before.SurvivingKeys(after).ToArray());
        Assert.Equal(new[] { "B", "a" }, after.SurvivingKeys(before).ToArray());
    }

    [Fact]
    public void Relative_order_agrees_with_independent_reference_for_all_small_unique_sequences()
    {
        static IEnumerable<string[]> Words(string[] alphabet)
        {
            yield return [];
            foreach (var key in alphabet)
                foreach (var tail in Words(alphabet.Where(x => x != key).ToArray()))
                    yield return [key, ..tail];
        }
        var words = Words(["a", "b", "c", "d"]).ToArray();
        foreach (var b in words)
        foreach (var a in words)
        {
            var before = Index(b);
            var after = Index(a);
            var bCommon = b.Where(a.Contains).ToArray();
            var aCommon = a.Where(b.Contains).ToArray();
            Assert.Equal(!bCommon.SequenceEqual(aCommon), before.HasRelativeReorder(after));
            Assert.Equal(bCommon, before.SurvivingKeys(after).ToArray());
            Assert.Equal(aCommon, after.SurvivingKeys(before).ToArray());
            var compact=before.AlignSlots(after);
            Assert.Equal(!bCommon.SequenceEqual(aCommon),compact.Reordered);
            var expected=b.Select((key,i)=>(key,i)).Where(x=>!a.Contains(x.key))
                .Select(x=>(x.i,-1)).Concat(a.Select((key,i)=>(Array.IndexOf(b,key),i))).ToArray();
            Assert.Equal(expected,Enumerable.Range(0,compact.Count).Select(i=>compact[i]).ToArray());
            Assert.Equal(b.SequenceEqual(a),compact.IsIdentity);
            var rows = before.MatchWith(after).ToArray();
            Assert.Equal(b.Except(a).Concat(a), rows.Select(x => x.After?.Key ?? x.Before!.Value.Key));
            Assert.Equal(b.Length, rows.Count(x => x.Before.HasValue));
            Assert.Equal(a.Length, rows.Count(x => x.After.HasValue));
        }
    }

    [Fact]
    public void Duplicate_and_null_keys_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Index("a", "A"));
        Assert.Throws<ArgumentException>(() => Index("a", null!));
    }

    [Fact]
    public void Same_order_comparison_preserves_key_aliases_without_a_pair_array()
    {
        var before=Index("a","B","c");
        var after=Index("A","b","C");
        var alignment=before.AlignSlots(after);
        Assert.True(alignment.IsIdentity);
        Assert.False(alignment.Reordered);
        Assert.Equal(new[]{(0,0),(1,1),(2,2)},Enumerable.Range(0,alignment.Count).Select(i=>alignment[i]));
        Assert.Equal(new[]{"A","b","C"},before.MatchWith(after).Select(x=>x.After!.Value.Key));
    }


    [Fact]
    public void Typed_key_slots_match_aliases_without_materializing_segments()
    {
        var policy=InspectionIdentity.CreateTyped(StringComparer.OrdinalIgnoreCase);
        var before=new TypedKeySlots<string>(3,i=>new[]{"a","B","c"}[i],StringComparer.OrdinalIgnoreCase,policy,null,null);
        var after=new TypedKeySlots<string>(3,i=>new[]{"b","A","d"}[i],StringComparer.OrdinalIgnoreCase,policy,null,null);
        var alignment=Assert.IsType<KeySlotAlignment>(before.TryAlign(after));
        Assert.True(alignment.Reordered);
        Assert.Equal(new[]{(2,-1),(1,0),(0,1),(-1,2)},Enumerable.Range(0,alignment.Count).Select(i=>alignment[i]));
        Assert.True(before.TryFind("A",out int slot));
        Assert.Equal(0,slot);
        Assert.False(before.TryFind(1,out _));
        Assert.Equal("a",before.KeyAt(0).Value);
        Assert.Equal("A",after.KeyAt(1).Value);
        Assert.Same(before.KeyAt(0),before.KeyAt(0));
    }

    [Fact]
    public void Typed_key_slots_reject_duplicates_and_preserve_custom_policy()
    {
        var comparer=StringComparer.OrdinalIgnoreCase;
        var policy=InspectionIdentity.CreateTyped(comparer);
        Assert.Throws<ArgumentException>(()=>new TypedKeySlots<string>(2,i=>i==0?"a":"A",comparer,policy,null,null));
        var first=new TypedKeySlots<string>(1,_=>"a",comparer,policy,null,null);
        var other=new TypedKeySlots<string>(1,_=>"A",StringComparer.Ordinal,InspectionIdentity.CreateTyped(StringComparer.Ordinal),null,null);
        Assert.Null(first.TryAlign(other));
    }

}
