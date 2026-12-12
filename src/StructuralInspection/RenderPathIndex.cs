namespace StructuralInspection;

// Index the actual visible hierarchy of each side, not the original
// inspection path or the order of aligned comparison rows. No presentation
// callbacks are invoked until a renderer requests a visible label.
internal sealed class RenderPathIndex
{
    internal sealed class Entry(ProjectedNode row, Entry? parent, int depth)
    {
        internal ProjectedNode Row { get; } = row;
        internal Entry? Parent { get; } = parent;
        internal int Depth { get; } = depth;
        internal string? DisplaySegment { get; set; }

        // Fill a suffix from the leaf backwards. The renderer resolves its names
        // from the outermost visible ancestor down, without visiting the root.
        internal void CopySegments(Span<Entry> destination)
        {
            var current = this;
            for (int i = destination.Length - 1; i >= 0; i--)
            {
                destination[i] = current;
                current = current.Parent!;
            }
        }

        // Structural placement only. A renderer must additionally compare
        // resolved display labels, which can differ on the same placement.
        internal bool SamePlacement(Entry other)
        {
            if(Depth!=other.Depth)return false;
            Entry? left=this,right=other;
            while(left is not null&&right is not null)
            {
                if(!ReferenceEquals(left.Row.Source,right.Row.Source)||left.Row.Role!=right.Row.Role)return false;
                left=left.Parent;
                right=right.Parent;
            }
            return left is null&&right is null;
        }
    }

    private readonly Dictionary<ProjectedNode,Entry> entries=new(ReferenceEqualityComparer.Instance);
    internal RenderPathIndex(ProjectedNode? root)
    {
        if(root is null)return;
        var pending=new Stack<Entry>();
        pending.Push(new(root,null,0));
        while(pending.TryPop(out var entry))
        {
            entries.Add(entry.Row,entry);
            var children=entry.Row.ChildArray;
            for(int i=children.Length-1;i>=0;i--)
                pending.Push(new(children[i],entry,entry.Depth+1));
        }
    }

    internal Entry this[ProjectedNode row]=>entries[row];
}
