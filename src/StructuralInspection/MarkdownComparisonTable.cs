using System.Globalization;
using static StructuralInspection.MarkdownCellEncoding;

namespace StructuralInspection;

internal static class MarkdownComparisonTable
{
    internal static void Write(ProjectedComparison comparison, TextWriter writer,
        PresentationContext context, PresentationConfiguration? before = null,
        PresentationConfiguration? after = null, int? maxDepth = 0,
        Func<string, CultureInfo, string?>? resolve = null)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(context);
        var labels = RenderLabelSet.FromCulture(context.UICulture, resolve);
        var selection = RenderSubtreeFilter.Select(comparison, maxDepth);
        var left = new RenderPathIndex(comparison.Before);
        var right = new RenderPathIndex(comparison.After);
        var rows = selection.Rows.Where(r => r.BeforeDepth != 0 && r.AfterDepth != 0 ||
            r.Before?.DirectChange is not null || r.After?.DirectChange is not null ||
            r.Before?.Origin.Node is InspectionNode.Scalar || r.After?.Origin.Node is InspectionNode.Scalar).ToArray();
        var omitted = selection.OmittedEvents.ToHashSet(ReferenceEqualityComparer.Instance);
        var summary = RenderEventSummary.Create(comparison, rows);
        if (rows.Length == 0)
            writer.WriteLine(Escape(labels[comparison.Changes.Count == 0 ? RenderLabel.NoChanges : RenderLabel.NoVisibleRows]));
        else
        {
            writer.WriteLine($"| {Escape(labels[RenderLabel.Item])} | {Escape(labels[RenderLabel.Before])} | {Escape(labels[RenderLabel.After])} | {Escape(labels[RenderLabel.Change])} |");
            writer.WriteLine("| --- | --- | --- | --- |");
            foreach (var row in rows)
            {
                var b = row.Before is { } bn ? left[bn] : null;
                var a = row.After is { } an ? right[an] : null;
                string? bp = b is null ? null : Path(b, before);
                string? ap = a is null ? null : Path(a, after);
                string name = b is not null && a is not null && (!b.SamePlacement(a) || bp != ap)
                    ? string.Format(context.Culture, labels[RenderLabel.PathTransitionFormat],
                        labels[RenderLabel.Before], bp, labels[RenderLabel.After], ap)
                    : ap ?? bp ?? labels[RenderLabel.Root];
                var pair = RenderCellPair.From(row, context, before, after);
                var direct = row.After?.DirectChange ?? row.Before?.DirectChange;
                var source = (row.After ?? row.Before)!;
                string status = direct switch
                {
                    Change.Added => labels[RenderLabel.Added],
                    Change.Removed => labels[RenderLabel.Removed],
                    Change.Modified => labels[RenderLabel.Modified],
                    Change.Reordered => labels[RenderLabel.Reordered],
                    _ when source.Source.RelatedChange is null && source.Role == ProjectionRole.Node
                        => labels[RenderLabel.Unchanged],
                    _ => ""
                };
                if (pair.HasDisplayCollision) status += $" ({labels[RenderLabel.DisplayCollision]})";
                if (direct is not null && omitted.Remove(direct)) status += $" ({labels[RenderLabel.Collapsed]})";
                writer.WriteLine($"| {Escape(name)} | {Cell(pair.Before)} | {Cell(pair.After)} | {Escape(status)} |");
            }
        }
        // A blank line terminates the GFM table before the footer paragraphs.
        if (rows.Length > 0 && (omitted.Count > 0 || summary.Hidden > 0 || summary.Partial > 0 || summary.UnrepresentedVisible > 0))
            writer.WriteLine();
        Note(RenderLabel.CollapsedEventsFormat, omitted.Count);
        Note(RenderLabel.HiddenChangesFormat, summary.Hidden);
        Note(RenderLabel.PartiallyVisibleChangesFormat, summary.Partial);
        Note(RenderLabel.UnrepresentedChangesFormat, summary.UnrepresentedVisible);

        void Note(RenderLabel format, int count)
        {
            if (count > 0) writer.WriteLine(Escape(string.Format(context.Culture, labels[format], count)));
        }

        string Path(RenderPathIndex.Entry entry, PresentationConfiguration? config)
        {
            if (entry.Depth == 0) return labels[RenderLabel.Root];
            return string.Join(" / ", entry.Segments().Select(row =>
                row.Origin.Node.Segment is PathSegment.Key or PathSegment.Index
                    ? row.GetDisplayKey(context, config) ?? row.GetDisplayName(context, config)
                    : row.GetDisplayName(context, config)));
        }

        string Cell(RenderCell cell)
        {
            string text = Escape(cell.Text ?? "");
            if (cell.Kind == RenderCellKind.Value) return text;
            var label = cell.Kind switch
            {
                RenderCellKind.Null => RenderLabel.Null,
                RenderCellKind.EmptyString => RenderLabel.EmptyString,
                RenderCellKind.Group => RenderLabel.Group,
                RenderCellKind.EmptyGroup => RenderLabel.EmptyGroup,
                RenderCellKind.Missing => RenderLabel.Missing,
                RenderCellKind.NotProjected => RenderLabel.NotProjected,
                _ => throw new InvalidOperationException("Unknown render state.")
            };
            var state = Escape(labels[label]);
            return text.Length == 0 ? $"*{state}*" : $"{text} (*{state}*)";
        }
    }
}
