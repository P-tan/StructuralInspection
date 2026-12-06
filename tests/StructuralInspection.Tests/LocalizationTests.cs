using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Resources;
using StructuralInspection;
using Xunit;

namespace StructuralInspection.Tests;

public static class Labels
{
    private static readonly ResourceManager Manager = new("StructuralInspection.Tests.Labels", typeof(Labels).Assembly);
    public static string Threshold => Manager.GetString(nameof(Threshold), CultureInfo.CurrentUICulture)!;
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
            var member = Assert.IsType<Member>(tree.Children.Single(n => n.Name is Member m && m.Id == "stable.threshold").Name);
            var diffMember = Assert.IsType<Member>(Assert.Single(before.Diff(after)).Path.Peek());
            Assert.Equal(new Member("stable.threshold"), member);
            Assert.Equal(member, diffMember);
            Assert.Equal(member.GetHashCode(), diffMember.GetHashCode());
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("Detection threshold", member.GetDisplayName());
            Assert.Equal("Detection threshold", diffMember.GetDisplayName());
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
            Assert.Equal("検出閾値", member.GetDisplayName());
            Assert.Equal("検出閾値", diffMember.GetDisplayName());
            Assert.Contains(tree.Children, x => x.Name is Member m && m.GetDisplayName() == "Window");
            Assert.Contains(tree.Children, x => x.Name is Member m && m.Id.EndsWith(".Untitled") && m.GetDisplayName() == m.Id);
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }
}
