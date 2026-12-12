using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record NullableSetSample(IReadOnlySet<string?> Items);
[GenerateInspection]
public sealed record NullableIntSetSample(IReadOnlySet<int?> Items);

public sealed class NullableSetTests
{
    private static readonly InspectionPath Root = InspectionPath.Root;

    [Fact]
    public void Null_is_a_present_typed_set_identity_and_value()
    {
        var a = new NullableSetSample(new HashSet<string?> { null, "a" });
        var b = new NullableSetSample(new HashSet<string?> { "a" });
        var group = Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(a.Inspect()).Children));
        var child = Assert.Single(group.Children, c => c.Segment is Element { Value: null });
        Assert.Equal(typeof(string), Assert.IsType<Element>(child.Segment).KeyType);
        Assert.Equal(Element.CreateSetElement<string?>(null),child.Segment);
        Assert.Equal(Scalar.Create<string?>(child.Segment,null),child);
        Assert.Equal("(null)",child.Segment.RenderLabel(System.Globalization.CultureInfo.InvariantCulture));
        var removed = Assert.IsType<Removed>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal(child.Segment,removed.Path.LastSegment!);
        Assert.Equal(child,removed.Before);
        Assert.Null(removed.BeforeIndex);
        Assert.Equal(removed,Assert.Single(a.Inspect().CompareStructure(b.Inspect()).Changes));
        var added=Assert.IsType<Added>(Assert.Single(b.CompareStructure(a).Changes));
        Assert.Equal(removed.Path,added.Path);
        Assert.Equal(removed.Before,added.After);
        Assert.Equal(added,Assert.Single(b.Inspect().CompareStructure(a.Inspect()).Changes));
        Assert.Equal(a.Inspect(),new NullableSetSample(new HashSet<string?> {"a",null}).Inspect());
        Assert.Empty(a.CompareStructure(new NullableSetSample(new HashSet<string?> {"a",null})).Changes);
    }

    [Fact]
    public void Nullable_value_type_set_keeps_identity_domain()
    {
        var a=new NullableIntSetSample(new HashSet<int?>{null,1});
        var b=new NullableIntSetSample(new HashSet<int?>{1,2});
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Equal(changes,a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray());
        Assert.Equal(typeof(int?),Assert.IsType<Element>(changes[0].Path.LastSegment!).KeyType);
        Assert.Null(Assert.IsType<Element>(changes[0].Path.LastSegment!).Value);
        Assert.Equal(typeof(int?),Assert.IsType<Element>(changes[1].Path.LastSegment!).KeyType);
    }

    private sealed class NullAliasComparer : IEqualityComparer<string?>
    {
        public bool Equals(string? x,string? y)=>StringComparer.Ordinal.Equals(x??"",y??"");
        public int GetHashCode(string? value)=>string.IsNullOrEmpty(value)?0:StringComparer.Ordinal.GetHashCode(value);
    }

    [Fact]
    public void Native_null_alias_comparer_matches_identity_but_not_projected_value()
    {
        var comparer=new NullAliasComparer();
        var a=new NullableSetSample(new HashSet<string?>(comparer){null});
        var b=new NullableSetSample(new HashSet<string?>(comparer){""});
        var nullKey=Element.CreateSetElement<string?>(null,comparer);
        var emptyKey=Element.CreateSetElement<string?>("",comparer);
        Assert.Equal(nullKey,emptyKey);
        Assert.Equal(nullKey.GetHashCode(),emptyKey.GetHashCode());
        var change=Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b).Changes));
        Assert.Equal(emptyKey,change.Path.LastSegment!);
        Assert.Equal(Scalar.Create<string?>(nullKey,null),change.Before);
        Assert.Equal(Scalar.Create(emptyKey,""),change.After);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(change,Assert.Single(a.Inspect().CompareStructure(b.Inspect()).Changes));
    }

    [Fact]
    public void Nullable_set_identity_does_not_relax_explicit_key_invariants()
    {
        Assert.Throws<ArgumentNullException>(()=>Element.Create<string>(null!));
        var key=Element.CreateSetElement<string?>(null);
        var child=Scalar.Create<string?>(key,null);
        var policy=InspectionEquality<string?>.Default;
        var root=PathSegment.Root.Instance;
        Assert.Equal(child,Assert.Single(new Group(root,GroupKind.Set,[child],policy).Children));
        Assert.Throws<ArgumentException>(()=>new Group(root,GroupKind.Map,[child],policy));
        Assert.Throws<ArgumentException>(()=>new Group(root,GroupKind.KeyedSequence,[child],policy));
        var other=Element.Create("other");
        Assert.Throws<ArgumentException>(()=>new Reordered(Root,[key,other],[other,key]));
        var schema=StructuralInspection.Generated.GeneratedSchemaFactory.KeyedSequence<string[],string,string>(
            x=>x,()=>StructuralInspection.Generated.GeneratedSchema<string>.Scalar(null,null,null),x=>x);
        Assert.Throws<ArgumentException>(()=>schema.Inspect([null!]));
    }
}
