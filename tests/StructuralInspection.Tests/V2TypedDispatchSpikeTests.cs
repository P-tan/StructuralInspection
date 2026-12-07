using System.Linq.Expressions;
using System.Reflection;
using Xunit;

namespace StructuralInspection.Tests;

// Feasibility tests only: these are not the public v2 API.
public sealed class V2TypedDispatchSpikeTests
{
    private sealed record Sample(int Channel, int Id, double Area);

    private interface IMember<T>
    {
        bool Equal(T before, T after);
    }

    private sealed class Member<T, TValue>(Func<T, TValue> getter,
        IEqualityComparer<TValue> comparer) : IMember<T>
    {
        public bool Equal(T before, T after) =>
            comparer.Equals(getter(before), getter(after));
    }

    private static Func<T, TValue> PropertyGetter<T, TValue>(
        Expression<Func<T, TValue>> selector)
    {
        if (selector.Body is not MemberExpression
            {
                Member: PropertyInfo property,
                Expression: ParameterExpression parameter
            } || parameter != selector.Parameters[0]
            || property.GetMethod is not { IsStatic: false } method
            || property.GetIndexParameters().Length != 0)
            throw new ArgumentException("Direct readable instance property required.", nameof(selector));

        // Class accessor feasibility only. Struct/field and AOT capability
        // must be tested separately; do not use this as the final selector API.
        return method.CreateDelegate<Func<T, TValue>>();
    }

    private static Func<T, (T1, T2)> Compose<T, T1, T2>(
        Func<T, T1> first, Func<T, T2> second)
        => value => (first(value), second(value));

    private static Dictionary<TKey, T> BuildIndex<T, TKey>(
        IEnumerable<T> source, Func<T, TKey> key) where TKey : notnull
    {
        var result = new Dictionary<TKey, T>();
        foreach (var item in source)
            result.Add(key(item), item);
        return result;
    }

    [Fact]
    public void Heterogeneous_member_plan_keeps_typed_scalar_comparers()
    {
        IMember<Sample>[] members =
        [
            new Member<Sample, int>(PropertyGetter<Sample, int>(x => x.Id),
                EqualityComparer<int>.Default),
            new Member<Sample, double>(PropertyGetter<Sample, double>(x => x.Area),
                EqualityComparer<double>.Default)
        ];

        var before = new Sample(1, 2, 100);
        var after = before with { Area = 200 };
        Assert.True(members[0].Equal(before, after));
        Assert.False(members[1].Equal(before, after));
        Assert.All(members, m => Assert.True(m.Equal(before, before)));
    }

    [Fact]
    public void Single_and_composite_keys_share_a_typed_index_algorithm()
    {
        Sample[] values = [new(1, 7, 10), new(2, 7, 20)];
        var single = PropertyGetter<Sample, int>(x => x.Id);
        var composite = Compose(PropertyGetter<Sample, int>(x => x.Channel), single);

        Assert.Throws<ArgumentException>(() => BuildIndex(values, single));
        var index = BuildIndex(values, composite);
        Assert.Equal(10d, index[(1, 7)].Area);
        Assert.Equal(20d, index[(2, 7)].Area);
        Assert.Equal(2, index.Count);
    }

    [Fact]
    public void Selectors_do_not_execute_computations()
    {
        Assert.Throws<ArgumentException>(() => PropertyGetter<Sample, int>(x => x.Id + 1));
    }
}
