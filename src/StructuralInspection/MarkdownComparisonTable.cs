using System.Globalization;
using static StructuralInspection.MarkdownCellEncoding;

namespace StructuralInspection;

internal static class MarkdownComparisonTable
{
    internal static void Write(ProjectedNode root, TextWriter writer, PresentationContext context,
        PresentationConfiguration? configuration = null, RenderLayout layout = RenderLayout.Tree,
        int groupDepth = 1, Func<string, CultureInfo, string?>? resolve = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        var output = new Output(writer, context, layout, groupDepth, resolve);
        var paths = new RenderPaths(root, context, configuration, output.Labels);
        foreach (var (node, depth) in root.EnumerateRows())
        {
            if (depth == 0 && !node.ChildArray.IsEmpty && node.Origin.Node is InspectionNode.Group) continue;
            string name = output.Name(paths, paths[node]);
            string value = output.Cell(RenderCell.From(node, node.Origin.Node, context, configuration));
            if (layout == RenderLayout.Tree)
                writer.WriteLine($"{new string(' ', 2 * Math.Max(0, depth - 1))}- {name} — {value}");
            else
                writer.WriteLine($"| {name} | {value} |");
        }
    }

    internal static void Write(ProjectedComparison comparison, TextWriter writer,
        PresentationContext context, PresentationConfiguration? before = null,
        PresentationConfiguration? after = null, int? maxDepth = 0,
        Func<string, CultureInfo, string?>? resolve = null,
        RenderLayout layout = RenderLayout.Flat, bool inline = false, int groupDepth = 1,
        ComparisonRowOrder order = ComparisonRowOrder.After)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        var output = new Output(writer, context, layout, groupDepth, resolve, comparison: true, inline: inline);
        var labels = output.Labels;
        var selection = RenderSubtreeFilter.Select(comparison, maxDepth, order);
        var left = new RenderPaths(comparison.Before, context, before, labels);
        var right = new RenderPaths(comparison.After, context, after, labels);
        var rows = selection.Rows.Where(r => r.BeforeDepth != 0 && r.AfterDepth != 0 ||
            r.Before?.DirectChange is not null || r.After?.DirectChange is not null ||
            r.Before?.Origin.Node is InspectionNode.Scalar || r.After?.Origin.Node is InspectionNode.Scalar).ToArray();
        var omitted = selection.OmittedEvents.ToHashSet(ReferenceEqualityComparer.Instance);
        var summary = RenderEventSummary.Create(comparison, rows);
        if (rows.Length == 0)
            writer.WriteLine(Escape(labels[comparison.Changes.Count == 0 ? RenderLabel.NoChanges : RenderLabel.NoVisibleRows]));
        foreach (var row in rows)
        {
            var b = row.Before is { } bn ? left[bn] : null;
            var a = row.After is { } an ? right[an] : null;
            string? transition = null;
            if (b is not null && a is not null)
            {
                var bp = left.Path(b);
                var ap = right.Path(a);
                if (!b.SamePlacement(a) || bp != ap)
                    transition = string.Format(context.Culture, labels[RenderLabel.PathTransitionFormat],
                        labels[RenderLabel.Before], bp, labels[RenderLabel.After], ap);
            }
            bool useLeft = a is null || (order == ComparisonRowOrder.Before && b is not null);
            string name = useLeft ? output.Name(left, b!, transition) : output.Name(right, a!, transition);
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
            var separator = inline ? Escape(labels[RenderLabel.InlineSeparator]) : "|";
            writer.WriteLine($"| {name} | {output.Cell(pair.Before)} {separator} {output.Cell(pair.After)} | {Escape(status)} |");
        }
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
    }

    private sealed class Output
    {
        private readonly TextWriter writer;
        private readonly RenderLayout layout;
        private readonly int groupDepth;
        private readonly bool comparison;
        private readonly bool inline;
        private ProjectedNode? currentGroup;
        private bool started;
        internal RenderLabelSet Labels { get; }

        internal Output(TextWriter writer, PresentationContext context, RenderLayout layout, int groupDepth,
            Func<string, CultureInfo, string?>? resolve, bool comparison = false, bool inline = false)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(context);
            if (!Enum.IsDefined(layout)) throw new ArgumentOutOfRangeException(nameof(layout));
            if (layout == RenderLayout.Grouped && groupDepth < 1) throw new ArgumentOutOfRangeException(nameof(groupDepth));
            this.writer = writer;
            this.layout = layout;
            this.groupDepth = groupDepth;
            this.comparison = comparison;
            this.inline = inline;
            Labels = RenderLabelSet.FromCulture(context.UICulture, resolve);
        }

        internal string Name(RenderPaths paths, RenderPathIndex.Entry entry, string? transition = null)
        {
            int skip = 0;
            if (layout == RenderLayout.Grouped)
            {
                var group = RenderPaths.Group(entry, groupDepth);
                if (!ReferenceEquals(currentGroup, group.Row))
                {
                    if (started) writer.WriteLine();
                    writer.WriteLine($"### {Escape(paths.Path(group))}");
                    writer.WriteLine();
                    Header();
                    currentGroup = group.Row;
                }
                skip = group.Depth;
            }
            else if (!started && (comparison || layout != RenderLayout.Tree)) Header();
            if (layout == RenderLayout.Tree) skip = entry.Depth;
            string name = Escape(transition ?? paths.Path(entry, skip));
            if (layout == RenderLayout.Tree && comparison && entry.Depth > 1)
                return string.Concat(Enumerable.Repeat("&#160;&#160;", entry.Depth - 1)) + name;
            return name;
        }

        private void Header()
        {
            string Label(RenderLabel key) => Escape(Labels[key]);
            var item = Label(RenderLabel.Item);
            var value = Label(RenderLabel.Value);
            var change = Label(RenderLabel.Change);
            if (!comparison)
            {
                writer.WriteLine($"| {item} | {value} |");
                writer.WriteLine("| --- | --- |");
            }
            else if (inline)
            {
                writer.WriteLine($"| {item} | {value} | {change} |");
                writer.WriteLine("| --- | --- | --- |");
            }
            else
            {
                writer.WriteLine($"| {item} | {Label(RenderLabel.Before)} | {Label(RenderLabel.After)} | {change} |");
                writer.WriteLine("| --- | --- | --- | --- |");
            }
            started = true;
        }

        internal string Cell(RenderCell cell)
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
            var state = Escape(Labels[label]);
            return text.Length == 0 ? $"*{state}*" : $"{text} (*{state}*)";
        }
    }
}
