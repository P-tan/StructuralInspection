using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record PolicyInvariantRoot(
    IReadOnlyList<string> Sequence,
    IReadOnlyDictionary<int,string> Map,
    IReadOnlySet<string> Set,
    IReadOnlyList<string> Queue);

[GenerateInspection]
public sealed record ErasedBclMap(IReadOnlyCollection<KeyValuePair<int,int>> Items);

public sealed class PolicyInvariantTests
{
    private static InspectionConfiguration Options(string id)
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase,id);
        return builder.Build();
    }

    [Fact]
    public void Empty_collections_retain_explicit_value_equality_independently_of_identity()
    {
        var root=new PolicyInvariantRoot([],new Dictionary<int,string>(),
            new HashSet<string>(),[]);
        var left=Options("left-v1");
        var right=Options("right-v1");
        var a=root.Inspect(left);
        var b=root.Inspect(right);
        Assert.Equal(a,ReflectionInspection.Inspect(root,left));
        Assert.Equal(b,ReflectionInspection.Inspect(root,right));
        Assert.NotEqual(a,b);
        var differences=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(4,differences.Length);
        Assert.All(differences,c=>
        {
            var modified=Assert.IsType<Modified>(c);
            Assert.Equal(CollectionPolicyChange.ValueEquality,modified.PolicyChanges);
            Assert.Equal(CollectionPolicyChange.ValueEquality,
                Assert.IsType<Group>(modified.Before).GetPolicyChanges(Assert.IsType<Group>(modified.After)));
        });
        Assert.Empty(a.CompareStructure(root.Inspect(Options("left-v1"))).Changes);
        Assert.Equal(a.GetHashCode(),root.Inspect(Options("left-v1")).GetHashCode());
    }

    [Fact]
    public void Collection_identity_policy_transition_keeps_configured_scalar_policy()
    {
        var options=Options("value-v1");
        var a=new PolicyMap(new Dictionary<string,string>(StringComparer.Ordinal){{"a","v"}});
        var b=new PolicyMap(new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"a","V"}});
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        var change=Assert.IsType<Modified>(Assert.Single(changes));
        Assert.Equal(CollectionPolicyChange.KeyEquality,change.PolicyChanges);
        Assert.Same(StringComparer.OrdinalIgnoreCase,Assert.IsType<Scalar>(Assert.Single(Assert.IsType<Group>(change.Before).Children)).Policy.Comparer);
        Assert.Equal(changes,before.CompareStructure(after).Changes.ToArray());
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(before,ReflectionInspection.Inspect(a,options));
        Assert.Equal(after,ReflectionInspection.Inspect(b,options));
    }

    [Fact]
    public void Default_comparer_option_does_not_invent_group_policy_identity()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(EqualityComparer<string>.Default);
        var value=new PolicyInvariantRoot(["a"],new Dictionary<int,string>{{1,"b"}},
            new HashSet<string>{"c"},["d"]);
        Assert.Equal(value.Inspect(),value.Inspect(builder.Build()));
        Assert.Equal(value.Inspect(),ReflectionInspection.Inspect(value,builder.Build()));
    }

    [Fact]
    public void Erased_bcl_dictionary_is_not_a_positional_collection()
    {
        var map=new ErasedBclMap(new Dictionary<int,int>{{1,2}});
        var sequence=new ErasedBclMap([new(1,2)]);
        Assert.Throws<NotSupportedException>(()=>map.Inspect().EnumerateNodes().ToArray());
        Assert.Throws<NotSupportedException>(()=>sequence.CompareStructure(map).Changes.ToArray());
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.Inspect(map).EnumerateNodes().ToArray());
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.CompareStructure(sequence,map).Changes.ToArray());
        Assert.IsType<Group>(sequence.Inspect());
        Assert.Empty(sequence.CompareStructure(sequence).Changes);
    }

    [Fact]
    public void Runtime_keyed_helper_cannot_construct_invalid_group_shapes()
    {
        var root=PathSegment.Root.Instance;
        var child=Scalar.Create(Element.Create(1),1);
        foreach(var kind in new[]{GroupKind.Object,GroupKind.Sequence,(GroupKind)999})
            Assert.ThrowsAny<ArgumentException>(()=>new Group(root,kind,[child],InspectionEquality<int>.Default));
        var empty=new Group(root,GroupKind.Map,[],InspectionEquality<int>.Default);
        Assert.Equal(typeof(int),empty.KeyType);
    }

    [Fact]
    public void Reorder_requires_homogeneous_typed_identity_policy()
    {
        var root=InspectionPath.Root;
        var a=Element.Create(1);
        var b=Element.Create(2L);
        Assert.Throws<ArgumentException>(()=>new Reordered(root,[a,b],[b,a]));
        var c=Element.Create("a",StringComparer.Ordinal);
        var d=Element.Create("b",StringComparer.OrdinalIgnoreCase);
        Assert.Throws<ArgumentException>(()=>new Reordered(root,[c,d],[d,c]));
    }
}
