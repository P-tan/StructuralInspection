using System.Globalization;
using System.Text;

namespace StructuralInspection;

// Display is evaluated against an existing projection. Formatting callbacks
// are invoked only by the requested display operation.
internal static class ProjectionPresentation
{
    internal static string GetDisplayName(this ProjectedNode row,PresentationContext context,
        PresentationOptions? options=null)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(context);
        return Name(row,context,options?.Rules);
    }

    internal static string? GetDisplayValue(this ProjectedNode row,PresentationContext context,
        PresentationOptions? options=null)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(context);
        return Value(row,context,options?.Rules);
    }

    internal static string? GetDisplayKey(this ProjectedNode row,PresentationContext context,
        PresentationOptions? options=null)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(context);
        return DisplayKey(row,context,options?.Rules);
    }

    internal static ScalarChangeDisplay? GetChangeDisplay(this ProjectedNode row,PresentationContext context,
        PresentationOptions? options=null)
        =>row.GetChangeDisplay(context,options,options);

    internal static ScalarChangeDisplay? GetChangeDisplay(this ProjectedNode row,PresentationContext context,
        PresentationOptions? beforeOptions,PresentationOptions? afterOptions)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(context);
        return row.Role==ProjectionRole.Node
            ? ChangeDisplay(row.Source,context,beforeOptions?.Rules,afterOptions?.Rules)
            : null;
    }

    internal static string Name(ProjectedNode row, PresentationContext context, PresentationRules? rules = null)
    {
        var text = new StringBuilder();
        foreach (var part in row.Name)
            text.Append(part.Separator).Append(rules is null ? Name(part.Segment,context) : Name(part.Origin,context,rules));
        return text.ToString();
    }

    private static string Name(ProjectionOrigin origin,PresentationContext context,PresentationRules rules)
    {
        var segment=origin.Node.Segment;
        var rule=rules.Resolve(origin,key:segment is PathSegment.Key);
        var label=rule.Label?.Invoke(context.UICulture);
        if (label is not null) return label;
        return segment switch
        {
            PathSegment.Member member => (rule.UseDefaultLabel != false ? member.Label?.Invoke(context.UICulture) : null) ?? member.OriginalName,
            PathSegment.Key k => Key(k,context,rule),
            _ => Name(segment,context)
        };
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
    internal static string? DisplayKey(ProjectedNode row, PresentationContext context, PresentationRules? rules = null)
    {
        var rule = row.DisplayKey;
        return rule?.Kind switch
        {
            DisplayKeyKind.SourceIndex => row.Origin.Index?.ToString(context.Culture),
            DisplayKeyKind.ProjectedIndex => row.Index?.ToString(context.Culture),
            DisplayKeyKind.Member => row.Origin.Node is InspectionNode.Group group
                ? group.Children.OfType<InspectionNode.Scalar>().FirstOrDefault(n =>
                    n.Segment is PathSegment.Member member && member.Id == rule.MemberId) is { } memberValue
                    ? ValueAt(memberValue,new(memberValue,row.Origin.Path.Append(memberValue.Segment),null),context,rules) : null : null,
            _ => Name(row,context,rules)
        };
    }

    internal static string? Value(ProjectedNode row, PresentationContext context, PresentationRules? rules = null) =>
        row.Role switch
        {
            ProjectionRole.MapKey when row.Origin.Node.Segment is PathSegment.Key key =>
                Key(key,context,rules?.Resolve(row.Origin,key:true)),
            ProjectionRole.Node when row.Origin.Node is InspectionNode.Scalar scalar =>
                ValueAt(scalar,row.Origin,context,rules),
            _ => null
        };

    private static string ValueAt(InspectionNode.Scalar scalar,ProjectionOrigin origin,
        PresentationContext context,PresentationRules? rules) =>
        Format(scalar.Value,scalar.Formatter,scalar.StandardFormatter,context,rules?.Resolve(origin));

    // Unlike Change.Path, a matched source preserves the actual path on each
    // side, including ancestors whose equivalent keys have different spellings.
    internal static ScalarChangeDisplay? ChangeDisplay(ProjectionSource source,PresentationContext context,
        PresentationRules? beforeRules,PresentationRules? afterRules) =>
        source.DirectChange is Change.Modified { Before: InspectionNode.Scalar before, After: InspectionNode.Scalar after }
            ? new(ValueAt(before,new(before,source.BeforePath!,source.BeforeIndex),context,beforeRules),
                ValueAt(after,new(after,source.AfterPath!,source.AfterIndex),context,afterRules))
            : null;

    internal static ScalarChangeDisplay? ChangeDisplay(Change change, PresentationContext context) =>
        change is Change.Modified { Before: InspectionNode.Scalar before, After: InspectionNode.Scalar after }
            ? new(Value(before,context),Value(after,context)) : null;

    internal static string Value(InspectionNode.Scalar scalar, PresentationContext context) =>
        Format(scalar.Value,scalar.Formatter,scalar.StandardFormatter,context);

    private static string Key(PathSegment.Key key, PresentationContext context,PresentationOverride? rule = null) =>
        Format(key.Value,key.Formatter,key.StandardFormatter,context,rule);

    private static string Format(object? value, Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? standard, PresentationContext context,PresentationOverride? rule = null) =>
        rule?.Formatter?.Invoke(value,context.Culture) ??
        (rule?.UseDefaultFormatter != false
            ? formatter?.Invoke(value,context.Culture) ?? standard?.Invoke(value,context.UICulture)
            : null) ?? DisplayFormatting.Format(value,context.Culture);
}
