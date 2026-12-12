using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection.Generated;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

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
        Node Inspect(V3PresentationSample m) => reflection ? ReflectionInspection.Inspect(m) : m.Inspect();
        var comparison = Inspect(old).CompareStructure(Inspect(current));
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

    [Fact]
    public void Flattened_name_parts_keep_original_paths_for_independent_relabeling()
    {
        var outer=new Segment.Member("A","Outer",typeof(V3PresentationSample),_=>"attribute-A");
        var inner=new Segment.Member("B","Inner",typeof(V3PresentationSample),_=>"attribute-B");
        var root=new Node.Group(Segment.Root.Instance,GroupKind.Object,
            [new Node.Group(outer,GroupKind.Object,[Node.Scalar.Create(inner,2)])]);
        var view=ProjectionEngine.Project(root,o=>o.Node.Segment.Equals(outer)
            ? new(Flatten:true,ComposeName:true,Separator:"/"):new())!;
        var row=Assert.Single(view.Children);
        var outerPath=InspectionPath.Root.Append(outer);
        var innerPath=outerPath.Append(inner);
        var rules=PresentationRules.Empty with
        {
            Paths=PresentationRules.Empty.Paths.Add(outerPath,new(Label:c=>c.Name+"A")),
            Members=PresentationRules.Empty.Members.Add((typeof(V3PresentationSample),"Inner"),new(Label:_=>"member-B")),
            Types=PresentationRules.Empty.Types.Add(typeof(int),new(Formatter:(v,c)=>((int)v!).ToString("D3",c)))
        };
        var context=new PresentationContext(CultureInfo.InvariantCulture,CultureInfo.GetCultureInfo("ja-JP"));
        Assert.Equal("attribute-A/attribute-B",ProjectionPresentation.Name(row,context));
        Assert.Equal("ja-JPA/member-B",ProjectionPresentation.Name(row,context,rules));
        Assert.Equal("002",ProjectionPresentation.Value(row,context,rules));
        Assert.Equal(innerPath,row.Origin.Path);
        Assert.Equal(outerPath,row.Name[0].Origin.Path);
        Assert.Equal(innerPath,row.Name[1].Origin.Path);
        var disabled=PresentationRules.Empty with { UseDefaults=false };
        Assert.Equal("Outer/Inner",ProjectionPresentation.Name(row,context,disabled));
        Assert.Equal("2",ProjectionPresentation.Value(row,context,disabled));
    }

    [Fact]
    public void Formatting_override_changes_collision_without_reinspection_or_recomparison()
    {
        var before=new V3PresentationSample(1.01).Inspect();
        var after=new V3PresentationSample(1.02).Inspect();
        var comparison=before.CompareStructure(after);
        var view=ProjectionEngine.Project(comparison,true);
        var row=Assert.Single(view.After!.Children);
        var original=Assert.Single(comparison.Changes);
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var rules=PresentationRules.Empty with
        {
            Paths=PresentationRules.Empty.Paths.Add(row.Origin.Path,new(UseDefaultFormatter:false))
        };
        Assert.True(ProjectionPresentation.ChangeDisplay(row.Source,context,null,null)!.HasDisplayCollision);
        var display=ProjectionPresentation.ChangeDisplay(row.Source,context,rules,rules)!;
        Assert.False(display.HasDisplayCollision);
        Assert.Equal("1.01",display.Before);
        Assert.Equal("1.02",display.After);
        Assert.Equal(display.After,ProjectionPresentation.Value(row,context,rules));
        Assert.Same(original,row.Source.DirectChange);
        Assert.True(after.TryGetNode(row.Origin.Path,out var node));
        Assert.Same(node,row.Origin.Node);
        Assert.Equal("1.0",ProjectionPresentation.Value(row,context));
    }

    [Fact]
    public void Map_key_and_value_formatters_are_independent_at_the_same_origin_path()
    {
        var key=Segment.Key.Create("A",StringComparer.OrdinalIgnoreCase);
        var scalar=new Node.Scalar(key,7,InspectionEquality<int>.Default,
            static (v,c)=>((int)v!).ToString("D2",c));
        var root=new Node.Group(Segment.Root.Instance,GroupKind.Map,[scalar],
            InspectionIdentity.CreateTyped<string>(StringComparer.OrdinalIgnoreCase));
        var row=Assert.Single(ProjectionEngine.Project(root,o=>o.Path.IsRoot
            ? new(Shape:ProjectionShape.AsEntries):new())!.Children);
        var keyRow=row.ChildArray[0];
        var valueRow=row.ChildArray[1];
        Assert.Equal(keyRow.Origin.Path,valueRow.Origin.Path);
        var rules=PresentationRules.Empty with
        {
            Paths=PresentationRules.Empty.Paths.Add(row.Origin.Path,new(
                Formatter:(v,c)=>((int)v!).ToString("D4",c),
                KeyFormatter:(v,_)=>"key:"+((string)v!)))
        };
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("key:A",ProjectionPresentation.Value(keyRow,context,rules));
        Assert.Equal("0007",ProjectionPresentation.Value(valueRow,context,rules));
        var valueOnly=rules with { Paths=rules.Paths.SetItem(row.Origin.Path,
            new(Formatter:(v,c)=>((int)v!).ToString("D3",c))) };
        Assert.Equal("A",ProjectionPresentation.Value(keyRow,context,valueOnly));
        Assert.Equal("007",ProjectionPresentation.Value(valueRow,context,valueOnly));
        Assert.Equal("07",ProjectionPresentation.Value(valueRow,context));
    }

    [Fact]
    public void Display_key_can_use_hidden_original_member_with_its_own_format_rule()
    {
        var itemKey=Segment.Key.Create(1);
        var id=Node.Scalar.Create(new Segment.Member("Id"),7);
        var signal=Node.Scalar.Create(new Segment.Member("Signal"),3);
        var item=new Node.Group(itemKey,GroupKind.Object,[id,signal]);
        var root=new Node.Group(Segment.Root.Instance,GroupKind.KeyedSequence,[item],
            InspectionEquality<int>.Default);
        var row=Assert.Single(ProjectionEngine.Project(root,o=>o.Path.IsRoot
            ? new(Shape:ProjectionShape.AsList,DisplayKey:new(DisplayKeyKind.Member,"Id"))
            : o.Node.Segment is Segment.Member {Id:"Id"} ? new(Ignore:true):new())!.Children);
        Assert.Single(row.Children);
        var rules=PresentationRules.Empty with
        {
            Paths=PresentationRules.Empty.Paths.Add(row.Origin.Path.Append(id.Segment),
                new(Formatter:(v,c)=>((int)v!).ToString("D3",c)))
        };
        Assert.Equal("007",ProjectionPresentation.DisplayKey(row,PresentationContext.Current,rules));
        Assert.Same(id,item.Children[0]);
    }
}
