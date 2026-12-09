using System.Collections.Immutable;
using System.Globalization;

namespace StructuralInspection;

// Internal feasibility model; no public setting contract is established here.
// Each axis is resolved independently. The snapshot's captured defaults are
// never mutated; a rendering operation may ignore them for that origin.
internal sealed record PresentationOverride(
    Func<CultureInfo,string?>? Label = null,
    Func<object?,CultureInfo,string?>? Formatter = null,
    bool? UseDefaultLabel = null,
    bool? UseDefaultFormatter = null)
{
    internal PresentationOverride Apply(PresentationOverride previous) => new(
        Label ?? previous.Label, Formatter ?? previous.Formatter,
        UseDefaultLabel ?? previous.UseDefaultLabel,
        UseDefaultFormatter ?? previous.UseDefaultFormatter);
}

internal sealed record PresentationRules(
    ImmutableDictionary<Type,PresentationOverride> Types,
    ImmutableDictionary<(Type Owner,string Member),PresentationOverride> Members,
    ImmutableDictionary<InspectionPath,PresentationOverride> Paths,
    bool UseDefaults = true)
{
    internal static readonly PresentationRules Empty = new(
        ImmutableDictionary<Type,PresentationOverride>.Empty,
        ImmutableDictionary<(Type,string),PresentationOverride>.Empty,
        ImmutableDictionary<InspectionPath,PresentationOverride>.Empty);

    internal PresentationOverride Resolve(ProjectionOrigin origin,Type? formattingType = null)
    {
        var rule = new PresentationOverride(UseDefaultLabel:UseDefaults,UseDefaultFormatter:UseDefaults);
        var type = formattingType ?? origin.Node switch
        {
            InspectionNode.Scalar scalar => scalar.DeclaredType,
            InspectionNode.Group group => group.DeclaredType,
            _ => null
        };
        if (type is not null && Types.TryGetValue(type,out var typed)) rule=typed.Apply(rule);
        if (origin.Node.Segment is PathSegment.Member { DeclaringType: { } owner } member &&
            Members.TryGetValue((owner,member.OriginalName),out var declared)) rule=declared.Apply(rule);
        if (!Paths.IsEmpty && Paths.TryGetValue(origin.Path,out var exact)) rule=exact.Apply(rule);
        return rule;
    }
}
