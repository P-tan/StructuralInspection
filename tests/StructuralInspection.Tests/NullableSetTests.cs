using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record NullableSetSample(IReadOnlySet<string?> Items);
[GenerateInspection]
public sealed record NullableIntSetSample(IReadOnlySet<int?> Items);

public sealed class NullableSetTests
{
    private static readonly ValueStack<PathSegment> Root = ValueStack<PathSegment>.Empty;

    [Fact]
    public void Null_is_a_present_typed_set_identity_and_value()
    {
        var a = new NullableSetSample(new HashSet<string?> { null, "a" });
        var b = new NullableSetSample(new HashSet<string?> { "a" });
        var group = Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(a.Inspect()).Children).Value);
        var child = Assert.Single(group.Children, c => c.Name is Element { Key: null });
        Assert.Equal(typeof(string), Assert.IsType<Element>(child.Name).KeyType);
        Assert.Equal(Element.CreateSetElement<string?>(null),child.Name);
        Assert.Equal(Scalar.Create<string?>(null),child.Value);
        Assert.Equal("(null)",child.Name.GetDisplayName(System.Globalization.CultureInfo.InvariantCulture));
        var removed = Assert.IsType<Removed>(Assert.Single(a.Diff(b)));
        Assert.Equal(child.Name,removed.Path.Peek());
        Assert.Equal(child.Value,removed.Before);
        Assert.Null(removed.BeforeIndex);
        Assert.Equal(removed,Assert.Single(a.Inspect().Diff(b.Inspect())));
        var added=Assert.IsType<Added>(Assert.Single(b.Diff(a)));
        Assert.Equal(removed.Path,added.Path);
        Assert.Equal(removed.Before,added.After);
        Assert.Equal(added,Assert.Single(b.Inspect().Diff(a.Inspect())));
        Assert.Equal(a.Inspect(),new NullableSetSample(new HashSet<string?> {"a",null}).Inspect());
        Assert.Empty(a.Diff(new NullableSetSample(new HashSet<string?> {"a",null})));
    }

    [Fact]
    public void Nullable_value_type_set_keeps_identity_domain()
    {
        var a=new NullableIntSetSample(new HashSet<int?>{null,1});
        var b=new NullableIntSetSample(new HashSet<int?>{1,2});
        var changes=a.Diff(b).ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Equal(changes,a.Inspect().Diff(b.Inspect()).ToArray());
        Assert.Equal(typeof(int?),Assert.IsType<Element>(changes[0].Path.Peek()).KeyType);
        Assert.Null(Assert.IsType<Element>(changes[0].Path.Peek()).Key);
        Assert.Equal(typeof(int?),Assert.IsType<Element>(changes[1].Path.Peek()).KeyType);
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
        var change=Assert.IsType<Modified>(Assert.Single(a.Diff(b)));
        Assert.Equal(emptyKey,change.Path.Peek());
        Assert.Equal(Scalar.Create<string?>(null),change.Before);
        Assert.Equal(Scalar.Create(""),change.After);
        Assert.NotEqual(a.Inspect(),b.Inspect());
        Assert.Equal(change,Assert.Single(a.Inspect().Diff(b.Inspect())));
    }

    [Fact]
    public void Nullable_set_identity_does_not_relax_explicit_key_invariants()
    {
        Assert.Throws<ArgumentNullException>(()=>new Element(null!));
        Assert.Throws<ArgumentNullException>(()=>Element.Create<string>(null!));
        var key=Element.CreateSetElement<string?>(null);
        var child=new NamedValue(key,Scalar.Create<string?>(null));
        Assert.Equal(child,Assert.Single(new Group(GroupKind.Set,[child]).Children));
        Assert.Throws<ArgumentException>(()=>new Group(GroupKind.Map,[child]));
        Assert.Throws<ArgumentException>(()=>new Group(GroupKind.KeyedSequence,[child]));
        var other=Element.Create("other");
        Assert.Throws<ArgumentException>(()=>new Reordered(Root,[key,other],[other,key]));
        Assert.Throws<ArgumentException>(()=>InspectionRuntime.InspectKeyed(
            new string[]{null!},static x=>x,static x=>Scalar.Create(x),GroupKind.KeyedSequence));
    }
}
