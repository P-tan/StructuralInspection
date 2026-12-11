namespace StructuralInspection;

// Count original events, not projection rows. A direct event can appear on
// both sides, or not be represented at all after flattening/collapse.
internal readonly record struct RenderEventSummary(int Total,int Hidden,int Partial,int UnrepresentedVisible)
{
    internal static RenderEventSummary Create(ProjectedComparison comparison,IEnumerable<ComparisonRow> renderedRows)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(renderedRows);
        var represented=new HashSet<Change>(ReferenceEqualityComparer.Instance);
        foreach(var row in renderedRows)
        {
            if(row.Before?.DirectChange is {} before)represented.Add(before);
            if(row.After?.DirectChange is {} after)represented.Add(after);
        }
        int hidden=0,partial=0,unrepresented=0;
        foreach(var (change,visibility) in comparison.Changes)
        {
            switch(visibility)
            {
                case ProjectionVisibility.Hidden: hidden++;break;
                case ProjectionVisibility.PartiallyVisible: partial++;break;
                case ProjectionVisibility.Visible:
                    if(!represented.Contains(change))unrepresented++;
                    break;
                default: throw new InvalidOperationException("Unknown event visibility.");
            }
        }
        return new(comparison.Changes.Count,hidden,partial,unrepresented);
    }
}
