using System.Diagnostics.CodeAnalysis;

namespace StructuralInspection;

/// <summary>元スナップショットを起点とした読み取り専用の走査操作。</summary>
public static class InspectionTraversal
{
    /// <summary>直下の子ノードを取得します。Scalarでは空配列を返します。</summary>
    /// <param name="node">走査対象。</param>
    public static InspectionArray<InspectionNode> GetChildren(this InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node is InspectionNode.Group group ? group.Children : default;
    }

    /// <summary>起点を含む全ノードを深さ優先先行順で遅延列挙します。各パスは起点からの相対パスです。</summary>
    /// <param name="node">走査の起点。</param>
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

    /// <summary>起点以下のScalarだけを相対パス付きで遅延列挙します。</summary>
    /// <param name="node">走査の起点。</param>
    public static IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)> EnumerateScalars(this InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Enumerate(node).Where(x => x.Node is InspectionNode.Scalar)
            .Select(x => (x.Path, (InspectionNode.Scalar)x.Node));
    }

    /// <summary>起点からの相対パスを解決します。存在するnull値と欠損を区別します。</summary>
    /// <param name="node">走査の起点。</param>
    /// <param name="path">起点からの相対パス。</param>
    /// <param name="result">成功時の元ノード。失敗時はnull。</param>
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
                int slot = group.FindPositionForProbe(index.Position);
                if (slot < 0)
                {
                    result = null;
                    return false;
                }
                current = group.Children[slot];
                continue;
            }
            if (group.Kind is GroupKind.Map or GroupKind.Set or GroupKind.KeyedSequence &&
                segment is PathSegment.Key key)
            {
                if (!group.KeyIndexForProbe().TryGetValue(key,out int slot))
                {
                    result = null;
                    return false;
                }
                current = group.Children[slot];
                continue;
            }
            int memberIndex = -1;
            if (group.Kind == GroupKind.Object && segment is PathSegment.Member member)
                for (int i=0;i<group.Children.Count;i++)
                    if (group.MemberIdentityForProbe(i).Equals(member))
                    {
                        memberIndex = i;
                        break;
                    }
            if (memberIndex < 0)
            {
                result = null;
                return false;
            }
            current = group.Children[memberIndex];
        }
        result = current;
        return true;
    }
}
