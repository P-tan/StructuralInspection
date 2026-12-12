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
