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
        var comparison = Root("<before>").CompareStructure(Root("&after")).Project(changesOnly: false);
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

    [Theory]
    [InlineData("Flat", false)]
    [InlineData("Flat", true)]
    [InlineData("Tree", false)]
    [InlineData("Tree", true)]
    [InlineData("Grouped", false)]
    [InlineData("Grouped", true)]
    public void Asymmetric_map_entries_keep_one_change_and_render_both_original_paths(string layout, bool inline)
    {
        var before = new V3PresentationCollections(new Dictionary<string, int> { ["A<&"] = 101 }, [], []);
        var after = new V3PresentationCollections(new Dictionary<string, int> { ["A<&"] = 202 }, [], []);
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x => x.Map).AsEntries();
        var view = before.CompareStructure(after).Project(null, builder.Build());
        var settings = new RenderConfiguration
        {
            Layout = Layout(layout),
            ValueLayout = inline ? new ComparisonValueLayout.Inline() : new ComparisonValueLayout.SideBySide(),
            Labels = _ => new() { Modified = "modified-marker" }
        };
        using var writer = new StringWriter();
        view.WriteHtml(writer, Context, settings);
        var result = Read(writer);
        Assert.Contains("A<&", result.Value);
        var changed = Assert.Single(result.Descendants("tr"), row => row.Value.Contains("modified-marker"));
        Assert.Contains("101", changed.Value);
        Assert.Contains("202", changed.Value);
        Assert.Equal("row", Assert.Single(changed.Elements("th")).Attribute("scope")!.Value);
        Assert.All(result.Descendants("table"), table =>
        {
            var headers = table.Elements("thead").Elements("tr").Elements("th").ToArray();
            Assert.NotEmpty(headers);
            Assert.All(headers, th => Assert.Equal("col", th.Attribute("scope")!.Value));
        });
        var markdown = view.RenderMarkdown(Context, settings);
        Assert.Equal(2, markdown.Split("modified-marker").Length);
        Assert.Contains("101", markdown);
        Assert.Contains("202", markdown);
        Assert.Single(view.Changes);
    }

    [Theory]
    [InlineData("Flat")]
    [InlineData("Tree")]
    [InlineData("Grouped")]
    public void Omitted_leaves_do_not_trigger_formatting_in_either_output(string layout)
    {
        var before = new Node.Group(Segment.Root.Instance, GroupKind.Object, []);
        var child = new Node.Group(new Segment.Member("Inner"), GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Private"), 99)]);
        var after = new Node.Group(Segment.Root.Instance, GroupKind.Object,
            [new Node.Group(new Segment.Member("Outer"), GroupKind.Object, [child])]);
        var view = before.CompareStructure(after).Project();
        var builder = PresentationConfiguration.CreateBuilder();
        int calls = 0;
        builder.For<int>().Formatter((_, _) => { calls++; return "sensitive"; });
        foreach (var expansion in new SubtreeExpansion[] { new SubtreeExpansion.Collapsed(), new SubtreeExpansion.DepthLimited(1) })
        {
            var settings = new RenderConfiguration
            {
                Layout = Layout(layout),
                Presentation = builder.Build(),
                ChangedSubtrees = expansion
            };
            Assert.DoesNotContain("sensitive", view.RenderHtml(Context, settings));
            Assert.DoesNotContain("sensitive", view.RenderMarkdown(Context, settings));
        }
        Assert.Equal(0, calls);
        Assert.Single(view.Changes);
    }
}
