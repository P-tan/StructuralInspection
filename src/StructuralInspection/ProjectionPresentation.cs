using System.Globalization;
using System.Text;

namespace StructuralInspection;

// Display is evaluated against an existing projection. Formatting callbacks
// are invoked only by the requested display operation.
internal static class ProjectionPresentation
{
    internal static string Name(ProjectedNode row, PresentationContext context)
    {
        var text = new StringBuilder();
        foreach (var part in row.Name)
            text.Append(part.Separator).Append(Name(part.Segment,context));
        return text.ToString();
    }

    internal static string Name(PathSegment segment, PresentationContext context) => segment switch
    {
        PathSegment.Member m => m.Label?.Invoke(context.UICulture) ?? m.OriginalName,
        PathSegment.Key k => Key(k,context),
        PathSegment.Index i => i.Position.ToString(context.Culture),
        _ => ""
    };

    // The member lookup reads the immutable original group, including rows
    // removed by projection. Missing and present-null have different results.
    internal static string? DisplayKey(ProjectedNode row, PresentationContext context)
    {
        var rule = row.DisplayKey;
        return rule?.Kind switch
        {
            DisplayKeyKind.SourceIndex => row.Origin.Index?.ToString(context.Culture),
            DisplayKeyKind.ProjectedIndex => row.Index?.ToString(context.Culture),
            DisplayKeyKind.Member => row.Origin.Node is InspectionNode.Group group
                ? group.Children.OfType<InspectionNode.Scalar>().FirstOrDefault(n =>
                    n.Segment is PathSegment.Member member && member.Id == rule.MemberId) is { } memberValue
                    ? Value(memberValue,context) : null : null,
            _ => Name(row,context)
        };
    }

    internal static string? Value(ProjectedNode row, PresentationContext context) =>
        row.Role switch
        {
            ProjectionRole.MapKey => Key((PathSegment.Key)row.Origin.Node.Segment,context),
            ProjectionRole.Node when row.Origin.Node is InspectionNode.Scalar scalar => Value(scalar,context),
            _ => null
        };

    internal static ScalarChangeDisplay? ChangeDisplay(Change change, PresentationContext context) =>
        change is Change.Modified { Before: InspectionNode.Scalar before, After: InspectionNode.Scalar after }
            ? new(Value(before,context),Value(after,context)) : null;

    internal static string Value(InspectionNode.Scalar scalar, PresentationContext context) =>
        Format(scalar.Value,scalar.Formatter,scalar.StandardFormatter,context);

    private static string Key(PathSegment.Key key, PresentationContext context) =>
        Format(key.Value,key.Formatter,key.StandardFormatter,context);

    private static string Format(object? value, Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? standard, PresentationContext context) =>
        formatter?.Invoke(value,context.Culture) ?? standard?.Invoke(value,context.UICulture) ??
        DisplayFormatting.Format(value,context.Culture);
}
