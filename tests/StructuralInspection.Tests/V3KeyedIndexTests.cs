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
}
