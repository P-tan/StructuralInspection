using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;

// Standalone spike executed in a packed consumer under Native AOT.
// Descriptors mimic what a future generator emits; no runtime model scanning
// or expression compilation is used by this prototype.
internal static class V2AotProbe
{
    private readonly record struct Sample(int Channel, string Name)
    {
        public readonly int Id = Channel * 10;
    }

    private interface IMember<T>
    {
        bool Equal(T before, T after);
    }

    private sealed class Member<T, TValue>(
        Func<T, TValue> getter, IEqualityComparer<TValue> comparer) : IMember<T>
    {
        public bool Equal(T before, T after)
            => comparer.Equals(getter(before), getter(after));
    }

    private static Func<T, TValue> Resolve<T, TValue>(
        Expression<Func<T, TValue>> selector,
        string name, MemberTypes kind, Func<T, TValue> generatedGetter)
    {
        if (selector.Body is not MemberExpression
            {
                Expression: ParameterExpression parameter
            } member
            || parameter != selector.Parameters[0]
            || member.Member.DeclaringType != typeof(T)
            || member.Member.Name != name
            || member.Member.MemberType != kind)
            throw new ArgumentException("Selector does not match generated descriptor.", nameof(selector));

        return generatedGetter;
    }

    private static Func<T, (T1, T2)> Compose<T, T1, T2>(
        Func<T, T1> first, Func<T, T2> second)
        => item =>
        {
            var a = first(item);
            var b = second(item);
            if (a is null || b is null)
                throw new ArgumentException("Null key component.");
            return (a, b);
        };

    private sealed class KeyComparer : IEqualityComparer<(string, int)>
    {
        public bool Equals((string, int) x, (string, int) y)
            => StringComparer.OrdinalIgnoreCase.Equals(x.Item1, y.Item1)
                && x.Item2 == y.Item2;

        public int GetHashCode((string, int) value)
            => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(value.Item1), value.Item2);
    }

    private static void Require(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException(description);
    }

    public static void Run()
    {
        // Exercise the actual internal typed result-node factories from the
        // packed assembly in the existing test-only friend consumer.
        var root = StructuralInspection.PathSegment.Root.Instance;
        var left = StructuralInspection.InspectionNode.Scalar.Create<string>(root,"abc", StringComparer.OrdinalIgnoreCase);
        var right = StructuralInspection.InspectionNode.Scalar.Create<string>(root,"ABC", StringComparer.OrdinalIgnoreCase);
        Require(left.Equals(right) && left.GetHashCode() == right.GetHashCode(), "Typed scalar policy");
        Require(!StructuralInspection.InspectionNode.Scalar.Create<int?>(root,7).Equals(StructuralInspection.InspectionNode.Scalar.Create(root,7)),
            "Distinct declared domains");
        var k1 = StructuralInspection.PathSegment.Key.Create(("abc", 10), new KeyComparer(), "tuple-v1");
        var k2 = StructuralInspection.PathSegment.Key.Create(("ABC", 10), new KeyComparer(), "tuple-v1");
        Require(k1.Equals(k2) && k1.GetHashCode() == k2.GetHashCode(), "Typed key semantic policy");

        // Actual options API: metadata-only selector registration and snapshot creation.
        var builder = StructuralInspection.InspectionConfiguration.CreateBuilder();
        builder.For<Sample>().Member(x => x.Id).Ignore();
        var firstOptions = builder.Build();
        builder.For<Sample>().KeyBy(x => (x.Name, x.Id), new KeyComparer(), "tuple-v1");
        var secondOptions = builder.Build();
        Require(!ReferenceEquals(firstOptions, secondOptions), "Independent options snapshots");
        try
        {
            builder.For<Sample>().Member(x => x.Id).Include();
            throw new InvalidOperationException("Conflicting option was accepted.");
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("Conflicting Projection rules", StringComparison.Ordinal))
        {
            // Expected conflict.
        }

        var name = Resolve<Sample, string>(x => x.Name, nameof(Sample.Name),
            MemberTypes.Property, static x => x.Name);
        var id = Resolve<Sample, int>(x => x.Id, nameof(Sample.Id),
            MemberTypes.Field, static x => x.Id);
        IMember<Sample>[] members =
        [
            new Member<Sample, string>(name, StringComparer.OrdinalIgnoreCase),
            new Member<Sample, int>(id, EqualityComparer<int>.Default)
        ];

        var a = new Sample(1, "abc");
        var b = new Sample(2, "ABC");
        Require(members[0].Equal(a, b), "Typed string comparer");
        Require(!members[1].Equal(a, b), "Typed field comparison");

        var key = Compose(name, id);
        var index = new Dictionary<(string, int), Sample>(new KeyComparer())
        {
            [key(a)] = a,
            [key(b)] = b
        };
        Require(index[("ABC", 10)] == a, "Composite key comparer and hash");
        Require(index[("abc", 20)] == b, "Composite key lookup");

        try
        {
            _ = key(default);
            throw new InvalidOperationException("Null component was accepted.");
        }
        catch (ArgumentException)
        {
            // Expected; default struct has a null Name.
        }

        try
        {
            _ = Resolve<Sample, int>(x => x.Id + 1, nameof(Sample.Id),
                MemberTypes.Field, static x => x.Id);
            throw new InvalidOperationException("Computed selector was accepted.");
        }
        catch (ArgumentException)
        {
            // Expected; only direct member access is accepted.
        }
    }
}
