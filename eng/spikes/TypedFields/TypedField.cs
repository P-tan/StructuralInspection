using StructuralInspection;

// Trial consumer only. Keep runtime, persisted references and selection validation intact.
namespace TypedSpike;

public sealed class TypedField<TValue>
{
    internal TypedField(FieldReference reference) => Reference = reference;
    public FieldReference Reference { get; }
    public FieldSelection Select(params RepeatBinding[] bindings) => new(Reference, bindings);
    public FieldFormat Format(Func<TValue, PresentationContext, string?> formatter)
        => FieldFormat.For(Reference, formatter);
    public FieldCatalog<T> WithComparer<T>(FieldCatalog<T> catalog, IEqualityComparer<TValue> comparer)
        => catalog.WithComparer(Reference, comparer);
}

public static class ReportFormatting
{
    public static FieldFormat Variant<T>(this TypedField<ReportValue<T>?> field,
        Func<T, PresentationContext, string?> basic,
        Func<ReportValue<T>?, PresentationContext, string?> other)
        => FieldFormat.Variant(field.Reference, basic, other);
}
