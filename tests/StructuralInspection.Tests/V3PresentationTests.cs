using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V3PresentationSample(
    [property: Display(Name="Area"), DisplayFormat(DataFormatString="{0:F1}")] double Signal);

public sealed class V3PresentationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Real_descriptors_reformat_the_same_projected_change(bool reflection)
    {
        var old = new V3PresentationSample(1.01);
        var current = new V3PresentationSample(1.02);
        var schema = GeneratedInspectionExtensions.GetSchemaForMigration(old);
        Node Inspect(V3PresentationSample m) => reflection ? ReflectionInspection.InspectV3(m) : schema.InspectV3(m);
        var comparison = Inspect(old).Compare(Inspect(current));
        var change = Assert.Single(comparison.Changes);
        var view = ProjectionEngine.Project(comparison,true);
        var row = Assert.Single(view.After!.Children);
        foreach (string name in new[] { "en-US", "fr-FR" })
        {
            var culture = CultureInfo.GetCultureInfo(name);
            var context = new PresentationContext(culture,CultureInfo.InvariantCulture);
            Assert.Equal("Area",ProjectionPresentation.Name(row,context));
            Assert.Equal(current.Signal.ToString("F1",culture),ProjectionPresentation.Value(row,context));
            var pair = ProjectionPresentation.ChangeDisplay(change,context)!;
            Assert.True(pair.HasDisplayCollision);
            Assert.Equal(pair.After,ProjectionPresentation.Value(row,context));
            Assert.Equal(current.Signal,row.Value);
        }
    }

    [Fact]
    public void Nested_names_localize_each_part_only_when_requested()
    {
        int calls = 0;
        Segment.Member Member(string id) => new(id,label: c => { calls++; return c.Name + id; });
        var root = new Node.Group(Segment.Root.Instance,GroupKind.Object,
            [new Node.Group(Member("A"),GroupKind.Object,[Node.Scalar.Create(Member("B"),2)])]);
        var view = ProjectionEngine.Project(root,o => o.Node.Segment is Segment.Member { Id:"A" }
            ? new(Flatten:true,ComposeName:true,Separator:"/") : new());
        var row = Assert.Single(view!.Children);
        Assert.Equal(0,calls);
        foreach (var ui in new[] { "ja-JP", "fr-FR" })
        {
            var context = new PresentationContext(CultureInfo.InvariantCulture,CultureInfo.GetCultureInfo(ui));
            Assert.Equal(ui+"A/"+ui+"B",ProjectionPresentation.Name(row,context));
        }
        Assert.Equal(4,calls);
    }
}
