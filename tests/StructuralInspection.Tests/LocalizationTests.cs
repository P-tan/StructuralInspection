using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Resources;
using StructuralInspection;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Key = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public static class Labels
{
    private static readonly ResourceManager Manager = new("StructuralInspection.Tests.Labels", typeof(Labels).Assembly);
    public static string Threshold => Manager.GetString(nameof(Threshold), CultureInfo.CurrentUICulture)!;
    public static string Enabled => Manager.GetString(nameof(Enabled), CultureInfo.CurrentUICulture)!;
    public static string ResourceDefaults_Value => Manager.GetString(nameof(ResourceDefaults_Value), CultureInfo.CurrentUICulture)!;
    public static string ResourceDefaults_Mode => Manager.GetString(nameof(ResourceDefaults_Mode), CultureInfo.CurrentUICulture)!;
    public static string ResourceMode_A => Manager.GetString(nameof(ResourceMode_A), CultureInfo.CurrentUICulture)!;
    public static string ResourceMode_B => Manager.GetString(nameof(ResourceMode_B), CultureInfo.CurrentUICulture)!;
    public static string Name => Manager.GetString(nameof(Name), CultureInfo.CurrentUICulture)!;
    public static string Outer_Nested_Value => Manager.GetString(nameof(Outer_Nested_Value), CultureInfo.CurrentUICulture)!;
    public static string ResourceBase_Id => Manager.GetString(nameof(ResourceBase_Id), CultureInfo.CurrentUICulture)!;
    public static string ResourceDerived_Value => Manager.GetString(nameof(ResourceDerived_Value), CultureInfo.CurrentUICulture)!;
    public static string ResourceBox_Item => Manager.GetString(nameof(ResourceBox_Item), CultureInfo.CurrentUICulture)!;
    public static string ResourceFlags_A => Manager.GetString(nameof(ResourceFlags_A), CultureInfo.CurrentUICulture)!;
    public static string ResourceFlags_B => Manager.GetString(nameof(ResourceFlags_B), CultureInfo.CurrentUICulture)!;
    public static string ResourceDerived_Flags => Manager.GetString(nameof(ResourceDerived_Flags), CultureInfo.CurrentUICulture)!;
    public static string ResourceDerived_IntBox => Manager.GetString(nameof(ResourceDerived_IntBox), CultureInfo.CurrentUICulture)!;
    public static string ResourceDerived_StringBox => Manager.GetString(nameof(ResourceDerived_StringBox), CultureInfo.CurrentUICulture)!;
    public static string ResourceDerived_Field => Manager.GetString(nameof(ResourceDerived_Field), CultureInfo.CurrentUICulture)!;
}

[GenerateInspection]
public sealed record LocalizedSettings(
    [property: InspectionId("stable.threshold")]
    [property: Display(Name = nameof(Labels.Threshold), ResourceType = typeof(Labels))]
    double Threshold,
    [property: Display(Name = "Window")] int Size,
    int Untitled);

public sealed class LocalizationTests
{
    [Fact]
    public void Inspect_and_diff_resolve_the_same_name_lazily_without_affecting_identity()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            var before = new LocalizedSettings(1, 2, 3);
            var after = before with { Threshold = 4 };
            var tree = Assert.IsType<Group>(before.Inspect());
            var member = Assert.IsType<Member>(tree.Children.Single(n => n.Segment is Member m && m.Id == "stable.threshold").Segment);
            var diffMember = Assert.IsType<Member>(Assert.Single(before.CompareStructure(after).Changes).Path.LastSegment!);
            Assert.Equal(new Member("stable.threshold"), member);
            Assert.Equal(member, diffMember);
            Assert.Equal(member.GetHashCode(), diffMember.GetHashCode());
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("Detection threshold", member.RenderLabel());
            Assert.Equal("Detection threshold", diffMember.RenderLabel());
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
            Assert.Equal("検出閾値", member.RenderLabel());
            Assert.Equal("検出閾値", diffMember.RenderLabel());
            Assert.Contains(tree.Children, x => x.Segment is Member m && m.RenderLabel() == "Window");
            Assert.Contains(tree.Children, x => x.Segment is Member m && m.Id == "Untitled" && m.RenderLabel() == m.Id);
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }
}

public enum LocalizedMode
{
    [Display(Name = nameof(Labels.Enabled), ResourceType = typeof(Labels))]
    Enabled = 1,
    [Display(Name = "Disabled label")]
    Disabled = 2,
    Unnamed = 3,
    Alias = Enabled
}

[Flags]
public enum LocalizedFlags
{
    [Display(Name = "Flag A")] A = 1,
    B = 2
}

public sealed record LocalizedItem([property: InspectionKey] LocalizedMode Mode, int Count);

[GenerateInspection]
public sealed record LocalizedTree(
    [property: Display(Name = nameof(Labels.Threshold), ResourceType = typeof(Labels))] LocalizedMode Mode,
    LocalizedMode? Optional,
    IReadOnlyDictionary<LocalizedMode, int> Map,
    IReadOnlySet<LocalizedMode> Set,
    IReadOnlyList<LocalizedItem> Items,
    LocalizedFlags Flags);

public sealed class EnumLocalizationTests
{
    private static readonly CultureInfo Ja = CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private static LocalizedTree Sample => new(LocalizedMode.Enabled, LocalizedMode.Enabled,
        new Dictionary<LocalizedMode, int> { [LocalizedMode.Enabled] = 1 },
        new HashSet<LocalizedMode> { LocalizedMode.Enabled },
        new[] { new LocalizedItem(LocalizedMode.Enabled, 1), new LocalizedItem(LocalizedMode.Disabled, 2) },
        LocalizedFlags.A | LocalizedFlags.B);

    private static InspectionNode Child(Group tree, string name) =>
        tree.Children.Single(c => c.Segment is Member m && m.Id == name);

    [Fact]
    public void Tree_preserves_values_and_resolves_names_in_explicit_cultures()
    {
        var original = CultureInfo.CurrentUICulture;
        var tree = Assert.IsType<Group>(Sample.Inspect());
        PathSegment member = tree.Children[0].Segment;
        Assert.Equal("検出閾値", member.RenderLabel(Ja));
        Assert.Equal("Detection threshold", member.RenderLabel(En));
        var scalar = Assert.IsType<Scalar>(Child(tree, "Mode"));
        Assert.Equal(LocalizedMode.Enabled, scalar.Value);
        Assert.Equal(Scalar.Create(scalar.Segment,LocalizedMode.Enabled), scalar);
        Assert.Equal(Scalar.Create(scalar.Segment,LocalizedMode.Enabled).GetHashCode(), scalar.GetHashCode());
        Assert.Equal("有効", scalar.RenderValue(Ja));
        Assert.Equal("Enabled label", scalar.RenderValue(En));
        Assert.Equal("有効", Assert.IsType<Scalar>(Child(tree, "Optional")).RenderValue(Ja));
        foreach (var name in new[] { "Map", "Set", "Items" })
        {
            var element = Assert.IsType<Key>(Assert.IsType<Group>(Child(tree, name)).Children[0].Segment);
            Assert.Equal(Key.Create(LocalizedMode.Enabled), element);
            Assert.Equal(Key.Create(LocalizedMode.Enabled).GetHashCode(), element.GetHashCode());
            Assert.Equal("有効", element.RenderLabel(Ja));
            Assert.Equal("Enabled label", element.RenderLabel(En));
        }
        var flags = Assert.IsType<Group>(Child(tree, "Flags"));
        Assert.Equal(GroupKind.Set, flags.Kind);
        Assert.Equal(new[] { "Flag A", "B" }, flags.Children.Select(c => c.Segment.RenderLabel(Ja)));
        Assert.Equal(new[] { "Flag A", "B" }, flags.Children.Select(c => Assert.IsType<Scalar>(c).RenderValue(Ja)));
        Assert.Equal(original, CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void Diff_and_reordering_keep_localization_metadata()
    {
        var before = Sample;
        var after = before with
        {
            Mode = LocalizedMode.Disabled,
            Optional = null,
            Map = new Dictionary<LocalizedMode, int> { [LocalizedMode.Enabled] = 2 },
            Set = new HashSet<LocalizedMode> { LocalizedMode.Disabled },
            Items = before.Items.Reverse().ToArray()
        };
        var changes = before.CompareStructure(after).Changes;
        var mode = Assert.IsType<Modified>(changes.Single(c => c.Path.LastSegment is Member m && m.Id == "Mode"));
        Assert.Equal("有効", Assert.IsType<Scalar>(mode.Before).RenderValue(Ja));
        Assert.Equal("Disabled label", Assert.IsType<Scalar>(mode.After).RenderValue(Ja));
        var optional = Assert.IsType<Modified>(changes.Single(c => c.Path.LastSegment is Member m && m.Id == "Optional"));
        Assert.Equal("有効", Assert.IsType<Scalar>(optional.Before).RenderValue(Ja));
        Assert.Null(Assert.IsType<Scalar>(optional.After).Value);
        Assert.Contains(changes, c => c is Modified && c.Path.LastSegment! is Key e && e.RenderLabel(Ja) == "有効");
        Assert.Contains(changes, c => c is Removed && c.Path.LastSegment! is Key e && e.RenderLabel(Ja) == "有効");
        Assert.Contains(changes, c => c is Added && c.Path.LastSegment! is Key e && e.RenderLabel(Ja) == "Disabled label");
        var reorder = Assert.IsType<Reordered>(Assert.Single(changes, c => c is Reordered));
        Assert.Equal("有効", reorder.BeforeOrder[0].RenderLabel(Ja));
        Assert.Equal("Disabled label", reorder.AfterOrder[0].RenderLabel(Ja));
        Assert.Empty(before.CompareStructure(before with { Mode = LocalizedMode.Alias }).Changes);
    }

    [Theory]
    [InlineData(LocalizedMode.Unnamed, "Unnamed")]
    [InlineData((LocalizedMode)99, "99")]
    [InlineData(LocalizedMode.Alias, "有効")]
    public void Untranslated_values_and_aliases_have_defined_fallbacks(LocalizedMode value, string expected)
    {
        var tree = Assert.IsType<Group>((Sample with { Mode = value }).Inspect());
        Assert.Equal(expected, Assert.IsType<Scalar>(Child(tree, "Mode")).RenderValue(Ja));
    }
}

[GenerateInspection]
[PresentationResource(typeof(Labels))]
public sealed record ResourceDefaults(
    int Value,
    ResourceMode Mode,
    [property: PresentationResourceKey(nameof(Labels.Threshold))] int Other,
    [property: Display(Name = "")] int Literal);

public static class AlternateResourceLabels
{
    public static ResourceManager ResourceManager { get; } = new("StructuralInspection.Tests.Labels", typeof(Labels).Assembly);
    public static string Enabled => ResourceManager.GetString(nameof(Enabled), CultureInfo.CurrentUICulture)!;
}

[GenerateInspection]
[PresentationResource(typeof(Labels))]
public sealed record ResourceMemberOverrides(
    [property: PresentationResourceKey(nameof(AlternateResourceLabels.Enabled), ResourceType = typeof(AlternateResourceLabels))] int Custom,
    [property: Display(Name = nameof(AlternateResourceLabels.Enabled), ResourceType = typeof(AlternateResourceLabels))] int Standard);

[PresentationResource(typeof(Labels))]
public enum ResourceMode { A, B }

[GenerateInspection]
[PresentationResource(typeof(Labels), KeyPattern = "{Member}")]
public sealed record ResourcePattern(string Name);

public static class Outer
{
    [GenerateInspection]
    [PresentationResource(typeof(Labels))]
    public sealed record Nested(int Value);
}

public sealed class ResourceDefaultTests
{
    [Fact]
    public void Generated_and_reflection_names_agree_and_missing_translation_falls_back()
    {
        var ja=CultureInfo.GetCultureInfo("ja-JP");
        var en=CultureInfo.GetCultureInfo("en-US");
        var sample=new ResourceDefaults(1,ResourceMode.B,2,3);
        var generated=(Group)sample.Inspect();
        var reflected=(Group)ReflectionInspection.Inspect(sample);
        Assert.Equal(generated,reflected);
        foreach(var tree in new[]{generated,reflected})
        {
            Assert.Equal(4,tree.Children.Count);
            var expected=new (string Id,string Ja,string En)[] {
                ("Value","値","Value label"), ("Mode","Mode label","Mode label"),
                ("Other","検出閾値","Detection threshold"), ("Literal","","")
            };
            foreach(var (id,jaName,enName) in expected)
            {
                var child=FindMember(tree,id);
                Assert.Equal(jaName,child.Segment.RenderLabel(ja));
                Assert.Equal(enName,child.Segment.RenderLabel(en));
            }
            Assert.Equal("Mode B",Assert.IsType<Scalar>(FindMember(tree,"Mode")).RenderValue(ja));
        }
        var options=PresentationConfiguration.CreateBuilder();
        options.For<ResourceDefaults>().Member(x=>x.Value).DisplayName("Override");
        var configured=options.Build();
        foreach(var snapshot in new[]{sample.Inspect(),ReflectionInspection.Inspect(sample)})
            Assert.Equal("Override",Assert.Single(snapshot.Project()!.Children,x=>x.Origin.Node.Segment is Member {Id:"Value"}).GetDisplayName(PresentationContext.ForCulture(ja),configured));
        Assert.Equal("Value label",Assert.Single(sample.CompareStructure(sample with {Value=2}).Changes).Path.LastSegment!.RenderLabel(en));
    }

    private static InspectionNode FindMember(Group tree,string id)
        => Assert.Single(tree.Children,x=>x.Segment is Member m && m.Id==id);

    [Fact]
    public void Member_can_override_both_resource_type_and_key()
    {
        var sample=new ResourceMemberOverrides(1,2);
        var ja=CultureInfo.GetCultureInfo("ja-JP");
        var en=CultureInfo.GetCultureInfo("en-US");
        foreach(var tree in new[]{(Group)sample.Inspect(),(Group)ReflectionInspection.Inspect(sample)})
        {
            foreach(var id in new[]{"Custom","Standard"})
            {
                var member=FindMember(tree,id).Segment;
                Assert.Equal("有効",member.RenderLabel(ja));
                Assert.Equal("Enabled label",member.RenderLabel(en));
            }
        }
    }

    [Fact]
    public void Custom_pattern_and_nested_type_keys_are_supported()
    {
        var culture=CultureInfo.InvariantCulture;
        var pattern=new ResourcePattern("x");
        var nested=new Outer.Nested(1);
        Assert.Equal("Name label",((Group)pattern.Inspect()).Children[0].Segment.RenderLabel(culture));
        Assert.Equal("Name label",((Group)ReflectionInspection.Inspect(pattern)).Children[0].Segment.RenderLabel(culture));
        Assert.Equal("Nested value",((Group)nested.Inspect()).Children[0].Segment.RenderLabel(culture));
        Assert.Equal("Nested value",((Group)ReflectionInspection.Inspect(nested)).Children[0].Segment.RenderLabel(culture));
    }
}

[PresentationResource(typeof(Labels))]
public class ResourceBase
{
    [InspectionId("base.identity")]
    public int Id { get; init; }
}

[PresentationResource(typeof(Labels))]
public sealed record ResourceBox<T>(T Item);

[Flags]
[PresentationResource(typeof(Labels))]
public enum ResourceFlags { A=1, B=2 }

[GenerateInspection]
[PresentationResource(typeof(Labels))]
public sealed class ResourceDerived : ResourceBase
{
    public int Value { get; init; }
    public ResourceBox<int> IntBox { get; init; } = new(1);
    public ResourceBox<string> StringBox { get; init; } = new("x");
    public ResourceFlags Flags { get; init; }
    public int Field;
}

[PresentationResource(typeof(Labels), KeyPattern = "{Unknown}")]
public sealed record InvalidResourcePattern(int Value);

[PresentationResource(typeof(Labels))]
public sealed record MissingResourceAccessor(int Absent);

public sealed class ResourceBoundaryTests
{
    private static InspectionNode MemberById(Group tree,string id)
        => Assert.Single(tree.Children,x=>x.Segment is Member m && m.Id==id);

    [Fact]
    public void Inherited_fields_constructed_generics_and_flags_resolve_declared_keys()
    {
        var ja=CultureInfo.GetCultureInfo("ja-JP");
        var en=CultureInfo.GetCultureInfo("en-US");
        var before=new ResourceDerived{Id=1,Value=2,Flags=ResourceFlags.A|ResourceFlags.B,Field=3};
        var after=new ResourceDerived{Id=1,Value=5,Flags=ResourceFlags.A|ResourceFlags.B,Field=3};
        var generated=(Group)before.Inspect();
        var reflected=(Group)ReflectionInspection.Inspect(before);
        Assert.Equal(generated,reflected);
        foreach(var tree in new[]{generated,reflected})
        {
            Assert.Equal(6,tree.Children.Count);
            Assert.Equal("基底ID",MemberById(tree,"base.identity").Segment.RenderLabel(ja));
            Assert.Equal("Base identity",MemberById(tree,"base.identity").Segment.RenderLabel(en));
            Assert.Equal("Derived value",MemberById(tree,"Value").Segment.RenderLabel(ja));
            Assert.Equal("Derived field",MemberById(tree,"Field").Segment.RenderLabel(ja));
            foreach(var id in new[]{"IntBox","StringBox"})
                Assert.Equal("Generic item",MemberById((Group)MemberById(tree,id),"Item").Segment.RenderLabel(ja));
            var flags=Assert.IsType<Group>(MemberById(tree,"Flags"));
            Assert.Equal(GroupKind.Set,flags.Kind);
            Assert.Equal(new[]{"Flag B","フラグA"},flags.Children.Select(x=>x.Segment.RenderLabel(ja)).OrderBy(x=>x,StringComparer.Ordinal));
            Assert.Equal(new[]{"Flag B","フラグA"},flags.Children.Select(x=>Assert.IsType<Scalar>(x).RenderValue(ja)).OrderBy(x=>x,StringComparer.Ordinal));
        }
        var changes=new[]{Assert.Single(before.CompareStructure(after).Changes),Assert.Single(ReflectionInspection.CompareStructure(before,after).Changes),
            Assert.Single(generated.CompareStructure(after.Inspect()).Changes),Assert.Single(reflected.CompareStructure(ReflectionInspection.Inspect(after)).Changes)};
        foreach(var change in changes)
        {
            Assert.Equal(changes[0],change);
            Assert.Equal("Derived value",change.Path.LastSegment!.RenderLabel(ja));
        }
    }

    [Fact]
    public void Reflection_rejects_invalid_key_patterns_and_missing_accessors()
    {
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new InvalidResourcePattern(1)));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(new MissingResourceAccessor(1)));
    }
}
