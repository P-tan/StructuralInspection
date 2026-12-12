using System.Globalization;

namespace StructuralInspection;

internal sealed record EqualityRule<T>(IEqualityComparer<T> Comparer, string? PolicyId)
{
    internal IInspectionEquality Policy => InspectionIdentity.CreateTyped(Comparer, PolicyId);
}

// An atomic value has no descendants. Its node needs the bound equality
// and formatting rules, but no traversal state or copy of the ancestor set.
internal sealed class ScalarBinding<T>(EqualityRule<T>? equality,
    Func<object?,CultureInfo,string?>? formatter,Func<object?,CultureInfo,string?>? standard)
{
    private readonly IInspectionEquality? policy=equality?.Policy;
    internal IEqualityComparer<T> Comparer { get; }=equality?.Comparer??EqualityComparer<T>.Default;
    internal bool UsesNativeScalarEquality=>policy is null;
    internal IInspectionEquality? ExplicitScalarPolicy=>policy is {Kind:not EqualityPolicyKind.Default}?policy:null;

    internal static bool PolicyEquals(T before, T after, IEqualityComparer<T> comparer)
        => before is null || after is null ? before is null && after is null : comparer.Equals(before, after);

    internal InspectionNode.Scalar CreateNode(object? value,PathSegment segment,IInspectionEquality? collectionPolicy=null)
        => new(segment,value,collectionPolicy??policy??InspectionEquality<T>.Default,formatter,standard);
}
