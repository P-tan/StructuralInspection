using System.Globalization;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V4MarkdownLayoutTests
{
    private static RenderLayout Layout(string name) => name switch
    {
        "Tree" => new RenderLayout.Tree(),
        "Grouped" => new RenderLayout.Grouped(),
        "Flat" => new RenderLayout.Flat(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static readonly PresentationContext Context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);

    private static Node.Group Root(string text) => new(Segment.Root.Instance, GroupKind.Object,
        [new Node.Group(new Segment.Member("Outer"), GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Leaf"), text)]),
         Node.Scalar.Create(new Segment.Member("Tail"), 7)]);

    [Theory]
    [InlineData("Flat", "| Outer / Leaf | a&#124;b |", "| Tail | 7 |")]
    [InlineData("Tree", "- Outer — *Group*\n  - Leaf — a&#124;b", "- Tail — 7")]
    [InlineData("Grouped", "### Outer\n\n| Item | Value |", "### Root\n\n| Item | Value |")]
    public void Single_projection_uses_visible_structure(string layout, string first, string last)
    {
        using var writer = new StringWriter { NewLine = "\n" };
        Root("a|b").Project()!.WriteMarkdown(writer, Context, new() { Layout = Layout(layout) });
        var text = writer.ToString();
        Assert.Contains(first, text);
        Assert.Contains(last, text);
        Assert.Equal(1, text.Split("a&#124;b").Length - 1);
    }

    [Theory]
    [InlineData("Flat", false)]
    [InlineData("Flat", true)]
    [InlineData("Tree", false)]
    [InlineData("Tree", true)]
    [InlineData("Grouped", false)]
    [InlineData("Grouped", true)]
    public void Comparison_keeps_both_values_and_original_event(string layout, bool inline)
    {
        var view = Root("before").CompareStructure(Root("after")).Project(changesOnly: false);
        var change = Assert.Single(view.Changes).Change;
        using var writer = new StringWriter { NewLine = "\n" };
        view.WriteMarkdown(writer, Context, new()
        {
            Layout = Layout(layout),
            ValueLayout = inline ? new ComparisonValueLayout.Inline() : new ComparisonValueLayout.SideBySide(),
            Labels = _ => new() { InlineSeparator = "|" }
        });
        var text = writer.ToString();
        Assert.Contains(inline ? "| Item | Value | Change |" : "| Item | Before | After | Change |", text);
        Assert.Contains(inline ? "before &#124; after | Modified" : "before | after | Modified", text);
        Assert.Contains(layout switch
        {
            "Flat" => "| Outer / Leaf |",
            "Tree" => "| &#160;&#160;Leaf |",
            _ => "| Leaf |"
        }, text);
        if (layout == "Grouped")
        {
            Assert.StartsWith("### Outer\n", text);
            Assert.Contains("\n\n### Root\n", text);
        }
        Assert.Same(change, Assert.Single(view.Changes).Change);
    }

    [Fact]
    public void Entry_key_and_value_have_separate_paths_and_names()
    {
        var before = new V3PresentationCollections(new Dictionary<string,int> { ["K"] = 1 }, [], []);
        var after = new V3PresentationCollections(new Dictionary<string,int> { ["K"] = 2 }, [], []);
        var builder = ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x => x.Map).AsEntries();
        using var writer = new StringWriter();
        before.CompareStructure(after).Project(null, builder.Build()).WriteMarkdown(writer, Context);
        var text = writer.ToString();
        Assert.Contains("Map / 0 / Key | *Not projected* | K |", text);
        Assert.Contains("Before: Map / K → After: Map / 0 / Value | 1 | 2 | Modified", text);
    }

    [Fact]
    public void Empty_root_is_preserved_and_invalid_depth_fails_before_output()
    {
        var empty = new Node.Group(Segment.Root.Instance, GroupKind.Object, []).Project()!;
        using var writer = new StringWriter();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            empty.WriteMarkdown(writer, Context, new() { Layout = new RenderLayout.Grouped { Depth = 0 } }));
        Assert.Empty(writer.ToString());
        empty.WriteMarkdown(writer, Context);
        Assert.Contains("Root — *Empty group*", writer.ToString());
    }
}
