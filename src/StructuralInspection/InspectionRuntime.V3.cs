using System.Collections.Immutable;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;
using Path = StructuralInspection.V3.InspectionPath;

namespace StructuralInspection;

public static partial class InspectionRuntime
{
    // Transitional producer entrypoints share the existing collection policy
    // resolver until the optional ValueCollections integration is separated.
    private static Node ApplyScalarPolicy(Node node, IInspectionEquality? policy)
        => policy is null ? node : node is Node.Scalar scalar
            ? new Node.Scalar(scalar.Segment, scalar.Value, policy, scalar.Formatter, scalar.StandardFormatter)
            : throw new InvalidOperationException("Scalar policy requires a scalar node.");

    internal static Node.Group InspectSequenceV3<T>(IReadOnlyCollection<T> values, Segment segment, Type declaredType,
        Func<T,Segment,Node> inspect, bool nativeScalar, IInspectionEquality? explicitPolicy)
    {
        var kind = SequenceKind(values);
        var policy = InspectionIdentity.Create(EffectiveValueComparer(SequencePolicy(values), nativeScalar));
        var children = ImmutableArray.CreateBuilder<Node>(values.Count);
        foreach (var value in values)
            children.Add(ApplyScalarPolicy(inspect(value, new Segment.Index(children.Count)), policy));
        return new(segment, kind,
            children.Count == children.Capacity ? children.MoveToImmutable() : children.ToImmutable(),
            valuePolicy: policy ?? explicitPolicy, declaredType: declaredType);
    }

    internal static IEnumerable<Delta> DiffSequenceV3<T>(IReadOnlyCollection<T> before, IReadOnlyCollection<T> after,
        Path path, Type declaredType, Func<T,Segment,Node> inspectBefore, Func<T,Segment,Node> inspectAfter,
        Func<T,T,Path,IEnumerable<Delta>> diff, bool nativeScalar, IInspectionEquality? explicitPolicy)
    {
        if (ReferenceEquals(before, after)) yield break;
        var bk = SequenceKind(before);
        var ak = SequenceKind(after);
        var bc = EffectiveValueComparer(SequencePolicy(before), nativeScalar);
        var ac = EffectiveValueComparer(SequencePolicy(after), nativeScalar);
        if (bk != ak || !SameComparer(bc, ac))
        {
            var segment = path.LastSegment ?? Segment.Root.Instance;
            yield return new Delta.Modified(path,
                InspectSequenceV3(before, segment, declaredType, inspectBefore, nativeScalar, explicitPolicy),
                InspectSequenceV3(after, segment, declaredType, inspectAfter, nativeScalar, explicitPolicy));
            yield break;
        }

        if (nativeScalar)
        {
            var bp = InspectionIdentity.Create(bc);
            var ap = InspectionIdentity.Create(ac);
            foreach (var row in V3.ScalarSequenceKernel.Compare(before, after, ac))
            {
                var segment = new Segment.Index(row.Index);
                var child = path.Append(segment);
                if (!row.HasBefore)
                    yield return new Delta.Added(child, ApplyScalarPolicy(inspectAfter(row.After, segment), ap));
                else if (!row.HasAfter)
                    yield return new Delta.Removed(child, ApplyScalarPolicy(inspectBefore(row.Before, segment), bp));
                else
                    yield return new Delta.Modified(child,
                        ApplyScalarPolicy(inspectBefore(row.Before, segment), bp),
                        ApplyScalarPolicy(inspectAfter(row.After, segment), ap));
            }
            yield break;
        }

        using var b = before.GetEnumerator();
        using var a = after.GetEnumerator();
        int i = 0;
        while (true)
        {
            bool hasB = b.MoveNext(), hasA = a.MoveNext();
            if (!hasB && !hasA) yield break;
            var segment = new Segment.Index(i++);
            if (!hasB) yield return new Delta.Added(path.Append(segment), inspectAfter(a.Current, segment));
            else if (!hasA) yield return new Delta.Removed(path.Append(segment), inspectBefore(b.Current, segment));
            else
            {
                var old = b.Current;
                var current = a.Current;
                if (typeof(T).IsValueType || !ReferenceEquals(old, current))
                    foreach (var change in diff(old, current, path.Append(segment))) yield return change;
            }
        }
    }
}
