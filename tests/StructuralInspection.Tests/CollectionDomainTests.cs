using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using System.Collections.Immutable;
using Xunit;
namespace StructuralInspection.Tests;

[GenerateInspection] public sealed record ErasedSequence(IReadOnlyCollection<int> Items);
[GenerateInspection] public sealed record ErasedKeyed(IReadOnlyCollection<Peak> Items);
[GenerateInspection] public sealed record ErasedPriority(IReadOnlyCollection<(int,int)> Items);
[GenerateInspection] public sealed record DomainMulti(IValueMultiMap<string,int> Items);
[GenerateInspection] public sealed record DomainMap(IReadOnlyDictionary<string,IValueSet<int>> Items);
[GenerateInspection] public sealed record SupportedMapOfSets(IReadOnlyDictionary<string,HashSet<int>> Items);
[GenerateInspection] public sealed record PolicyList(IReadOnlyCollection<string> Items);
[GenerateInspection] public sealed record PolicyMap(IReadOnlyDictionary<string,string> Items);

public sealed class CollectionDomainTests
{
    private static Group Child(InspectionNode value)=>Assert.IsType<Group>(Assert.IsType<Group>(value).Children[0]);
    [Fact]
    public void Ordered_sequence_domains_are_normalized_in_enumeration_order()
    {
        IReadOnlyCollection<int>[] domains =
            [new ValueArray<int>([1,2]), new ValueList<int>([1,2]),
             new ValueStack<int>([1,2]), new ValueQueue<int>([1,2]), new ValueDeque<int>([1,2])];
        foreach (var domain in domains)
        {
            var next = new ErasedSequence(domain);
            var positional = new ErasedSequence(domain.ToArray());
            Assert.Equal(GroupKind.Sequence, Child(next.Inspect()).Kind);
            Assert.Equal(positional.Inspect(), next.Inspect());
            Assert.Equal(positional.Inspect().GetHashCode(), next.Inspect().GetHashCode());
            Assert.Empty(positional.CompareStructure(next).Changes);
        }
        Assert.Empty(new ErasedSequence(ValueStack<int>.Empty).CompareStructure(new ErasedSequence(ValueQueue<int>.Empty)).Changes);
    }

    [Fact]
    public void Keyed_sequence_domain_is_normalized()
    {
        var a = new ErasedKeyed(new ValueList<Peak>([new Peak(1,1)]));
        var b = new ErasedKeyed(new ValueDeque<Peak>([new Peak(1,1)]));
        Assert.Equal(GroupKind.KeyedSequence, Child(a.Inspect()).Kind);
        Assert.Equal(a.Inspect(), b.Inspect());
        Assert.Empty(a.CompareStructure(b).Changes);
        var next = new ErasedKeyed(new ValueDeque<Peak>([new Peak(1,2)]));
        Assert.IsType<Modified>(Assert.Single(b.CompareStructure(next).Changes));
    }

    [Fact]
    public void Explicit_map_of_sets_is_supported_unknown_map_policy_is_rejected()
    {
        var map = new Dictionary<string,HashSet<int>>(StringComparer.OrdinalIgnoreCase) { ["a"] = [1] };
        var other = new Dictionary<string,HashSet<int>>(StringComparer.OrdinalIgnoreCase) { ["A"] = [2] };
        var a = new SupportedMapOfSets(map);
        var b = new SupportedMapOfSets(other);
        Assert.Equal(GroupKind.Map,Child(a.Inspect()).Kind);
        Assert.Equal(GroupKind.Set,Assert.IsType<Group>(Child(a.Inspect()).Children[0]).Kind);
        Assert.Equal(a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray(),a.CompareStructure(b).Changes.ToArray());
        Assert.Equal(a.CompareStructure(b).Changes.ToArray(),ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        var unsupported = new DomainMulti(new ValueMultiMap<string,int>([new("a",1)]));
        Assert.Throws<NotSupportedException>(()=>unsupported.Inspect().EnumerateNodes().ToArray());
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.Inspect(unsupported).EnumerateNodes().ToArray());
        Assert.Throws<NotSupportedException>(()=>new ErasedSequence(new ValueSet<int>([1])).Inspect().EnumerateNodes().ToArray());
        Assert.Throws<NotSupportedException>(()=>new ErasedSequence([1]).CompareStructure(new ErasedSequence(new HashSet<int>{1})).Changes.ToArray());
        var erased = new ErasedPriority(new ValuePriorityQueue<int,int>([(1,1)]));
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<(int,int)>().Atomic();
        var options=builder.Build();
        Assert.Equal(new ErasedPriority([(1,1)]).Inspect(options),erased.Inspect(options));
        Assert.Empty(new ErasedPriority([(1,1)]).CompareStructure(erased,options).Changes);
    }

    [Fact]
    public void Policy_changes_report_original_identity_even_if_display_is_identical()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        var a=new PolicyList(new ValueArray<string>([],p));
        var b=new PolicyList(ValueArray<string>.Empty);
        Assert.Empty(a.CompareStructure(b).Changes); // erased sequence does not inherit a hidden native comparer
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(p);
        var options=builder.Build();
        Assert.Empty(new PolicyList(new ValueArray<string>(["A"],p)).CompareStructure(new PolicyList(["a"]),options).Changes);
        var left=new PolicyMap(ImmutableDictionary.Create<string,string>(p,p).Add("A","X"));
        var right=new PolicyMap(ImmutableDictionary.Create<string,string>().Add("A","X"));
        var change=Assert.IsType<Modified>(Assert.Single(left.CompareStructure(right).Changes));
        Assert.Equal(CollectionPolicyChange.KeyEquality|CollectionPolicyChange.ValueEquality,change.PolicyChanges);
        var child=Assert.IsType<Scalar>(Child(left.Inspect()).Children[0]);
        Assert.Same(p,Assert.IsType<SegmentKey>(child.Segment).Policy.Comparer);
        Assert.Same(p,child.Policy.Comparer);
        Assert.Equal(typeof(string),child.DeclaredType);
        Assert.Throws<NotSupportedException>(()=>new PolicyMap(new ValueDictionary<string,string>([new("A","X")],p,p)).Inspect().EnumerateNodes().ToArray());
    }

    [Fact]
    public void Explicit_sequence_of_queue_entries_does_not_infer_ordering_policy()
    {
        IReadOnlyCollection<(int,int)> first = new ValuePriorityQueue<int,int>([]);
        var a=new ErasedPriority(first);
        var b=new ErasedPriority([]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<(int,int)>().Atomic();
        var options=builder.Build();
        Assert.Empty(a.CompareStructure(b,options).Changes);
        Assert.Equal(a.Inspect(options),b.Inspect(options));
    }
}
