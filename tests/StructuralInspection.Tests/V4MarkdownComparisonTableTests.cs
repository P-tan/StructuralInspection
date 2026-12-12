using System.Globalization;
using Xunit;
using Node=StructuralInspection.InspectionNode;
using Segment=StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V4MarkdownComparisonTableTests
{
    private static readonly PresentationContext Context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    private static Node Value<T>(string id,T value)=>Node.Scalar.Create(new Segment.Member(id),value);
    private static Node.Group Root(params Node[] children)=>new(Segment.Root.Instance,GroupKind.Object,[..children]);
    private static string Render(ProjectedComparison view,PresentationConfiguration? before=null,PresentationConfiguration? after=null,int? depth=0)
    {
        using var writer=new StringWriter(CultureInfo.InvariantCulture){NewLine="\n"};
        view.WriteMarkdown(writer, Context, new()
        {
            BeforePresentation = before,
            AfterPresentation = after,
            ChangedSubtrees = depth switch
            {
                null => new SubtreeExpansion.Expanded(),
                0 => new SubtreeExpansion.Collapsed(),
                _ => new SubtreeExpansion.DepthLimited(depth.Value)
            }
        });
        writer.Write("");
        return writer.ToString();
    }

    private sealed class ExternalWriter : StringWriter
    {
        public List<string?> Lines { get; } = [];

        public override void WriteLine(string? value)
        {
            Lines.Add(value);
            base.WriteLine(value);
        }
    }

    [Fact]
    public void External_writers_keep_complete_markdown_rows_and_the_same_escaped_output()
    {
        var view = Root(Value("A", "x|y")).CompareStructure(Root(Value("A", "<z>"))).Project();
        using var markdown = new ExternalWriter { NewLine = "\n" };
        view.WriteMarkdown(markdown, Context);
        Assert.Contains("| A | x&#124;y | &#60;z&#62; | Modified |", markdown.Lines);
        Assert.Equal(view.RenderMarkdown(Context), markdown.ToString());
        using var html = new ExternalWriter { NewLine = "\n" };
        view.WriteHtml(html, Context);
        Assert.Equal(view.RenderHtml(Context), html.ToString());
    }

    [Fact]
    public void Deep_then_short_paths_use_only_current_segments_and_current_output_format()
    {
        static Node.Group Input(int value)
        {
            Node child = Value("Leaf", value);
            foreach (var name in new[] { "E", "D", "C", "B", "A" })
                child = new Node.Group(new Segment.Member(name), GroupKind.Object, [child]);
            return Root(child, new Node.Group(new Segment.Member("Next"), GroupKind.Object,
                [Value("End", value)]));
        }

        var view = Input(1).CompareStructure(Input(2)).Project();
        var markdown = view.RenderMarkdown(Context, new()
        {
            PathFormat = _ => new() { SegmentPrefix = "(", SegmentSuffix = ")", Separator = "|" }
        });
        Assert.Contains("| (A)&#124;(B)&#124;(C)&#124;(D)&#124;(E)&#124;(Leaf) | 1 | 2 |", markdown);
        Assert.Contains("| (Next)&#124;(End) | 1 | 2 |", markdown);

        var html = view.RenderHtml(Context);
        Assert.Contains(">A / B / C / D / E / Leaf</th>", html);
        Assert.Contains(">Next / End</th>", html);
        var shortNames = view.RenderMarkdown(Context, new() { Layout = new RenderLayout.Flat { UseFullPath = false } });
        Assert.Contains("| Leaf | 1 | 2 |", shortNames);
        Assert.Contains("| End | 1 | 2 |", shortNames);
        var grouped = view.RenderMarkdown(Context, new() { Layout = new RenderLayout.Grouped { Depth = 2 } });
        Assert.Contains("| C / D / E / Leaf | 1 | 2 |", grouped);
    }

    [Fact]
    public void Flat_table_preserves_data_and_semantic_state()
    {
        var view=Root(Value("A","a|b"),Value<string?>("B",null)).CompareStructure(
            Root(Value("A","<x>"),Value("B",""),Value("C","*Missing*"))).Project();
        var output=Render(view);
        Assert.StartsWith("| Item | Before | After | Change |\n| --- | --- | --- | --- |\n",output);
        Assert.Contains("| A | a&#124;b | &#60;x&#62; | Modified |",output);
        Assert.Contains("| C | *Missing* | &#42;Missing&#42; | Added |",output);
        Assert.Contains("Empty string",output);
        Assert.Contains("Null",output);
    }

    [Fact]
    public void Collision_and_nonprojected_side_never_require_second_formatting()
    {
        int calls=0;
        var comparison=new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<double>().Formatter((_,_)=>{calls++;return "1";});
        var config=builder.Build();
        var output=Render(comparison.Project(),config,config);
        Assert.Contains("Modified (same display)",output);
        Assert.Equal(2,calls);
        var projection=ProjectionConfiguration.CreateBuilder();
        projection.For<V3PresentationSample>().Member(x=>x.Signal).Ignore();
        calls=0;
        output=Render(comparison.Project(projection.Build(),null),config,config);
        Assert.Contains("*Not projected*",output);
        Assert.Contains("Partially visible changes: 1",output);
        Assert.Equal(1,calls);
    }

    [Fact]
    public void Collapsed_boundary_does_not_format_omitted_descendants()
    {
        var group=new Node.Group(new Segment.Member("New"),GroupKind.Object,[Value("Leaf",3)]);
        var projected=Root().CompareStructure(Root(group)).Project();
        int calls=0;
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<int>().Formatter((_,_)=>{calls++;return "secret";});
        var config=builder.Build();
        var output=Render(projected,config,config);
        Assert.Contains("Added (collapsed)",output);
        Assert.DoesNotContain("secret",output);
        Assert.Equal(0,calls);
        Assert.Contains("secret",Render(projected,config,config,null));
        Assert.Equal(1,calls);
    }
    [Fact]
    public void Labels_follow_UI_culture_and_counts_follow_format_culture()
    {
        var view = new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var projection = ProjectionConfiguration.CreateBuilder();
        projection.For<V3PresentationSample>().Member(x => x.Signal).Ignore();
        var context = new PresentationContext(CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ja-JP"));
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var keys = new HashSet<string>();
        view.Project(projection.Build(), null).WriteMarkdown(writer, context, new()
        {
            Labels = ui => RenderLabelSet.FromCulture(ui, (key, culture) =>
            {
                Assert.True(keys.Add(key));
                Assert.Equal("ja-JP", culture.Name);
                return key switch
                {
                    "RenderLabels.Item" => "<項目>|",
                    "RenderLabels.NotProjected" => "*未投影*",
                    "RenderLabels.PartiallyVisibleChangesFormat" => "一部表示 | {0:F1}",
                    _ => null
                };
            })
        });
        var text = writer.ToString();
        Assert.StartsWith("| &#60;項目&#62;&#124; | 変更前 | 変更後 | 差分 |", text);
        Assert.Contains("*&#42;未投影&#42;*", text);
        Assert.Contains("一部表示 &#124; 1,0", text);
        Assert.Contains("| 変更 |", text);
    }

    [Theory]
    [InlineData("RenderLabels.HiddenChangesFormat", "{{0}}")]
    [InlineData("RenderLabels.HiddenChangesFormat", "{1}")]
    [InlineData("RenderLabels.HiddenChangesFormat", "{0:Q}")]
    [InlineData("RenderLabels.PathTransitionFormat", "{0} {1} {{2}} {3}")]
    [InlineData("RenderLabels.PathTransitionFormat", "{0} {1} {2} {3} {4}")]
    public void Invalid_translations_fail_before_output(string key, string text)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var view = Root().CompareStructure(Root()).Project();
        Assert.Throws<FormatException>(() => view.WriteMarkdown(writer, Context,
            new() { Labels = ui => RenderLabelSet.FromCulture(ui, (id, _) => id == key ? text : null) }));
        Assert.Empty(writer.ToString());
    }
}
