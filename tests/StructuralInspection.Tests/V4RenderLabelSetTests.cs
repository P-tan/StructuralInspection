using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4RenderLabelSetTests
{
    [Theory]
    [InlineData("ja","項目")]
    [InlineData("ja-JP","項目")]
    [InlineData("en-US","Item")]
    [InlineData("de-DE","Item")]
    [InlineData("","Item")]
    public void Built_in_language_fallback_is_complete(string culture,string item)
    {
        var set=RenderLabelSet.FromCulture(CultureInfo.GetCultureInfo(culture));
        Assert.Equal(item,set[RenderLabel.Item]);
        Assert.All(Enum.GetValues<RenderLabel>(),label=>Assert.False(string.IsNullOrWhiteSpace(set[label])));
    }

    [Fact]
    public void Resolver_receives_semantic_key_and_explicit_UI_culture_once_per_label()
    {
        var context=new PresentationContext(CultureInfo.GetCultureInfo("en-US"),CultureInfo.GetCultureInfo("ja-JP"));
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var previous=CultureInfo.CurrentUICulture;
        var set=RenderLabelSet.FromCulture(context.UICulture,(id,culture)=>
        {
            Assert.Equal("ja-JP",culture.Name);
            Assert.True(seen.Add(id));
            return id=="RenderLabels.Item"?"カスタム":null;
        });
        Assert.Equal(Enum.GetValues<RenderLabel>().Length,seen.Count);
        Assert.Equal("カスタム",set[RenderLabel.Item]);
        Assert.Equal("変更前",set[RenderLabel.Before]);
        Assert.Same(previous,CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void Invalid_required_override_fails_and_callback_exception_propagates()
    {
        Assert.Throws<ArgumentException>(()=>RenderLabelSet.FromCulture(CultureInfo.InvariantCulture,(_,_)=>""));
        var error=new InvalidOperationException("resource failure");
        Assert.Same(error,Assert.Throws<InvalidOperationException>(()=>
            RenderLabelSet.FromCulture(CultureInfo.InvariantCulture,(_,_)=>throw error)));
    }
}
