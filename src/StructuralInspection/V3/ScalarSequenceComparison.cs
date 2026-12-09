using System.Collections.Immutable;

namespace StructuralInspection.V3;

// Typed v3 result construction for positional scalar sequences. The
// collection-policy resolver will select the effective comparer before
// entering these helpers. This layer does not discover collection types.
internal static class ScalarSequenceComparison
{
    internal static InspectionNode.Group Inspect<T>(IEnumerable<T> values, PathSegment segment,
        IEqualityComparer<T> comparer, string? policyId = null)
    {
        int capacity = values.TryGetNonEnumeratedCount(out int count) ? count : 0;
        var children = ImmutableArray.CreateBuilder<InspectionNode>(capacity);
        foreach (var value in values)
            children.Add(InspectionNode.Scalar.Create(new PathSegment.Index(children.Count), value, comparer, policyId));
        return new(segment, GroupKind.Sequence,
            children.Count == children.Capacity ? children.MoveToImmutable() : children.ToImmutable(),
            valuePolicy: GroupPolicy(comparer, policyId));
    }

    private static IInspectionEquality? GroupPolicy<T>(IEqualityComparer<T> comparer, string? policyId)
        => policyId is null && ReferenceEquals(comparer, EqualityComparer<T>.Default)
            ? null : InspectionIdentity.CreateTyped(comparer, policyId);

    internal static IEnumerable<Change> Diff<T>(IEnumerable<T> before, IEnumerable<T> after,
        InspectionPath path, IEqualityComparer<T> beforeComparer, IEqualityComparer<T> afterComparer,
        string? beforePolicyId = null, string? afterPolicyId = null)
    {
        if (!InspectionIdentity.SamePolicy(GroupPolicy(beforeComparer, beforePolicyId), GroupPolicy(afterComparer, afterPolicyId)))
        {
            var segment = path.LastSegment ?? PathSegment.Root.Instance;
            yield return new Change.Modified(path, Inspect(before, segment, beforeComparer, beforePolicyId),
                Inspect(after, segment, afterComparer, afterPolicyId));
            yield break;
        }

        foreach (var row in ScalarSequenceKernel.Compare(before, after, afterComparer))
        {
            var segment = new PathSegment.Index(row.Index);
            var childPath = path.Append(segment);
            if (!row.HasBefore)
                yield return new Change.Added(childPath,
                    InspectionNode.Scalar.Create(segment, row.After, afterComparer, afterPolicyId));
            else if (!row.HasAfter)
                yield return new Change.Removed(childPath,
                    InspectionNode.Scalar.Create(segment, row.Before, beforeComparer, beforePolicyId));
            else
                yield return new Change.Modified(childPath,
                    InspectionNode.Scalar.Create(segment, row.Before, beforeComparer, beforePolicyId),
                    InspectionNode.Scalar.Create(segment, row.After, afterComparer, afterPolicyId));
        }
    }
}
