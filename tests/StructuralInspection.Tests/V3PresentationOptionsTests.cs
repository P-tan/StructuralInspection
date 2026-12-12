using System.Globalization;
using Xunit;
using Node=StructuralInspection.InspectionNode;

namespace StructuralInspection.Tests;

public sealed class V3PresentationOptionsTests
{
    [Fact]
    public void Presentation_builder_can_reformat_without_reinspection_and_preserves_independent_snapshots()
    {
        var comparison=new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var row=Assert.Single(ProjectionEngine.Project(comparison,true).After!.Children);
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<double>().Formatter((v,c)=>v.ToString("F3",c));
        var first=builder.Build();
        builder.For<V3PresentationSample>().Member(x=>x.Signal).DisplayName("Signal");
        builder.At(row.Origin.Path).Formatter<double>((v,c)=>v.ToString("F4",c));
        var second=builder.Build();
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("Area",ProjectionPresentation.Name(row,context,first.Rules));
        Assert.Equal("1.020",ProjectionPresentation.Value(row,context,first.Rules));
        Assert.Equal("Signal",ProjectionPresentation.Name(row,context,second.Rules));
        Assert.Equal("1.0200",ProjectionPresentation.Value(row,context,second.Rules));
        Assert.False(ProjectionPresentation.ChangeDisplay(row.Source,context,second.Rules,second.Rules)!.HasDisplayCollision);
        Assert.Same(Assert.Single(comparison.Changes),row.DirectChange);
        Assert.Equal("1.0",ProjectionPresentation.Value(row,context));
        builder.UseDefaults(false);
        Assert.True(first.Rules.UseDefaults);
        Assert.False(builder.Build().Rules.UseDefaults);
    }

    [Fact]
    public void Path_formatter_rejects_wrong_declared_type_without_invoking_callback()
    {
        var row=Assert.Single(ProjectionEngine.Project(new V3PresentationSample(1.02).Inspect())!.Children);
        var builder=PresentationConfiguration.CreateBuilder();
        int calls=0;
        builder.At(row.Origin.Path).Formatter<int>((v,c)=>{calls++;return v.ToString(c);});
        var options=builder.Build();
        Assert.Equal("Area",row.GetDisplayName(PresentationContext.Current,options));
        Assert.Throws<InvalidOperationException>(()=>row.GetDisplayValue(PresentationContext.Current,options));
        Assert.Equal(0,calls);
    }

    [Fact]
    public void Explicit_key_label_does_not_validate_unused_key_formatter()
    {
        var scalar=Node.Scalar.Create(PathSegment.Key.Create("A"),7);
        var root=new Node.Group(PathSegment.Root.Instance,GroupKind.Map,[scalar],InspectionEquality<string>.Default);
        var row=Assert.Single(root.Project()!.Children);
        var builder=PresentationConfiguration.CreateBuilder();
        int calls=0;
        builder.At(row.Origin.Path).DisplayName("Label").KeyFormatter<int>((v,c)=>{calls++;return v.ToString(c);});
        var options=builder.Build();
        Assert.Equal("Label",row.GetDisplayName(PresentationContext.Current,options));
        Assert.Equal("7",row.GetDisplayValue(PresentationContext.ForCulture(CultureInfo.InvariantCulture),options));
        Assert.Equal(0,calls);
        var wrong=PresentationConfiguration.CreateBuilder();
        wrong.At(row.Origin.Path).KeyFormatter<int>((v,c)=>{calls++;return v.ToString(c);});
        Assert.Throws<InvalidOperationException>(()=>row.GetDisplayName(PresentationContext.Current,wrong.Build()));
        Assert.Equal(0,calls);
    }

    [Fact]
    public void Key_and_value_path_overrides_are_independent_and_type_checked()
    {
        var scalar=Node.Scalar.Create(PathSegment.Key.Create("A"),7);
        var root=new Node.Group(PathSegment.Root.Instance,GroupKind.Map,[scalar],InspectionEquality<string>.Default);
        var row=Assert.Single(ProjectionEngine.Project(root,o=>o.Path.IsRoot?new(Shape:ProjectionShape.AsEntries):new())!.Children);
        var builder=PresentationConfiguration.CreateBuilder();
        var scope=builder.At(row.Origin.Path);
        scope.Formatter<int>((v,c)=>v.ToString("D3",c)).KeyFormatter<string>((v,_)=>"key:"+v);
        var options=builder.Build();
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("key:A",ProjectionPresentation.Value(row.ChildArray[0],context,options.Rules));
        Assert.Equal("007",ProjectionPresentation.Value(row.ChildArray[1],context,options.Rules));
        Assert.Throws<InvalidOperationException>(()=>scope.Formatter<int>((v,c)=>v.ToString(c)));
    }

    [Theory]
    [InlineData("label")]
    [InlineData("value")]
    [InlineData("key")]
    public void Default_switches_allow_repeated_identical_settings_and_reject_conflicts(string axis)
    {
        var builder=PresentationConfiguration.CreateBuilder();
        var scope=builder.At(InspectionPath.Root);
        void Set(bool enabled)
        {
            switch(axis)
            {
                case "label": scope.UseDefaultLabel(enabled); break;
                case "value": scope.UseDefaultFormatter(enabled); break;
                case "key": scope.UseDefaultKeyFormatter(enabled); break;
                default: throw new ArgumentException(nameof(axis));
            }
        }
        Set(false);
        var first=builder.Build();
        Set(false);
        Assert.Throws<InvalidOperationException>(()=>Set(true));
        var rule=builder.Build().Rules.Paths[InspectionPath.Root];
        var original=first.Rules.Paths[InspectionPath.Root];
        Assert.Equal(original,rule);
        Assert.False(axis switch
        {
            "label"=>rule.UseDefaultLabel,
            "value"=>rule.UseDefaultFormatter,
            _=>rule.UseDefaultKeyFormatter
        });
    }

    [Fact]
    public void Duplicate_label_and_key_formatter_are_rejected_without_replacing_first_setting()
    {
        var builder=PresentationConfiguration.CreateBuilder();
        var scope=builder.At(InspectionPath.Root);
        scope.Label(_=>"first").KeyFormatter<string>((v,_)=>"first:"+v);
        Assert.Throws<InvalidOperationException>(()=>scope.DisplayName("second"));
        Assert.Throws<InvalidOperationException>(()=>scope.KeyFormatter<string>((v,_)=>"second:"+v));
        var rule=builder.Build().Rules.Paths[InspectionPath.Root];
        Assert.Equal("first",rule.Label!(CultureInfo.InvariantCulture));
        Assert.Equal("first:A",rule.KeyFormatter!("A",CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Typed_member_default_switches_override_type_switches_independently()
    {
        var row=Assert.Single(new V3PresentationSample(1.02).Inspect().Project()!.Children);
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<double>().UseDefaultLabel(false).UseDefaultFormatter(false);
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var first=builder.Build();
        Assert.Equal("Signal",row.GetDisplayName(context,first));
        Assert.Equal("1.02",row.GetDisplayValue(context,first));
        builder.For<V3PresentationSample>().Member(x=>x.Signal)
            .UseDefaultLabel(true).UseDefaultFormatter(true);
        var second=builder.Build();
        Assert.Equal("Area",row.GetDisplayName(context,second));
        Assert.Equal("1.0",row.GetDisplayValue(context,second));
        Assert.Equal("Signal",row.GetDisplayName(context,first));
        Assert.Equal("1.02",row.GetDisplayValue(context,first));
    }
}
