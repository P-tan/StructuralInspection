using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Index = StructuralInspection.PathSegment.Index;
using Key = StructuralInspection.PathSegment.Key;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ResultInvariantTests
{
    private static readonly PathSegment Root = PathSegment.Root.Instance;
    private static readonly InspectionPath EmptyPath = InspectionPath.Root;
    private static Group Make(GroupKind kind, params InspectionNode[] children) =>
        new(Root,kind,children.ToImmutableArray(),
            kind is GroupKind.Map or GroupKind.Set or GroupKind.KeyedSequence ? InspectionEquality<int>.Default : null);

    [Fact]
    public void Manual_groups_reject_duplicate_names_even_when_values_differ()
    {
        foreach(var kind in Enum.GetValues<GroupKind>())
        {
            InspectionNode Item(int i,int value) => Scalar.Create(kind switch
            {
                GroupKind.Object => new Member(i.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                GroupKind.Sequence => new Index(i),
                _ => Key.Create(i)
            },value);
            var a=Item(0,2);
            var b=Item(0,3);
            Assert.Throws<ArgumentException>(()=>Make(kind,a,a));
            Assert.Throws<ArgumentException>(()=>Make(kind,a,b));
            var large=Enumerable.Range(0,9).Select(i=>Item(i,i)).Append(a).ToArray();
            Assert.Throws<ArgumentException>(()=>Make(kind,large));
        }
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Map,(InspectionNode)null!));
        Assert.Throws<ArgumentOutOfRangeException>(()=>Make((GroupKind)999));
        var node=Scalar.Create(Key.Create(1),2);
        Assert.Equal(Make(GroupKind.Map,node),Make(GroupKind.Map,node));
    }

    [Fact]
    public void Group_identity_kind_and_contiguous_indices_are_required()
    {
        var member=Scalar.Create(new Member("x"),1);
        var key=Scalar.Create(Key.Create(1),1);
        var zero=Scalar.Create(new Index(0),1);
        var two=Scalar.Create(new Index(2),2);
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Object,key));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Map,member));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Set,zero));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.KeyedSequence,member));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Sequence,key));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Sequence,zero,two));
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Sequence,two,zero));
        Assert.Equal(GroupKind.Sequence,Make(GroupKind.Sequence,zero).Kind);
    }

    [Fact]
    public void Object_equality_uses_member_identity_not_presentation_order()
    {
        var a=Scalar.Create(new Member("a"),1);
        var b=Scalar.Create(new Member("b"),2);
        var first=Make(GroupKind.Object,a,b);
        var second=Make(GroupKind.Object,b,a);
        Assert.Equal(first,second);
        Assert.Equal(first.GetHashCode(),second.GetHashCode());
        Assert.Equal(a,first.Children[0]);
        Assert.Equal(b,second.Children[0]);
        Assert.NotEqual(first,Make(GroupKind.Object,a,Scalar.Create(b.Segment,3)));
    }

    [Fact]
    public void Keyed_group_requires_one_identity_domain_and_policy()
    {
        var a=Scalar.Create(Key.Create(1),1);
        var b=Scalar.Create(Key.Create(2L),2);
        Assert.Throws<ArgumentException>(()=>Make(GroupKind.Map,a,b));
        var plain=Scalar.Create(Key.Create("a"),1);
        var insensitive=Scalar.Create(Key.Create("b",StringComparer.OrdinalIgnoreCase),2);
        Assert.Throws<ArgumentException>(()=>new Group(Root,GroupKind.Set,[plain,insensitive],InspectionEquality<string>.Default));
        Assert.Throws<ArgumentException>(()=>new Group(Root,GroupKind.Map,[a],InspectionEquality<long>.Default));
        Assert.Throws<ArgumentException>(()=>new Group(Root,GroupKind.Object,[],InspectionEquality<int>.Default));
        var empty=Make(GroupKind.Map);
        Assert.Equal(typeof(int),empty.KeyType);
        var other=new Group(Root,GroupKind.Map,[],InspectionEquality<long>.Default);
        Assert.Equal(CollectionPolicyChange.KeyEquality,Assert.IsType<Modified>(Assert.Single(empty.Diff(other))).PolicyChanges);
        var manual=Make(GroupKind.Map,a);
        var generated=ReflectionInspection.Inspect(new Dictionary<int,int>{{1,1}});
        Assert.Equal(manual,generated);
        Assert.Equal(manual.GetHashCode(),generated.GetHashCode());
        Assert.Empty(manual.Diff(generated));
    }

    [Fact]
    public void Invalid_presence_identifiers_and_indices_are_rejected()
    {
        Assert.Throws<ArgumentException>(()=>new Member(" "));
        Assert.Throws<ArgumentNullException>(()=>Key.Create<string>(null!));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Index(-1));
        Assert.Throws<ArgumentNullException>(()=>Scalar.Create(null!,1));
        Assert.Throws<ArgumentNullException>(()=>EmptyPath.Append(null!));
        Assert.Throws<ArgumentException>(()=>EmptyPath.Append(Root));
        var segment=new Index(0);
        var path=EmptyPath.Append(segment);
        var value=Scalar.Create<string?>(segment,null);
        Assert.Throws<ArgumentNullException>(()=>new Added(path,null!));
        Assert.Throws<ArgumentNullException>(()=>new Removed(path,null!));
        Assert.Throws<ArgumentNullException>(()=>new Modified(path,null!,value));
        Assert.Throws<ArgumentNullException>(()=>new Modified(path,value,null!));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Added(path,value,-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Removed(path,value,-1));
        Assert.Throws<ArgumentNullException>(()=>new Modified(null!,value,value));
        Assert.Throws<ArgumentException>(()=>new Added(path,value,1));
        Assert.Throws<ArgumentException>(()=>new Removed(path,value,1));
        Assert.Throws<ArgumentException>(()=>new Added(EmptyPath,Scalar.Create<string?>(Root,null)));
        Assert.Throws<ArgumentException>(()=>new Removed(EmptyPath,Scalar.Create<string?>(Root,null)));
        var added=new Added(path,value,0);
        Assert.Same(path,added.Path);
        Assert.Null(Assert.IsType<Scalar>(added.After).Value);
        Assert.Equal(0,added.AfterIndex);
        Assert.Equal(new Added(path,value),added);
    }

    [Fact]
    public void Reordered_requires_unique_equal_survivors_and_actual_order_change()
    {
        var a=Key.Create("a",StringComparer.OrdinalIgnoreCase);
        var b=Key.Create("b",StringComparer.OrdinalIgnoreCase);
        var upperA=Key.Create("A",StringComparer.OrdinalIgnoreCase);
        var upperB=Key.Create("B",StringComparer.OrdinalIgnoreCase);
        var c=Key.Create("c",StringComparer.OrdinalIgnoreCase);
        var change=new Reordered(EmptyPath,[a,b],[upperB,upperA]);
        Assert.Equal(a,change.BeforeOrder[0]);
        Assert.Equal(b,change.AfterOrder[0]);
        Assert.Null(ProjectionPresentation.ChangeDisplay(change,PresentationContext.Current));
        Assert.Equal(change,new Reordered(EmptyPath,[upperA,upperB],[b,a]));
        Assert.Equal(change.GetHashCode(),new Reordered(EmptyPath,[upperA,upperB],[b,a]).GetHashCode());
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,b],[upperA,upperB]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,a],[a,b]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,b],[b,b]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,b],[b,c]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,b],[a]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,null!],[b,a]));
        Assert.Throws<ArgumentException>(()=>new Reordered(EmptyPath,[a,b],[b,null!]));
    }

    [Fact]
    public void Typed_comparer_metadata_cannot_be_detached_from_its_raw_value()
    {
        const string source="""
            using StructuralInspection;
            static class InvalidCopies
            {
                static InspectionNode.Scalar S(InspectionNode.Scalar x) => x with { Value = "other" };
                static PathSegment.Key K(PathSegment.Key x) => x with { Value = 10 };
                static PathSegment.Member M(PathSegment.Member x) => x with { Id = "other" };
                static PathSegment.Index I(PathSegment.Index x) => x with { Position = -1 };
                static InspectionNode.Group G(InspectionNode.Group x) => x with { Children = default };
                static Change.Modified C(Change.Modified x) => x with { Before = null! };
                static InspectionNode N(InspectionNode x) => x with { Segment = null! };
            }
            """;
        var refs=((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(System.IO.Path.PathSeparator)
            .Append(typeof(Scalar).Assembly.Location)
            .Distinct().Select(p=>MetadataReference.CreateFromFile(p));
        var compilation=CSharpCompilation.Create("InvalidResultCopies",[CSharpSyntaxTree.ParseText(source)],refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,nullableContextOptions:NullableContextOptions.Enable));
        var errors=compilation.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error).ToArray();
        Assert.Equal(7,errors.Length);
        Assert.Equal(6,errors.Count(d=>d.Id=="CS0200"));
        Assert.Single(errors,d=>d.Id=="CS0272");
    }
}
