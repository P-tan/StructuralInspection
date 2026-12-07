using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record DisplayFlattenRoot(
    [property:Display(Name="")] DisplayFlattenPayload First,
    DisplayFlattenPayload Second);
public sealed record DisplayFlattenPayload(int Value);

[GenerateInspection]
public sealed record MultiMapPresentationRoot(
    [property:InspectionFormatter(typeof(KeyFormatter),Target=InspectionFormatTarget.Key)]
    [property:InspectionFormatter(typeof(UnitFormatter),Target=InspectionFormatTarget.Element)]
    IValueMultiMap<int,double> Values);

public sealed class PresentationScopeTests
{
    private static readonly PresentationContext Context=PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"));

    private static string VisiblePath(Change change)
        => string.Join("/",change.Path.RootFirst().Select(x=>x.GetDisplayName(Context)).Where(x=>x.Length!=0));

    private static IEnumerable<string> VisibleLeaves(ValueTree tree,string prefix="")
    {
        if(tree is Scalar)
        {
            yield return prefix;
            yield break;
        }
        foreach(var child in ((Group)tree).Children)
        {
            var name=child.Name.GetDisplayName(Context);
            var next=name.Length==0?prefix:prefix.Length==0?name:prefix+"/"+name;
            foreach(var leaf in VisibleLeaves(child.Value,next))yield return leaf;
        }
    }

    [Fact]
    public void Empty_display_name_suppresses_only_the_rendered_path_segment()
    {
        var a=new DisplayFlattenRoot(new(1),new(2));
        var b=new DisplayFlattenRoot(new(3),new(4));
        var tree=a.Inspect();
        var direct=a.Diff(b).ToArray();
        Assert.Equal(new[]{"Value","Second/Value"},direct.Select(VisiblePath));
        Assert.Equal(new[]{"Value","Second/Value"},VisibleLeaves(tree));
        Assert.Equal(new[]{"Value","Second/Value"},ReflectionInspection.Diff(a,b).Select(VisiblePath));
        Assert.Equal(new[]{"Value","Second/Value"},VisibleLeaves(ReflectionInspection.Inspect(a)));
        Assert.Equal(direct,tree.Diff(b.Inspect()).ToArray());
        Assert.Equal("First",Assert.IsType<Member>(direct[0].Path.RootFirst()[0]).Id);
        Assert.Equal(2,direct[0].Path.Count);
        Assert.IsType<Group>(Assert.IsType<Group>(tree).Children[0].Value);
    }

    [Fact]
    public void Empty_option_labels_may_collide_without_merging_member_identities()
    {
        var a=new DisplayFlattenRoot(new(1),new(2));
        var b=new DisplayFlattenRoot(new(3),new(4));
        var builder=InspectionOptions.CreateBuilder();
        builder.For<DisplayFlattenRoot>().Member(x=>x.Second).DisplayName("");
        var options=builder.Build();
        var tree=a.Inspect(options);
        var changes=a.Diff(b,options).ToArray();
        Assert.Equal(a.Inspect(),tree);
        Assert.Equal(a.Inspect().GetHashCode(),tree.GetHashCode());
        Assert.Equal(a.Diff(b).ToArray(),changes);
        Assert.Equal(new[]{"Value","Value"},changes.Select(VisiblePath));
        Assert.Equal(new[]{"Value","Value"},VisibleLeaves(tree));
        Assert.NotEqual(changes[0].Path,changes[1].Path);
        Assert.Equal(changes,ReflectionInspection.Diff(a,b,options).ToArray());
        Assert.Equal(new[]{"Value","Value"},ReflectionInspection.Diff(a,b,options).Select(VisiblePath));
        Assert.Equal(changes,tree.Diff(b.Inspect(options)).ToArray());
    }

    [Fact]
    public void Multimap_element_formatter_applies_to_inner_values_not_outer_map_or_set_identity()
    {
        var a=new MultiMapPresentationRoot(new ValueMultiMap<int,double>([new(1,1.2345)]));
        var b=new MultiMapPresentationRoot(new ValueMultiMap<int,double>([new(1,2.3456)]));
        var builder=InspectionOptions.CreateBuilder();
        builder.For<MultiMapPresentationRoot>().Member(x=>x.Values).DisplayName("Values");
        var options=builder.Build();
        var trees=new[]{a.Inspect(),a.Inspect(options),ReflectionInspection.Inspect(a),ReflectionInspection.Inspect(a,options)};
        foreach(var tree in trees)
        {
            Assert.Equal(trees[0],tree);
            var map=Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(tree).Children).Value);
            var entry=Assert.Single(map.Children);
            Assert.Equal("#1",entry.Name.GetDisplayName(Context));
            var item=Assert.Single(Assert.IsType<Group>(entry.Value).Children);
            Assert.Equal(1.2345.ToString("R",Context.Culture),item.Name.GetDisplayName(Context));
            Assert.Equal(1.2345.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(item.Value).GetDisplayValue(Context));
        }
        var changes=a.Diff(b).ToArray();
        Assert.Equal(2,changes.Length);
        foreach(var candidate in new[]{a.Diff(b,options),ReflectionInspection.Diff(a,b),ReflectionInspection.Diff(a,b,options),trees[0].Diff(b.Inspect())})
        {
            var actual=candidate.ToArray();
            Assert.Equal(changes,actual);
            Assert.Equal(changes.Select(VisiblePath),actual.Select(VisiblePath));
            Assert.Equal(1.2345.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(Assert.IsType<Removed>(actual[0]).Before).GetDisplayValue(Context));
            Assert.Equal(2.3456.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(Assert.IsType<Added>(actual[1]).After).GetDisplayValue(Context));
        }
    }

    [Fact]
    public void Flags_diff_retains_localized_bit_label_on_paths_and_payloads()
    {
        // Compare a real removed and added bit in each traversal direction.
        var a=LocalizedFlags.A;
        var b=LocalizedFlags.B;
        var changes=ReflectionInspection.Diff(a,b).ToArray();
        var before=Assert.IsType<Removed>(changes[0]);
        var after=Assert.IsType<Added>(changes[1]);
        Assert.Equal("Flag A",before.Path.Peek().GetDisplayName(Context));
        Assert.Equal("Flag A",Assert.IsType<Scalar>(before.Before).GetDisplayValue(Context));
        Assert.Equal("B",after.Path.Peek().GetDisplayName(Context));
        Assert.Equal("B",Assert.IsType<Scalar>(after.After).GetDisplayValue(Context));
        var added=Assert.IsType<Added>(ReflectionInspection.Diff(b,a).Last());
        Assert.Equal("Flag A",added.Path.Peek().GetDisplayName(Context));
        Assert.Equal("Flag A",Assert.IsType<Scalar>(added.After).GetDisplayValue(Context));
        Assert.Equal(changes,ReflectionInspection.Inspect(a).Diff(ReflectionInspection.Inspect(b)).ToArray());
    }
}
