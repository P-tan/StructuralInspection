using System.Globalization;
using System.Xml.Linq;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V4HtmlReportTests
{
    private static RenderLayout Layout(string name) => name switch
    {
        "Tree" => new RenderLayout.Tree(),
        "Grouped" => new RenderLayout.Grouped(),
        "Flat" => new RenderLayout.Flat(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static readonly PresentationContext Context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    private static Node.Group Root(string value) => new(Segment.Root.Instance, GroupKind.Object,
        [new Node.Group(new Segment.Member("<Outer>"), GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Leaf"), value)]),
         Node.Scalar.Create<string?>(new Segment.Member("Tail"), null)]);

    private static XElement Read(StringWriter writer) =>
        XElement.Parse("<section>" + writer.ToString().Replace("&#160;", " ") + "</section>");

    [Theory]
    [InlineData("Flat")]
    [InlineData("Tree")]
    [InlineData("Grouped")]
    public void Single_structure_preserves_nesting_and_escapes_values(string layout)
    {
        using var writer = new StringWriter();
        Root("one\n<script>two</script>").Project()!.WriteHtml(writer, Context, new() { Layout = Layout(layout) });
        var result = Read(writer);
        Assert.Empty(result.Descendants("script"));
        Assert.Single(result.Descendants("br"));
        Assert.Contains("<script>two</script>", result.Value);
        Assert.Contains("<Outer>", result.Value);
        if (layout == "Tree")
        {
            var items = Assert.Single(result.Elements("ul")).Elements("li").ToArray();
            Assert.Equal(2, items.Length);
            Assert.Single(items[0].Elements("ul").Elements("li"));
            Assert.Empty(items[1].Elements("ul"));
        }
        else
        {
            Assert.Equal(layout == "Grouped" ? 2 : 1, result.Elements("table").Count());
            Assert.Equal(3, result.Descendants("tbody").Elements("tr").Count());
        }
    }

    [Theory]
    [InlineData("Flat", false)]
    [InlineData("Flat", true)]
    [InlineData("Tree", false)]
    [InlineData("Tree", true)]
    [InlineData("Grouped", false)]
    [InlineData("Grouped", true)]
    public void Html_uses_scoped_headers_and_shared_change_semantics(string layout, bool inline)
    {
        var comparison = Root("<before>").Compare(Root("&after")).Project(changesOnly: false);
        using var writer = new StringWriter();
        comparison.WriteHtml(writer, Context, new()
        {
            Layout = Layout(layout),
            ValueLayout = inline ? new ComparisonValueLayout.Inline() : new ComparisonValueLayout.SideBySide(),
            Labels = _ => new() { Modified = "<b>changed</b>" }
        });
        var result = Read(writer);
        Assert.Empty(result.Descendants("b"));
        var changed = Assert.Single(result.Descendants("tr"), row => row.Value.Contains("<b>changed</b>"));
        Assert.Contains("<before>", changed.Value);
        Assert.Contains("&after", changed.Value);
        Assert.Equal(inline ? 2 : 3, changed.Elements("td").Count());
        Assert.Equal("row", Assert.Single(changed.Elements("th")).Attribute("scope")!.Value);
        Assert.All(result.Descendants("thead").Descendants("th"),
            th => Assert.Equal("col", th.Attribute("scope")!.Value));
        Assert.Single(comparison.Changes);
    }
}
