using System.ComponentModel.DataAnnotations;
using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;

using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record DisplayFlattenRoot(
    [property:Display(Name="")] DisplayFlattenPayload First,
    DisplayFlattenPayload Second);
public sealed record DisplayFlattenPayload(int Value);

[GenerateInspection]
public sealed record MultiMapPresentationRoot(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)]
    IReadOnlyDictionary<int,SetPresentationPayload> Values);
public sealed record SetPresentationPayload(
    [property:PresentationFormatter(typeof(UnitFormatter),Target=PresentationFormatTarget.Element)]
    IReadOnlySet<double> Items);

public sealed class PresentationScopeTests
{
    private static readonly PresentationContext Context=PresentationContext.ForCulture(CultureInfo.GetCultureInfo("fr-FR"));

    private static string VisiblePath(Change change)
        => string.Join("/",change.Path.Select(x=>x.RenderLabel(Context)).Where(x=>x.Length!=0));

    private static IEnumerable<string> VisibleLeaves(InspectionNode tree,string prefix="")
    {
        if(tree is Scalar)
        {
            yield return prefix;
            yield break;
        }
        foreach(var child in ((Group)tree).Children)
        {
            var name=child.Segment.RenderLabel(Context);
            var next=name.Length==0?prefix:prefix.Length==0?name:prefix+"/"+name;
            foreach(var leaf in VisibleLeaves(child,next))yield return leaf;
        }
    }

    [Fact]
    public void Empty_display_name_suppresses_only_the_rendered_path_segment()
    {
        var a=new DisplayFlattenRoot(new(1),new(2));
        var b=new DisplayFlattenRoot(new(3),new(4));
        var tree=a.Inspect();
        var direct=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(new[]{"Value","Second/Value"},direct.Select(VisiblePath));
        Assert.Equal(new[]{"Value","Second/Value"},VisibleLeaves(tree));
        Assert.Equal(new[]{"Value","Second/Value"},ReflectionInspection.CompareStructure(a,b).Changes.Select(VisiblePath));
        Assert.Equal(new[]{"Value","Second/Value"},VisibleLeaves(ReflectionInspection.Inspect(a)));
        Assert.Equal(direct,tree.CompareStructure(b.Inspect()).Changes.ToArray());
        Assert.Equal("First",Assert.IsType<Member>(direct[0].Path.First()).Id);
        Assert.Equal(2,direct[0].Path.Count);
        Assert.IsType<Group>(Assert.IsType<Group>(tree).Children[0]);
    }

    [Fact]
    public void Empty_option_labels_may_collide_without_merging_member_identities()
    {
        var a=new DisplayFlattenRoot(new(1),new(2));
        var b=new DisplayFlattenRoot(new(3),new(4));
        var builder=PresentationConfiguration.CreateBuilder();
        builder.For<DisplayFlattenRoot>().Member(x=>x.Second).DisplayName("");
        var options=builder.Build();
        var tree=a.Inspect();
        var changes=a.CompareStructure(b).Changes.ToArray();
        foreach(var comparison in new[]{a.CompareStructure(b),ReflectionInspection.CompareStructure(a,b)})
        {
            var view=comparison.Project();
            Assert.Equal(changes,comparison.Changes.ToArray());
            Assert.All(view.Before!.Children,row=>Assert.Equal("",row.GetDisplayName(Context,options)));
            Assert.All(view.After!.Children,row=>Assert.Equal("Value",Assert.Single(row.Children).GetDisplayName(Context,options)));
            Assert.NotEqual(changes[0].Path,changes[1].Path);
            Assert.Equal(tree,comparison.Before);
            Assert.Equal(tree.GetHashCode(),comparison.Before.GetHashCode());
        }
        Assert.Equal(changes,tree.CompareStructure(b.Inspect()).Changes.ToArray());
    }

    [Fact]
    public void Explicit_map_of_sets_formats_inner_values_not_outer_map_or_set_identity()
    {
        var a=new MultiMapPresentationRoot(new Dictionary<int,SetPresentationPayload>{{1,new(new HashSet<double>{1.2345})}});
        var b=new MultiMapPresentationRoot(new Dictionary<int,SetPresentationPayload>{{1,new(new HashSet<double>{2.3456})}});
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<MultiMapPresentationRoot>().Member(x=>x.Values).Include();
        var options=builder.Build();
        var trees=new[]{a.Inspect(),a.Inspect(options),ReflectionInspection.Inspect(a),ReflectionInspection.Inspect(a,options)};
        foreach(var tree in trees)
        {
            Assert.Equal(trees[0],tree);
            var map=Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(tree).Children));
            var entry=Assert.Single(map.Children);
            Assert.Equal("#1",entry.Segment.RenderLabel(Context));
            var item=Assert.Single(Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(entry).Children)).Children);
            Assert.Equal(1.2345.ToString("R",Context.Culture),item.Segment.RenderLabel(Context));
            Assert.Equal(1.2345.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(item).RenderValue(Context));
        }
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        foreach(var candidate in new[]{a.CompareStructure(b,options).Changes,ReflectionInspection.CompareStructure(a,b).Changes,ReflectionInspection.CompareStructure(a,b,options).Changes,trees[0].CompareStructure(b.Inspect()).Changes})
        {
            var actual=candidate.ToArray();
            Assert.Equal(changes,actual);
            Assert.Equal(changes.Select(VisiblePath),actual.Select(VisiblePath));
            Assert.Equal(1.2345.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(Assert.IsType<Removed>(actual[0]).Before).RenderValue(Context));
            Assert.Equal(2.3456.ToString("F3",Context.Culture)+" mg/L",Assert.IsType<Scalar>(Assert.IsType<Added>(actual[1]).After).RenderValue(Context));
        }
    }

    [Fact]
    public void Flags_diff_retains_localized_bit_label_on_paths_and_payloads()
    {
        // Compare a real removed and added bit in each traversal direction.
        var a=LocalizedFlags.A;
        var b=LocalizedFlags.B;
        var changes=ReflectionInspection.CompareStructure(a,b).Changes.ToArray();
        var before=Assert.IsType<Removed>(changes[0]);
        var after=Assert.IsType<Added>(changes[1]);
        Assert.Equal("Flag A",before.Path.LastSegment!.RenderLabel(Context));
        Assert.Equal("Flag A",Assert.IsType<Scalar>(before.Before).RenderValue(Context));
        Assert.Equal("B",after.Path.LastSegment!.RenderLabel(Context));
        Assert.Equal("B",Assert.IsType<Scalar>(after.After).RenderValue(Context));
        var added=Assert.IsType<Added>(ReflectionInspection.CompareStructure(b,a).Changes.Last());
        Assert.Equal("Flag A",added.Path.LastSegment!.RenderLabel(Context));
        Assert.Equal("Flag A",Assert.IsType<Scalar>(added.After).RenderValue(Context));
        Assert.Equal(changes,ReflectionInspection.Inspect(a).CompareStructure(ReflectionInspection.Inspect(b)).Changes.ToArray());
    }
}
