namespace StructuralInspection;

public static partial class InspectionRuntime
{
    // Native value comparers supply defaults for scalar projection only.
    // A native collection policy never changes the declared decomposition.
    private static IEqualityComparer<T> EffectiveValueComparer<T>(IEqualityComparer<T> comparer, bool scalar)
        => scalar ? comparer : EqualityComparer<T>.Default;

    private static bool SameComparer<T>(IEqualityComparer<T> before, IEqualityComparer<T> after)
        => ReferenceEquals(before, after) ||
           InspectionIdentity.SamePolicy(InspectionIdentity.CreateTyped(before), InspectionIdentity.CreateTyped(after));

    private static bool PolicyEquals<T>(T before, T after, IEqualityComparer<T> comparer)
        => before is null || after is null ? before is null && after is null : comparer.Equals(before, after);

    // Dictionary cannot accept null keys, even when a native set can. A typed
    // value wrapper preserves native comparer semantics without boxing keys or
    // reserving an out-of-band key that could collide with a real element.
    private readonly record struct SetKey<T>(T Value);
    private sealed class SetKeyComparer<T>(IEqualityComparer<T> comparer) : IEqualityComparer<SetKey<T>>
    {
        public bool Equals(SetKey<T> a, SetKey<T> b) => comparer.Equals(a.Value,b.Value);
        public int GetHashCode(SetKey<T> key) => key.Value is null ? 0 : comparer.GetHashCode(key.Value);
    }

    // Enumerate set bits in ascending bit order, including unnamed bits.
    // The generator supplies width-normalized bits and a typed conversion.
    private static ulong TakeLowestBit(ref ulong bits)
    {
        var bit = bits & unchecked(0UL - bits);
        bits &= bits - 1;
        return bit;
    }

}
