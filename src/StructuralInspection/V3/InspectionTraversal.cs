using System.Diagnostics.CodeAnalysis;
using System.Collections.Immutable;

namespace StructuralInspection.V3;

internal static class InspectionTraversal
{
    private static readonly ImmutableArray<InspectionNode> EmptyChildren = ImmutableArray<InspectionNode>.Empty;

    public static ImmutableArray<InspectionNode> GetChildren(this InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node is InspectionNode.Group group ? group.Children : EmptyChildren;
    }

    public static IEnumerable<(InspectionPath Path, InspectionNode Node)> EnumerateNodes(this InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Enumerate(node);
    }

    private static IEnumerable<(InspectionPath Path, InspectionNode Node)> Enumerate(InspectionNode root)
    {
        var frames = new Stack<(InspectionPath Path, InspectionNode.Group Group, int Next)>();
        var path = InspectionPath.Root;
        var node = root;
        while (true)
        {
            yield return (path, node);
            if (node is InspectionNode.Group group && group.Children.Length != 0)
            {
                frames.Push((path, group, 1));
                node = group.Children[0];
                path = path.Append(node.Segment);
                continue;
            }
            while (frames.TryPop(out var frame))
            {
                if (frame.Next >= frame.Group.Children.Length) continue;
                node = frame.Group.Children[frame.Next];
                path = frame.Path.Append(node.Segment);
                frames.Push((frame.Path, frame.Group, frame.Next + 1));
                goto NextNode;
            }
            yield break;
        NextNode:;
        }
    }

    public static IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)> EnumerateScalars(this InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Enumerate(node).Where(x => x.Node is InspectionNode.Scalar)
            .Select(x => (x.Path, (InspectionNode.Scalar)x.Node));
    }

    public static bool TryGetNode(this InspectionNode node, InspectionPath path,
        [NotNullWhen(true)] out InspectionNode? result)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(path);
        var current = node;
        foreach (var segment in path)
        {
            if (current is not InspectionNode.Group group)
            {
                result = null;
                return false;
            }
            if (group.Kind == GroupKind.Sequence && segment is PathSegment.Index index)
            {
                if (index.Position >= group.Children.Length)
                {
                    result = null;
                    return false;
                }
                current = group.Children[index.Position];
                continue;
            }
            var found = false;
            foreach (var child in group.Children)
            {
                if (!child.Segment.Equals(segment)) continue;
                current = child;
                found = true;
                break;
            }
            if (!found)
            {
                result = null;
                return false;
            }
        }
        result = current;
        return true;
    }
}
