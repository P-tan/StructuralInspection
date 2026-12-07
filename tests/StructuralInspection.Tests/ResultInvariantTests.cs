using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ResultInvariantTests
{
    [Fact]
    public void Manual_groups_reject_duplicate_names_even_when_values_differ()
    {
        NamedValue a=new(new Element(1),new Scalar(2));
        NamedValue b=new(new Element(1),new Scalar(3));
        foreach(var kind in Enum.GetValues<GroupKind>())
        {
            Assert.Throws<ArgumentException>(()=>new Group(kind,[a,a]));
            Assert.Throws<ArgumentException>(()=>new Group(kind,[a,b]));
            var large=Enumerable.Range(0,9).Select(i=>new NamedValue(new Element(i),new Scalar(i))).Append(a).ToValueArray();
            Assert.Throws<ArgumentException>(()=>new Group(kind,large));
        }
        Assert.Throws<ArgumentException>(()=>new Group(GroupKind.Map,new ValueArray<NamedValue>([a],new ChildComparer())));
        Assert.Throws<ArgumentException>(()=>new Group(GroupKind.Map,[null!]));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Group((GroupKind)999,[]));
        Assert.Equal(new Group(GroupKind.Map,[a]),new Group(GroupKind.Map,[a]));
    }

    [Fact]
    public void Group_identity_kind_and_contiguous_indices_are_required()
    {
        NamedValue member = new(new Member("x"), new Scalar(1));
        NamedValue element = new(new Element(1), new Scalar(1));
        NamedValue zero = new(new Index(0), new Scalar(1));
        NamedValue two = new(new Index(2), new Scalar(2));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Object, [element]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Map, [member]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Set, [zero]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.KeyedSequence, [member]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Sequence, [element]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Sequence, [zero, two]));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Sequence, [two, zero]));
        Assert.Equal(GroupKind.Sequence, new Group(GroupKind.Sequence, [zero]).Kind);
    }

    [Fact]
    public void Object_equality_uses_member_identity_not_presentation_order()
    {
        NamedValue a = new(new Member("a"), new Scalar(1));
        NamedValue b = new(new Member("b"), new Scalar(2));
        var first = new Group(GroupKind.Object, [a, b]);
        var second = new Group(GroupKind.Object, [b, a]);
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(a, first.Children[0]);
        Assert.Equal(b, second.Children[0]);
        Assert.NotEqual(first, new Group(GroupKind.Object, [a, new NamedValue(b.Name, new Scalar(3))]));
    }

    [Fact]
    public void Keyed_group_requires_one_identity_domain_and_policy()
    {
        var a = new NamedValue(Element.Create(1), Scalar.Create(1));
        var b = new NamedValue(Element.Create(2L), Scalar.Create(2));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Map, [a,b]));
        var plain = new NamedValue(Element.Create("a"), Scalar.Create(1));
        var insensitive = new NamedValue(Element.Create("b", StringComparer.OrdinalIgnoreCase), Scalar.Create(2));
        Assert.Throws<ArgumentException>(() => new Group(GroupKind.Set, [plain,insensitive]));
        Assert.Throws<ArgumentException>(() => Group.CreateKeyed<long>(GroupKind.Map, [a]));
        Assert.Throws<ArgumentException>(() => Group.CreateKeyed<int>(GroupKind.Object, []));
        var empty = Group.CreateKeyed<int>(GroupKind.Map, []);
        Assert.Equal(typeof(int), empty.KeyType);
        Assert.Equal(CollectionPolicyChange.KeyEquality, Assert.Single(empty.Diff(Group.CreateKeyed<long>(GroupKind.Map, []))).PolicyChanges);
        var manual = Group.CreateKeyed<int>(GroupKind.Map, [a]);
        Assert.Equal(manual, new Group(GroupKind.Map, [a]));
        var generated = InspectionRuntime.InspectKeyed(new[] {1}, static x=>x, static x=>Scalar.Create(x), GroupKind.Map);
        Assert.Equal(manual, generated);
        Assert.Equal(manual.GetHashCode(),generated.GetHashCode());
        Assert.Empty(manual.Diff(generated));
    }

    [Fact]
    public void Invalid_presence_identifiers_and_indices_are_rejected()
    {
        Assert.Throws<ArgumentException>(()=>new Member(" "));
        Assert.Throws<ArgumentNullException>(()=>new Element(null!));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Index(-1));
        Assert.Throws<ArgumentNullException>(()=>new NamedValue(null!,new Scalar(1)));
        Assert.Throws<ArgumentNullException>(()=>new NamedValue(new Member("x"),null!));
        var path=ValueStack<PathSegment>.Empty;
        var value=new Scalar(null);
        Assert.Throws<ArgumentNullException>(()=>new Added(path,null!));
        Assert.Throws<ArgumentNullException>(()=>new Removed(path,null!));
        Assert.Throws<ArgumentNullException>(()=>new Modified(path,null!,value));
        Assert.Throws<ArgumentNullException>(()=>new Modified(path,value,null!));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Added(path,value,-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Removed(path,value,-1));
        Assert.Throws<ArgumentNullException>(()=>new Modified(null!,value,value));
        Assert.Throws<ArgumentException>(()=>new Modified(new ValueStack<PathSegment>([],new PathComparer()),value,value));
        Change added=new Added(path,value,0);
        Assert.Equal(ChangeKind.Added,added.Kind);
        Assert.Same(path,added.Path);
        Assert.Null(added.Before);
        Assert.Null(Assert.IsType<Scalar>(Assert.IsType<Added>(added).After).Value);
        Assert.Null(added.BeforeIndex);
        Assert.Equal(0,added.AfterIndex);

    }

    [Fact]
    public void Reordered_requires_unique_equal_survivors_and_actual_order_change()
    {
        var path=ValueStack<PathSegment>.Empty;
        var a=Element.Create("a",StringComparer.OrdinalIgnoreCase);
        var b=Element.Create("b",StringComparer.OrdinalIgnoreCase);
        var upperA=Element.Create("A",StringComparer.OrdinalIgnoreCase);
        var upperB=Element.Create("B",StringComparer.OrdinalIgnoreCase);
        var c=Element.Create("c",StringComparer.OrdinalIgnoreCase);
        var change=new Reordered(path,[a,b],[upperB,upperA]);
        Assert.Equal(ChangeKind.Reordered,change.Kind);
        Assert.Equal(a,change.BeforeOrder[0]);
        Assert.Equal(b,change.AfterOrder[0]);
        Assert.Null(change.Before);
        Assert.Null(change.After);
        Assert.Null(change.GetScalarDisplay(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(change,new Reordered(path,[upperA,upperB],[b,a]));
        Assert.Equal(change.GetHashCode(),new Reordered(path,[upperA,upperB],[b,a]).GetHashCode());
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,b],[upperA,upperB]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,a],[a,b]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,b],[b,b]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,b],[b,c]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,b],[a]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,null!],[b,a]));
        Assert.Throws<ArgumentException>(()=>new Reordered(path,[a,b],[b,null!]));
    }

    [Fact]
    public void Typed_comparer_metadata_cannot_be_detached_from_its_raw_value()
    {
        const string source="""
            using StructuralInspection;
            static class InvalidCopies
            {
                static Scalar S(Scalar x) => x with { Value = "other" };
                static Element E(Element x) => x with { Key = 10 };
                static Member M(Member x) => x with { Id = "other" };
                static Index I(Index x) => x with { Position = -1 };
                static NamedValue N(NamedValue x) => x with { Name = null! };
                static Change C(Change x) => x with { Before = null };
            }
            """;
        var refs=((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Scalar).Assembly.Location).Append(typeof(ValueStack<int>).Assembly.Location)
            .Distinct().Select(p=>MetadataReference.CreateFromFile(p));
        var compilation=CSharpCompilation.Create("InvalidResultCopies",[CSharpSyntaxTree.ParseText(source)],refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,nullableContextOptions:NullableContextOptions.Enable));
        var errors=compilation.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error).ToArray();
        Assert.Equal(6,errors.Length);
        Assert.All(errors,d=>Assert.Equal("CS0200",d.Id));
    }

    private sealed class PathComparer : IEqualityComparer<PathSegment>
    {
        public bool Equals(PathSegment? a,PathSegment? b)=>object.Equals(a,b);
        public int GetHashCode(PathSegment x)=>x.GetHashCode();
    }
    private sealed class ChildComparer : IEqualityComparer<NamedValue>
    {
        public bool Equals(NamedValue? a,NamedValue? b)=>object.Equals(a,b);
        public int GetHashCode(NamedValue x)=>x.GetHashCode();
    }
}
