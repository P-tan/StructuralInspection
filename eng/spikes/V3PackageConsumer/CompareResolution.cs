using ConsumerOrdering;
using StructuralInspection;

// Compiled against the actual package. An ordering method and a structural
// comparison must remain distinguishable at ordinary C# call sites.
[GenerateInspection]
public sealed record Ranked(int Rank) : IComparable<Ranked>, IComparer<Ranked>
{
    public int CompareTo(Ranked? other) => Rank.CompareTo(other?.Rank ?? -1);
    public int Compare(Ranked? left, Ranked? right) => Comparer<Ranked>.Default.Compare(left, right);
}

[GenerateInspection]
public sealed record HasCompare(int Rank)
{
    public int Compare(HasCompare other) => Rank.CompareTo(other.Rank);
}

namespace ConsumerOrdering
{
    internal static class RankExtensions
    {
        internal static int Compare(this Ranked left, Ranked right) => left.CompareTo(right);
    }
}

internal static class CompareResolution
{
    internal static void Verify()
    {
        var left = new Ranked(1);
        var right = new Ranked(2);
        int extensionOrder = left.Compare(right);
        Comparison structural = left.CompareStructure(right);
        if (extensionOrder >= 0 || left.CompareTo(right) >= 0 || left.Compare(left, right) >= 0 ||
            structural.Changes.Single() is not Change.Modified)
            throw new InvalidOperationException("Ordering and structural comparison did not coexist.");

        var before = new HasCompare(1);
        var after = new HasCompare(2);
        int ordering = before.Compare(after);
        Comparison direct = before.CompareStructure(after);
        Comparison snapshots = before.Inspect().CompareStructure(after.Inspect());
        if (ordering >= 0 || snapshots.Changes.Single() is not Change.Modified ||
            !direct.Changes.SequenceEqual(snapshots.Changes))
            throw new InvalidOperationException("Instance method collision did not resolve as expected.");
    }
}
