using System.Globalization;
using System.Resources;
using Xunit;

namespace StructuralInspection.Tests;

public static class V3FlattenResources
{
    public static ResourceManager ResourceManager { get; } = new SeparatorManager();

    private sealed class SeparatorManager : ResourceManager
    {
        public override string? GetString(string name,CultureInfo? culture) =>
            name=="Join" ? culture?.TwoLetterISOLanguageName switch
            {
                "ja"=>"", "en"=>" ", "de"=>": ", _=>null
            } : null;
    }
}

[GenerateInspection]
public sealed record V3LocalizedFlattenMethod(
    [property:ProjectionFlatten(ComposeName=true,Separator="/",SeparatorResourceKey="Join",
        SeparatorResourceType=typeof(V3FlattenResources))] V3LocalizedFlattenPump Pump);
public sealed record V3LocalizedFlattenPump(int Flow);

[GenerateInspection]
public sealed record V3NestedLocalizedFlatten(
    [property:ProjectionFlatten(ComposeName=true,Separator="/",SeparatorResourceKey="Join",
        SeparatorResourceType=typeof(V3FlattenResources))] V3LocalizedFlattenMethod Method);

public sealed record V3InvalidFlatten(
    [property:ProjectionFlatten(SeparatorResourceKey="Join",SeparatorResourceType=typeof(V3FlattenResources))]
    V3LocalizedFlattenPump Pump);

public sealed class V3FlattenLocalizationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Attribute_is_resolved_at_presentation(bool reflection)
    {
        var model=new V3LocalizedFlattenMethod(new(5));
        var snapshot=reflection?ReflectionInspection.Inspect(model):model.Inspect();
        var row=Assert.Single(snapshot.Project()!.Children);
        Assert.Equal("PumpFlow",row.GetDisplayName(Context("ja")));
        Assert.Equal("Pump Flow",row.GetDisplayName(Context("en")));
        Assert.Equal("Pump: Flow",row.GetDisplayName(Context("de")));
        Assert.Equal("Pump/Flow",row.GetDisplayName(Context("fr")));
        Assert.Equal(model.Inspect(),snapshot);
        Assert.Equal(model.Inspect().GetHashCode(),snapshot.GetHashCode());
    }

    [Fact]
    public void Dynamic_override_is_lazy_and_fixed_override_clears_provider()
    {
        var snapshot=new V3LocalizedFlattenMethod(new(5)).Inspect();
        var builder=ProjectionConfiguration.CreateBuilder();
        int calls=0;
        Func<CultureInfo,string?> separator=c=>{ calls++; return c.Name=="ja"?"":null; };
        var scope=builder.For<V3LocalizedFlattenMethod>().Member(x=>x.Pump);
        scope.FlattenWithName(separator).FlattenWithName(separator);
        var row=Assert.Single(snapshot.Project(builder.Build())!.Children);
        Assert.Equal(0,calls);
        Assert.Equal("PumpFlow",row.GetDisplayName(Context("ja")));
        Assert.Equal("Pump.Flow",row.GetDisplayName(Context("en")));
        Assert.Equal(2,calls);
        Assert.Throws<InvalidOperationException>(()=>scope.Flatten(composeName:true));

        var fixedBuilder=ProjectionConfiguration.CreateBuilder();
        fixedBuilder.For<V3LocalizedFlattenMethod>().Member(x=>x.Pump).Flatten(composeName:true,separator:"!");
        var fixedRow=Assert.Single(snapshot.Project(fixedBuilder.Build())!.Children);
        Assert.Equal("Pump!Flow",fixedRow.GetDisplayName(Context("ja")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_composition_keeps_each_separator_and_is_reusable_across_cultures(bool reflection)
    {
        var value=new V3NestedLocalizedFlatten(new(new(5)));
        var snapshot=reflection?ReflectionInspection.Inspect(value):value.Inspect();
        var row=Assert.Single(snapshot.Project()!.Children);
        string[] languages=["ja","en","de","fr"];
        string[] names=["MethodPumpFlow","Method Pump Flow","Method: Pump: Flow","Method/Pump/Flow"];
        Parallel.For(0,128,i=>Assert.Equal(names[i%4],row.GetDisplayName(Context(languages[i%4]))));
    }

    [Fact]
    public void Reflection_rejects_resource_without_name_composition()
        => Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new V3InvalidFlatten(new(5))));

    private static PresentationContext Context(string language) =>
        new(CultureInfo.InvariantCulture,CultureInfo.GetCultureInfo(language));
}
