namespace StructuralInspection;

// Index the actual visible hierarchy of each side, not the original
// inspection path or the order of aligned comparison rows. No presentation
// callbacks are invoked until a renderer requests a visible label.
internal sealed class RenderPathIndex
{
    internal sealed record Entry(ProjectedNode Row,Entry? Parent,int Depth)
    {
        internal IEnumerable<ProjectedNode> Segments()
        {
            var stack=new Stack<ProjectedNode>();
            for(Entry? current=this;current is not null;current=current.Parent)
                if(current.Depth!=0)stack.Push(current.Row);
            return stack;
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
