using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed record ConfiguredPresentationItem(LocalizedMode Mode,int Id,int AlternateId,int Count);
[GenerateInspection]
public sealed record ConfiguredPresentationRoot(IReadOnlyList<ConfiguredPresentationItem> Items);

public sealed record ConfiguredFormatItem([property:InspectionKey] int Id,int AlternateId,string Code,int Count);
[GenerateInspection]
public sealed record ConfiguredFormatRoot(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)]
    IReadOnlyList<ConfiguredFormatItem> Items);

public sealed record InvalidScopeScalar(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)] int Value);
public sealed record InvalidScopeSequence(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)] IReadOnlyList<int> Values);
public sealed record InvalidScopeTarget(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=(PresentationFormatTarget)999)] int Value);

public sealed class ConfiguredKeyPresentationTests
{
    private static readonly CultureInfo Ja=CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US");

    private static SegmentKey Key(InspectionNode tree)
        => Assert.IsType<SegmentKey>(Assert.Single(Assert.IsType<Group>(
            Assert.Single(Assert.IsType<Group>(tree).Children)).Children).Segment);

    [Fact]
    public void Configured_enum_identity_has_the_same_localization_in_all_paths()
    {
        var a=new ConfiguredPresentationRoot([new(LocalizedMode.Enabled,1,2,10)]);
        var b=new ConfiguredPresentationRoot([new(LocalizedMode.Enabled,1,2,20)]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ConfiguredPresentationItem>().Key(x=>x.Mode);
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        var reflected=ReflectionInspection.Inspect(a,options);
        Assert.Equal(before,reflected);
        foreach(var tree in new[]{before,reflected,after})
        {
            Assert.Equal("有効",Key(tree).RenderLabel(Ja));
            Assert.Equal("Enabled label",Key(tree).RenderLabel(En));
        }
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        foreach(var candidate in new[]{changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray(),before.CompareStructure(after).Changes.ToArray()})
        {
            Assert.Equal(changes,candidate);
            var element=Assert.Single(Assert.Single(candidate).Path.OfType<SegmentKey>());
            Assert.Equal("有効",element.RenderLabel(Ja));
            Assert.Equal("Enabled label",element.RenderLabel(En));
        }
    }

    [Fact]
    public void Configured_key_preserves_compatible_attribute_formatter()
    {
        var a=new ConfiguredFormatRoot([new(1,2,"a",10)]);
        var b=new ConfiguredFormatRoot([new(1,2,"a",20)]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ConfiguredFormatItem>().Key(x=>x.AlternateId);
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal("#2",Key(before).RenderLabel(En));
        Assert.Equal("#2",Key(ReflectionInspection.Inspect(a,options)).RenderLabel(En));
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        foreach(var candidate in new[]{changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray(),before.CompareStructure(after).Changes.ToArray()})
        {
            Assert.Equal(changes,candidate);
            Assert.Equal("#2",Assert.Single(Assert.Single(candidate).Path.OfType<SegmentKey>()).RenderLabel(En));
        }
    }

    [Fact]
    public void Incompatible_key_domain_is_rejected_before_traversal()
    {
        var empty=new ConfiguredFormatRoot([]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ConfiguredFormatItem>().Key(x=>x.Code);
        var options=builder.Build();
        Assert.Throws<InvalidOperationException>(()=>empty.Inspect(options));
        Assert.Throws<InvalidOperationException>(()=>empty.CompareStructure(empty,options).Changes);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(empty,options));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(empty,empty,options).Changes);
    }

    [Fact]
    public void Reflection_rejects_nonexistent_formatter_targets()
    {
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new InvalidScopeScalar(1)));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new InvalidScopeSequence([])));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new InvalidScopeTarget(1)));
    }
}
