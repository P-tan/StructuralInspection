using System.Globalization;

namespace StructuralInspection;

// First internal medium integration: flat, side-by-side, English labels.
// Resource resolution and other layouts are deliberately separate work.
internal static class MarkdownComparisonTable
{
    internal static void Write(ProjectedComparison comparison,TextWriter writer,
        PresentationContext context,PresentationConfiguration? before=null,
        PresentationConfiguration? after=null,int? maxDepth=0)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(context);
        var selection=RenderSubtreeFilter.Select(comparison,maxDepth);
        var left=new RenderPathIndex(comparison.Before);
        var right=new RenderPathIndex(comparison.After);
        var rows=selection.Rows.Where(r=>r.BeforeDepth!=0&&r.AfterDepth!=0||
            r.Before?.DirectChange is not null||r.After?.DirectChange is not null||
            r.Before?.Origin.Node is InspectionNode.Scalar||r.After?.Origin.Node is InspectionNode.Scalar).ToArray();
        var omitted=selection.OmittedEvents.ToHashSet(ReferenceEqualityComparer.Instance);
        var summary=RenderEventSummary.Create(comparison,rows);
        if(rows.Length==0)writer.WriteLine(comparison.Changes.Count==0?"No changes.":"No visible rows.");
        else
        {
            writer.WriteLine("| Item | Before | After | Change |");
            writer.WriteLine("| --- | --- | --- | --- |");
            foreach(var row in rows)
            {
                var b=row.Before is {} bn?left[bn]:null;
                var a=row.After is {} an?right[an]:null;
                string? bp=b is null?null:Path(b,context,before);
                string? ap=a is null?null:Path(a,context,after);
                string name=b is not null&&a is not null&&(!b.SamePlacement(a)||bp!=ap)
                    ?"Before: "+bp+" → After: "+ap:ap??bp??"Root";
                var pair=RenderCellPair.From(row,context,before,after);
                var direct=row.After?.DirectChange??row.Before?.DirectChange;
                var related=(row.After??row.Before)!.Source.RelatedChange;
                string status=direct switch
                {
                    Change.Added=>"Added",Change.Removed=>"Removed",Change.Modified=>"Modified",
                    Change.Reordered=>"Reordered",_=>related is null&&
                        (row.After??row.Before)!.Role==ProjectionRole.Node?"Unchanged":""
                };
                if(pair.HasDisplayCollision)status+=" (same display)";
                if(direct is not null&&omitted.Remove(direct))status+=" (collapsed)";
                writer.WriteLine($"| {MarkdownCellEncoding.Escape(name)} | {Cell(pair.Before)} | {Cell(pair.After)} | {MarkdownCellEncoding.Escape(status)} |");
            }
        }
        // A blank line terminates the GFM table before the footer paragraphs.
        if(rows.Length>0&&(omitted.Count>0||summary.Hidden>0||summary.Partial>0||summary.UnrepresentedVisible>0))
            writer.WriteLine();
        if(omitted.Count>0)Note("Collapsed events",omitted.Count);
        if(summary.Hidden>0)Note("Hidden changes",summary.Hidden);
        if(summary.Partial>0)Note("Partially visible changes",summary.Partial);
        if(summary.UnrepresentedVisible>0)Note("Unrepresented changes",summary.UnrepresentedVisible);
        void Note(string label,int count)=>writer.WriteLine(label+": "+count.ToString(context.Culture));
    }

    private static string Path(RenderPathIndex.Entry entry,PresentationContext context,PresentationConfiguration? config)
    {
        if(entry.Depth==0)return "Root";
        return string.Join(" / ",entry.Segments().Select(row=>
            row.Origin.Node.Segment is PathSegment.Key or PathSegment.Index
                ?row.GetDisplayKey(context,config)??row.GetDisplayName(context,config)
                :row.GetDisplayName(context,config)));
    }

    private static string Cell(RenderCell cell)
    {
        string text=MarkdownCellEncoding.Escape(cell.Text??"");
        string state=cell.Kind switch
        {
            RenderCellKind.Value=>"",RenderCellKind.Null=>"Null",RenderCellKind.EmptyString=>"Empty string",
            RenderCellKind.Group=>"Group",RenderCellKind.EmptyGroup=>"Empty group",RenderCellKind.Missing=>"Missing",
            RenderCellKind.NotProjected=>"Not projected",_=>throw new InvalidOperationException("Unknown render state.")
        };
        return state.Length==0?text:text.Length==0?"*"+state+"*":text+" (*"+state+"*)";
    }
}
