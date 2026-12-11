using System.Globalization;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V4PublicReportTests
{
    private static readonly PresentationContext Context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);

    [Fact]
    public void References_preserve_ordinal_identity_across_catalogs()
    {
        var id = new FieldId("Area");
        var first = new FieldReference(new("report"), id);
        var copy = new FieldReference(new("report"), new("Area"));
        Assert.Equal(first, copy);
        Assert.Equal(first.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(first, new FieldReference(new("Report"), id));
        Assert.NotEqual(first, new FieldReference(first.CatalogId, new("area")));
        Assert.NotEqual(new FieldId("é"), new FieldId("e\u0301"));
        Assert.Throws<ArgumentException>(() => new FieldId(" "));
        Assert.Throws<ArgumentException>(() => new CatalogId(""));
        Assert.Throws<ArgumentNullException>(() => new FieldReference(null!, id));
        Assert.Throws<ArgumentNullException>(() => new FieldReference(first.CatalogId, null!));
    }

    [Fact]
    public void Writers_share_the_projection_and_resolve_each_configuration_once_per_output()
    {
        var root = new Node.Group(Segment.Root.Instance, GroupKind.Object,
            [new Node.Group(new Segment.Member("A"), GroupKind.Object,
                [Node.Scalar.Create(new Segment.Member("B"), 10)])]);
        var projected = root.Project()!;
        int paths = 0, labels = 0;
        var configuration = new RenderConfiguration
        {
            Layout = new RenderLayout.Flat(),
            Labels = c => { labels++; return RenderLabelSet.FromCulture(c) with { Item = "Field" }; },
            PathFormat = c =>
            {
                paths++;
                Assert.Equal(Context.UICulture, c);
                return new() { Separator = ".", SegmentPrefix = "(", SegmentSuffix = ")" };
            }
        };
        using var writer = new StringWriter { NewLine = "\r\n" };
        projected.WriteMarkdown(writer, Context, configuration);
        Assert.Equal(1, paths);
        Assert.Equal(1, labels);
        Assert.Contains("| (A).(B) | 10 |\r\n", writer.ToString());
        Assert.Equal(writer.ToString().ReplaceLineEndings("\n"), root.RenderMarkdown(Context, configuration));
        Assert.Equal(root.RenderHtml(Context, configuration), projected.RenderHtml(Context, configuration));
        Assert.Equal(4, paths);
        Assert.Equal(4, labels);
        var leaf = projected.RenderMarkdown(Context, new() { Layout = new RenderLayout.Flat { UseFullPath = false } });
        Assert.Contains("| B | 10 |", leaf);
        writer.Write("still open");
    }

    [Fact]
    public void Invalid_factories_and_depth_fail_before_output()
    {
        var root = new V3PresentationSample(1).Inspect().Project()!;
        using var writer = new StringWriter();
        Assert.Throws<ArgumentException>(() => root.WriteHtml(writer, Context, new() { Labels = _ => null! }));
        Assert.Throws<ArgumentException>(() => root.WriteHtml(writer, Context, new() { PathFormat = _ => null! }));
        Assert.Throws<FormatException>(() => root.WriteMarkdown(writer, Context,
            new() { Labels = _ => new() { OtherPathFormat = "{0}" } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SubtreeExpansion.DepthLimited(0));
        Assert.Empty(writer.ToString());
    }
}
