using System.Globalization;

namespace StructuralInspection.Tests;

// Test-only shorthands invoke the actual internal presentation implementation.
// No legacy compatibility API is added to the product.
internal static class PresentationTestHelpers
{
    internal static string RenderLabel(this PathSegment segment,CultureInfo? culture=null)
        => ProjectionPresentation.Name(segment,culture is null?PresentationContext.Current:PresentationContext.ForCulture(culture));
    internal static string RenderLabel(this PathSegment segment,PresentationContext context)
        => ProjectionPresentation.Name(segment,context);
    internal static string RenderValue(this InspectionNode.Scalar scalar,CultureInfo culture)
        => ProjectionPresentation.Value(scalar,PresentationContext.ForCulture(culture));
    internal static string RenderValue(this InspectionNode.Scalar scalar,PresentationContext context)
        => ProjectionPresentation.Value(scalar,context);
}
