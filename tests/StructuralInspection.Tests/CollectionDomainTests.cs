using ValueCollections;
using Xunit;
namespace StructuralInspection.Tests;

[GenerateInspection] public sealed record ErasedSequence(IReadOnlyCollection<int> Items);
[GenerateInspection] public sealed record ErasedKeyed(IReadOnlyCollection<Peak> Items);
[GenerateInspection] public sealed record ErasedPriority(IReadOnlyCollection<(int,int)> Items);
[GenerateInspection] public sealed record DomainMulti(IValueMultiMap<string,int> Items);
[GenerateInspection] public sealed record DomainMap(IReadOnlyDictionary<string,IValueSet<int>> Items);
[GenerateInspection] public sealed record PolicyList(IReadOnlyCollection<string> Items);
[GenerateInspection] public sealed record PolicyMap(IReadOnlyDictionary<string,string> Items);

public sealed class CollectionDomainTests
{
    private static Group Child(ValueTree value)=>Assert.IsType<Group>(Assert.IsType<Group>(value).Children[0].Value);
    [Fact]
    public void Sequence_domains_are_preserved_and_cross_domain_changes_are_explicit()
    {
        var a=new ErasedSequence(new ValueArray<int>([1,2]));
        var b=new ErasedSequence(new ValueList<int>([1,2]));
        Assert.Empty(a.Diff(b));Assert.Equal(a.Inspect(),b.Inspect());
        IReadOnlyCollection<int>[] domains=[new ValueStack<int>([1,2]),new ValueQueue<int>([1,2]),new ValueDeque<int>([1,2])];
        GroupKind[] kinds=[GroupKind.Stack,GroupKind.Queue,GroupKind.Deque];
        for(int i=0;i<domains.Length;i++)
        {
            var next=new ErasedSequence(domains[i]);
            Assert.Equal(kinds[i],Child(next.Inspect()).Kind);
            Assert.NotEqual(a.Inspect(),next.Inspect());
            Assert.Equal(CollectionPolicyChange.Domain,Assert.Single(a.Diff(next)).PolicyChanges);
            Assert.Empty(next.Diff(new ErasedSequence(domains[i])));
        }
        Assert.Equal(CollectionPolicyChange.Domain,Assert.Single(
            new ErasedSequence(ValueStack<int>.Empty).Diff(new ErasedSequence(ValueQueue<int>.Empty))).PolicyChanges);
    }

    [Fact]
    public void Keyed_sequence_domain_is_preserved()
    {
        var a=new ErasedKeyed(new ValueList<Peak>([new Peak(1,1)]));
        var b=new ErasedKeyed(new ValueDeque<Peak>([new Peak(1,1)]));
        Assert.Equal(CollectionPolicyChange.Domain,Assert.Single(a.Diff(b)).PolicyChanges);
        var next=new ErasedKeyed(new ValueDeque<Peak>([new Peak(1,2)]));
        Assert.Equal(ChangeKind.Modified,Assert.Single(b.Diff(next)).Kind);
    }

    [Fact]
    public void Multimap_is_distinct_and_erased_nonsequence_domains_are_rejected()
    {
        var a=new DomainMulti(new ValueMultiMap<string,int>([new("a",1)]));
        var b=new DomainMap(new ValueDictionary<string,IValueSet<int>>([new("a",new ValueSet<int>([1]))]));
        Assert.Equal(GroupKind.MultiMap,Child(a.Inspect()).Kind);
        Assert.NotEqual(Child(a.Inspect()),Child(b.Inspect()));
        Assert.Throws<NotSupportedException>(()=>new ErasedSequence(new ValueSet<int>([1])).Inspect());
        Assert.Throws<NotSupportedException>(()=>new ErasedSequence([1]).Diff(new ErasedSequence(new HashSet<int>{1})).ToArray());
        var erased=new ErasedPriority(new ValuePriorityQueue<int,int>([(1,1)]));
        Assert.Throws<NotSupportedException>(()=>erased.Inspect());
        Assert.Throws<NotSupportedException>(()=>new ErasedPriority([(1,1)]).Diff(erased).ToArray());
    }

    [Fact]
    public void Policy_changes_report_original_identity_even_if_display_is_identical()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        var a=new PolicyList(new ValueArray<string>([],p));
        var b=new PolicyList(ValueArray<string>.Empty);
        var c=Assert.Single(a.Diff(b));
        Assert.Equal(CollectionPolicyChange.ValueEquality,c.PolicyChanges);
        Assert.Same(p,Assert.IsType<Group>(c.Before).CustomValueComparer);
        Assert.Null(Assert.IsType<Group>(c.After).CustomValueComparer);
        var left=new PolicyMap(new ValueDictionary<string,string>([new("A","X")],p,p));
        var right=new PolicyMap(new ValueDictionary<string,string>([new("A","X")]));
        Assert.Equal(CollectionPolicyChange.KeyEquality|CollectionPolicyChange.ValueEquality,Assert.Single(left.Diff(right)).PolicyChanges);
        var child=Child(left.Inspect()).Children[0];
        Assert.Same(p,Assert.IsType<Element>(child.Name).CustomEqualityComparer);
        Assert.Same(p,Assert.IsType<Scalar>(child.Value).CustomEqualityComparer);
        Assert.Equal(typeof(string),Assert.IsType<Scalar>(child.Value).CustomEqualityType);
        var p2=StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture,true);
        Assert.Equal(CollectionPolicyChange.ValueEquality,Assert.Single(a.Diff(new PolicyList(new ValueArray<string>([],p2)))).PolicyChanges);
    }

    [Fact]
    public void Priority_order_change_is_visible_for_empty_queues()
    {
        var p=StringComparer.Ordinal;
        var a=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([],p,p,p));
        var reverse=Comparer<string>.Create((x,y)=>p.Compare(y,x));
        var b=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([],reverse,p,p));
        var c=Assert.Single(a.Diff(b));
        Assert.Equal(CollectionPolicyChange.Ordering,c.PolicyChanges);
        Assert.Same(reverse,Assert.IsType<Group>(c.After).OrderingComparer);
    }
}
