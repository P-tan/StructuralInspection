using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V2TypedPolicyTests
{
    private sealed class ParityComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => (x & 1) == (y & 1);
        public int GetHashCode(int value) => value & 1;
    }

    [Fact]
    public void Declared_domains_distinguish_null_and_boxed_values()
    {
        var nullable = Scalar.Create<int?>(PathSegment.Root.Instance,7);
        var integral = Scalar.Create(PathSegment.Root.Instance,7);
        Assert.Equal(typeof(int?), nullable.DeclaredType);
        Assert.Equal(typeof(int), integral.DeclaredType);
        Assert.NotEqual(nullable, integral);
        Assert.Equal(nullable, Scalar.Create<int?>(PathSegment.Root.Instance,7));
        Assert.Equal(nullable.GetHashCode(), Scalar.Create<int?>(PathSegment.Root.Instance,7).GetHashCode());

        var nullString = Scalar.Create<string?>(PathSegment.Root.Instance,null);
        var nullInteger = Scalar.Create<int?>(PathSegment.Root.Instance,null);
        Assert.Null(nullString.Value);
        Assert.Equal(typeof(string), nullString.DeclaredType);
        Assert.Equal(typeof(int?), nullInteger.DeclaredType);
        Assert.NotEqual(nullString, nullInteger);
        Assert.Equal(nullString, Scalar.Create<string?>(PathSegment.Root.Instance,null));
        Assert.NotEqual(nullInteger, nullable);
        Assert.NotEqual(Scalar.Create<object>(PathSegment.Root.Instance,7), integral);
        Assert.NotEqual(Scalar.Create(PathSegment.Root.Instance,7L), integral);
    }

    [Fact]
    public void Default_floating_point_policy_obeys_typed_equality()
    {
        var first = Scalar.Create(PathSegment.Root.Instance,double.NaN);
        var second = Scalar.Create(PathSegment.Root.Instance,BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000000001UL)));
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        var positiveZero = Scalar.Create(PathSegment.Root.Instance,0d);
        var negativeZero = Scalar.Create(PathSegment.Root.Instance,-0d);
        Assert.Equal(positiveZero, negativeZero);
        Assert.Equal(positiveZero.GetHashCode(), negativeZero.GetHashCode());
        Assert.NotEqual(Scalar.Create(PathSegment.Root.Instance,1d), Scalar.Create(PathSegment.Root.Instance,double.BitIncrement(1d)));
    }

    [Fact]
    public void Policy_identity_is_independent_of_comparer_type()
    {
        var a = new ParityComparer();
        var b = new ParityComparer();
        Assert.Equal(Scalar.Create(PathSegment.Root.Instance,1, a), Scalar.Create(PathSegment.Root.Instance,3, a));
        Assert.NotEqual(Scalar.Create(PathSegment.Root.Instance,1, a), Scalar.Create(PathSegment.Root.Instance,1, b));

        var namedA = Scalar.Create(PathSegment.Root.Instance,1, a, "parity-v1");
        var namedB = Scalar.Create(PathSegment.Root.Instance,3, b, "parity-v1");
        Assert.Equal("parity-v1", namedA.Policy.ExplicitId);
        Assert.Equal(namedA, namedB);
        Assert.Equal(namedA.GetHashCode(), namedB.GetHashCode());
        Assert.NotEqual(namedA, Scalar.Create(PathSegment.Root.Instance,1, b, "parity-v2"));
        Assert.NotEqual(namedA, Scalar.Create(PathSegment.Root.Instance,1, b, "Parity-v1"));
        Assert.NotEqual(Element.Create(1,a,"parity-v1"),Element.Create(1,b,"Parity-v1"));
        Assert.NotEqual(namedA, Scalar.Create(PathSegment.Root.Instance,1, a));
        Assert.NotEqual(namedA, Scalar.Create(PathSegment.Root.Instance,1));
        Assert.Throws<ArgumentException>(() => Scalar.Create(PathSegment.Root.Instance,1, a, " "));
    }

    [Fact]
    public void Key_identity_has_its_own_typed_policy()
    {
        var first = Element.Create("abc", StringComparer.OrdinalIgnoreCase);
        var second = Element.Create("ABC", StringComparer.OrdinalIgnoreCase);
        Assert.Equal(typeof(string), first.KeyType);
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, Element.Create("abc", StringComparer.Ordinal));
        Assert.NotEqual(first, Element.Create<object>("abc"));
        Assert.NotEqual(Scalar.Create(PathSegment.Root.Instance,"abc"), Scalar.Create(PathSegment.Root.Instance,"ABC"));
        Assert.Equal(Element.Create(1, new ParityComparer(), "parity"),
            Element.Create(3, new ParityComparer(), "parity"));
        Assert.Throws<ArgumentNullException>(() => Element.Create<string>(null!));
    }

    [Fact]
    public void Typed_policy_obeys_equality_laws_on_small_domain()
    {
        var comparer = new ParityComparer();
        var values = Enumerable.Range(-2, 5).Select(x => Scalar.Create(PathSegment.Root.Instance,x, comparer)).ToArray();
        foreach (var a in values)
        {
            Assert.True(a.Equals(a));
            foreach (var b in values)
            {
                Assert.Equal(a.Equals(b), b.Equals(a));
                if (!a.Equals(b)) continue;
                Assert.Equal(a.GetHashCode(), b.GetHashCode());
                foreach (var c in values)
                    if (b.Equals(c)) Assert.Equal(a, c);
            }
        }
    }
}
