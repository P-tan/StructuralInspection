using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Key = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[Flags]
public enum Permission : byte
{
    [Display(Name = "No permissions")] None = 0,
    [Display(Name = nameof(Labels.Enabled), ResourceType = typeof(Labels))] Read = 1,
    [Display(Name = "Write label")] Write = 2,
    Execute = 4,
    [Display(Name = "Composite label")] ReadWrite = Read | Write,
    Alias = Read
}

[Flags]
public enum SignedFlags : sbyte { Low = 1, High = sbyte.MinValue, All = -1 }
[Flags]
public enum Signed16Flags : short { High = short.MinValue }
[Flags]
public enum Signed32Flags : int { High = int.MinValue }
[Flags]
public enum Signed64Flags : long { High = long.MinValue }
[Flags]
public enum WideFlags : ulong { High = 1UL << 63 }

[GenerateInspection]
public sealed record FlagSettings(
    Permission Flags,
    Permission? Optional,
    [property: InspectionAtomic] Permission Atomic,
    [property: InspectionAtomic] Permission? AtomicOptional,
    IReadOnlyDictionary<Permission, int> Map,
    IReadOnlySet<Permission> Set);

[GenerateInspection]
public sealed record WidthSettings(SignedFlags Signed8, Signed16Flags Signed16,
    Signed32Flags Signed32, Signed64Flags Signed64, WideFlags Unsigned64);

public sealed class FlagsTests
{
    private static readonly CultureInfo Ja = CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    private static FlagSettings Sample => new(Permission.ReadWrite, Permission.ReadWrite,
        Permission.ReadWrite, Permission.ReadWrite,
        new Dictionary<Permission, int> { [Permission.ReadWrite] = 1 },
        new HashSet<Permission> { Permission.ReadWrite });

    private static InspectionNode Child(Group tree, string name) =>
        tree.Children.Single(c => c.Segment is Member m && m.Id == name);

    private static Group GetFlags(FlagSettings settings, string name = "Flags") =>
        Assert.IsType<Group>(Child(Assert.IsType<Group>(settings.Inspect()), name));

    [Fact]
    public void Composites_and_aliases_expand_to_unique_typed_bits()
    {
        var group = GetFlags(Sample);
        Assert.Equal(GroupKind.Set, group.Kind);
        Assert.Equal(new[] { Permission.Read, Permission.Write }, group.Children.Select(c => Assert.IsType<Permission>(Assert.IsType<Key>(c.Segment).Value)));
        Assert.Equal(new[] { Permission.Read, Permission.Write }, group.Children.Select(c => (Permission)Assert.IsType<Scalar>(c).Value!));
        Assert.Equal(new[] { "有効", "Write label" }, group.Children.Select(c => c.Segment.RenderLabel(Ja)));
        Assert.Equal(new[] { "Enabled label", "Write label" }, group.Children.Select(c => Assert.IsType<Scalar>(c).RenderValue(En)));
        Assert.Empty(Sample.CompareStructure(Sample with { Flags = Permission.Alias | Permission.Write }).Changes);
        Assert.Empty(GetFlags(Sample with { Flags = Permission.None }).Children);
        Assert.Equal(2, GetFlags(Sample, "Optional").Children.Count);
        Assert.Equal(group.Children[0].Segment, Key.Create(Permission.Read));
    }

    [Fact]
    public void Diff_emits_only_added_and_removed_bits()
    {
        var changes = Sample.CompareStructure(Sample with { Flags = Permission.Read | Permission.Execute }).Changes;
        Assert.Collection(changes,
            change =>
            {
                var removed=Assert.IsType<Removed>(change);
                Assert.Equal(Key.Create(Permission.Write), removed.Path.LastSegment!);
                Assert.Equal("Write label", Assert.IsType<Scalar>(removed.Before).RenderValue(Ja));
                 Assert.Null(removed.BeforeIndex);
            },
            change =>
            {
                var added=Assert.IsType<Added>(change);
                Assert.Equal(Key.Create(Permission.Execute), added.Path.LastSegment!);
                Assert.Equal(Permission.Execute, Assert.IsType<Scalar>(added.After).Value);
                 Assert.Null(added.AfterIndex);
            });
        var nullable = Assert.IsType<Modified>(Assert.Single(Sample.CompareStructure(Sample with { Optional = null }).Changes));
        Assert.Equal(GroupKind.Set, Assert.IsType<Group>(nullable.Before).Kind);
        Assert.Null(Assert.IsType<Scalar>(nullable.After).Value);
        Assert.Equal(2, Sample.CompareStructure(Sample with { Optional = Permission.None }).Changes.Count());
    }

    [Fact]
    public void Atomic_values_and_composite_keys_use_localized_bit_labels()
    {
        var tree = Assert.IsType<Group>(Sample.Inspect());
        var atomic = Assert.IsType<Scalar>(Child(tree, "Atomic"));
        Assert.Equal(Permission.ReadWrite, atomic.Value);
        Assert.Equal("有効, Write label", atomic.RenderValue(Ja));
        Assert.Equal("Enabled label" + De.TextInfo.ListSeparator + " Write label", atomic.RenderValue(De));
        Assert.Equal(atomic.RenderValue(Ja), Assert.IsType<Scalar>(Child(tree, "AtomicOptional")).RenderValue(Ja));
        foreach (var name in new[] { "Map", "Set" })
        {
            var element = Assert.Single(Assert.IsType<Group>(Child(tree, name)).Children);
            Assert.Equal(Key.Create(Permission.ReadWrite), element.Segment);
            Assert.Equal(atomic.RenderValue(Ja), element.Segment.RenderLabel(Ja));
        }
        var setItem = Assert.Single(Assert.IsType<Group>(Child(tree, "Set")).Children);
        Assert.Equal(GroupKind.Set, Assert.IsType<Group>(setItem).Kind);
        var change = Assert.IsType<Modified>(Assert.Single(Sample.CompareStructure(Sample with { Atomic = Permission.None }).Changes));
        Assert.Equal("No permissions", Assert.IsType<Scalar>(change.After).RenderValue(Ja));
        var atomicNull = Assert.IsType<Modified>(Assert.Single(Sample.CompareStructure(Sample with { AtomicOptional = null }).Changes));
        Assert.Equal("有効, Write label", Assert.IsType<Scalar>(atomicNull.Before).RenderValue(Ja));
        Assert.Null(Assert.IsType<Scalar>(atomicNull.After).Value);
    }

    [Fact]
    public void Unknown_bits_are_not_lost_and_signed_values_respect_underlying_width()
    {
        var unknown = (Permission)128;
        var group = GetFlags(Sample with { Flags = Permission.Read | unknown });
        Assert.Equal(unknown, Assert.IsType<Key>(group.Children[1].Segment).Value);
        Assert.Equal("128", group.Children[1].Segment.RenderLabel(Ja));
        var removed = Assert.Single((Sample with { Flags = Permission.Read | unknown }).CompareStructure(Sample with { Flags = Permission.Read }).Changes);
        Assert.Equal(Key.Create(unknown), removed.Path.LastSegment!);

        var widths = new WidthSettings(SignedFlags.All, Signed16Flags.High, Signed32Flags.High, Signed64Flags.High, WideFlags.High);
        var tree = Assert.IsType<Group>(widths.Inspect());
        var signed = Assert.IsType<Group>(Child(tree, "Signed8"));
        Assert.Equal(8, signed.Children.Count);
        Assert.Equal(SignedFlags.High, Assert.IsType<Key>(signed.Children[^1].Segment).Value);
        Assert.Equal(Signed16Flags.High, Assert.IsType<Key>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed16")).Children).Segment).Value);
        Assert.Equal(Signed32Flags.High, Assert.IsType<Key>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed32")).Children).Segment).Value);
        Assert.Equal(Signed64Flags.High, Assert.IsType<Key>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed64")).Children).Segment).Value);
        Assert.Equal(WideFlags.High, Assert.IsType<Key>(Assert.Single(Assert.IsType<Group>(Child(tree, "Unsigned64")).Children).Segment).Value);
        Assert.Equal(7, widths.CompareStructure(widths with { Signed8 = SignedFlags.High }).Changes.Count());
    }
}
