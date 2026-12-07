using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;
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

    private static ValueTree Child(Group tree, string name) =>
        tree.Children.Single(c => c.Name is Member m && m.Id.EndsWith("." + name, StringComparison.Ordinal)).Value;

    private static Group GetFlags(FlagSettings settings, string name = "Flags") =>
        Assert.IsType<Group>(Child(Assert.IsType<Group>(settings.Inspect()), name));

    [Fact]
    public void Composites_and_aliases_expand_to_unique_typed_bits()
    {
        var group = GetFlags(Sample);
        Assert.Equal(GroupKind.Set, group.Kind);
        Assert.Equal(new[] { Permission.Read, Permission.Write }, group.Children.Select(c => (Permission)Assert.IsType<Element>(c.Name).Key));
        Assert.Equal(new[] { Permission.Read, Permission.Write }, group.Children.Select(c => (Permission)Assert.IsType<Scalar>(c.Value).Value!));
        Assert.Equal(new[] { "有効", "Write label" }, group.Children.Select(c => c.Name.GetDisplayName(Ja)));
        Assert.Equal(new[] { "Enabled label", "Write label" }, group.Children.Select(c => Assert.IsType<Scalar>(c.Value).GetDisplayValue(En)));
        Assert.Empty(Sample.Diff(Sample with { Flags = Permission.Alias | Permission.Write }));
        Assert.Empty(GetFlags(Sample with { Flags = Permission.None }).Children);
        Assert.Equal(2, GetFlags(Sample, "Optional").Children.Count);
        Assert.Equal(group.Children[0].Name, Element.Create(Permission.Read));
    }

    [Fact]
    public void Diff_emits_only_added_and_removed_bits()
    {
        var changes = Sample.Diff(Sample with { Flags = Permission.Read | Permission.Execute });
        Assert.Collection(changes,
            removed =>
            {
                Assert.Equal(ChangeKind.Removed, removed.Kind);
                Assert.Equal(Element.Create(Permission.Write), removed.Path.Peek());
                Assert.Equal("Write label", Assert.IsType<Scalar>(removed.Before).GetDisplayValue(Ja));
                Assert.Null(removed.After);
                Assert.Null(removed.BeforeIndex);
            },
            added =>
            {
                Assert.Equal(ChangeKind.Added, added.Kind);
                Assert.Equal(Element.Create(Permission.Execute), added.Path.Peek());
                Assert.Equal(Permission.Execute, Assert.IsType<Scalar>(added.After).Value);
                Assert.Null(added.Before);
                Assert.Null(added.AfterIndex);
            });
        var nullable = Assert.Single(Sample.Diff(Sample with { Optional = null }));
        Assert.Equal(ChangeKind.Modified, nullable.Kind);
        Assert.Equal(GroupKind.Set, Assert.IsType<Group>(nullable.Before).Kind);
        Assert.Null(Assert.IsType<Scalar>(nullable.After).Value);
        Assert.Equal(2, Sample.Diff(Sample with { Optional = Permission.None }).Count());
    }

    [Fact]
    public void Atomic_values_and_composite_keys_use_localized_bit_labels()
    {
        var tree = Assert.IsType<Group>(Sample.Inspect());
        var atomic = Assert.IsType<Scalar>(Child(tree, "Atomic"));
        Assert.Equal(Permission.ReadWrite, atomic.Value);
        Assert.Equal("有効, Write label", atomic.GetDisplayValue(Ja));
        Assert.Equal("Enabled label" + De.TextInfo.ListSeparator + " Write label", atomic.GetDisplayValue(De));
        Assert.Equal(atomic.GetDisplayValue(Ja), Assert.IsType<Scalar>(Child(tree, "AtomicOptional")).GetDisplayValue(Ja));
        foreach (var name in new[] { "Map", "Set" })
        {
            var element = Assert.Single(Assert.IsType<Group>(Child(tree, name)).Children);
            Assert.Equal(Element.Create(Permission.ReadWrite), element.Name);
            Assert.Equal(atomic.GetDisplayValue(Ja), element.Name.GetDisplayName(Ja));
        }
        var setItem = Assert.Single(Assert.IsType<Group>(Child(tree, "Set")).Children);
        Assert.Equal(GroupKind.Set, Assert.IsType<Group>(setItem.Value).Kind);
        var change = Assert.Single(Sample.Diff(Sample with { Atomic = Permission.None }));
        Assert.Equal(ChangeKind.Modified, change.Kind);
        Assert.Equal("No permissions", Assert.IsType<Scalar>(change.After).GetDisplayValue(Ja));
        var atomicNull = Assert.Single(Sample.Diff(Sample with { AtomicOptional = null }));
        Assert.Equal("有効, Write label", Assert.IsType<Scalar>(atomicNull.Before).GetDisplayValue(Ja));
        Assert.Null(Assert.IsType<Scalar>(atomicNull.After).Value);
    }

    [Fact]
    public void Unknown_bits_are_not_lost_and_signed_values_respect_underlying_width()
    {
        var unknown = (Permission)128;
        var group = GetFlags(Sample with { Flags = Permission.Read | unknown });
        Assert.Equal(unknown, Assert.IsType<Element>(group.Children[1].Name).Key);
        Assert.Equal("128", group.Children[1].Name.GetDisplayName(Ja));
        var removed = Assert.Single((Sample with { Flags = Permission.Read | unknown }).Diff(Sample with { Flags = Permission.Read }));
        Assert.Equal(Element.Create(unknown), removed.Path.Peek());

        var widths = new WidthSettings(SignedFlags.All, Signed16Flags.High, Signed32Flags.High, Signed64Flags.High, WideFlags.High);
        var tree = Assert.IsType<Group>(widths.Inspect());
        var signed = Assert.IsType<Group>(Child(tree, "Signed8"));
        Assert.Equal(8, signed.Children.Count);
        Assert.Equal(SignedFlags.High, Assert.IsType<Element>(signed.Children[^1].Name).Key);
        Assert.Equal(Signed16Flags.High, Assert.IsType<Element>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed16")).Children).Name).Key);
        Assert.Equal(Signed32Flags.High, Assert.IsType<Element>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed32")).Children).Name).Key);
        Assert.Equal(Signed64Flags.High, Assert.IsType<Element>(Assert.Single(Assert.IsType<Group>(Child(tree, "Signed64")).Children).Name).Key);
        Assert.Equal(WideFlags.High, Assert.IsType<Element>(Assert.Single(Assert.IsType<Group>(Child(tree, "Unsigned64")).Children).Name).Key);
        Assert.Equal(7, widths.Diff(widths with { Signed8 = SignedFlags.High }).Count());
    }
}
