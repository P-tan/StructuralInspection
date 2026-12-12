using System;
using System.Collections.Generic;
using System.Threading;
using StructuralInspection;

// Trial consumer only. Keep runtime, persisted references and selection validation intact.
namespace TypedSpike;

#if SI_SCOPED_ROWS
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
internal sealed class GenerateTypedFieldsAttribute : Attribute;

// The effective definition may be different from the declared one.
// Preserve the expected type until Prepare, then use the existing engine.
public readonly struct TypedSelection
{
    internal TypedSelection(FieldSelection selection, Type? expected)
        => (Selection, Expected) = (selection, expected);
    internal FieldSelection Selection { get; }
    internal Type? Expected { get; }
    public static implicit operator TypedSelection(FieldSelection selection) => new(selection, null);
}

public static class TypedPreparation
{
    public static PreparedFieldSelection<T> Prepare<T>(this FieldCatalog<T> catalog, params TypedSelection[] selections)
    {
        var fields = new FieldSelection[selections.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            var item = selections[i];
            fields[i] = item.Selection ?? throw new ArgumentException("Missing selection.");
            if (item.Expected is { } type && (!catalog.TryGetField(fields[i].Reference, out var field) ||
                field.ValueType != type))
                throw new ArgumentException("Field is missing or has a different value type: " + fields[i].Reference);
        }
        return catalog.Prepare(fields);
    }
}

public readonly struct Row<TScope>
{
    internal Row(RepeatBinding binding) => Binding = binding;
    public RepeatBinding Binding { get; }
}

internal static class Cache
{
    internal static TypedField<T> Get<T>(ref TypedField<T> slot, string catalog, string id)
        => Volatile.Read(ref slot) ?? Publish(ref slot, new TypedField<T>(new(new(catalog), new(id))));
    internal static TypedColumn<TScope,T> Get<TScope,T>(ref TypedColumn<TScope,T> slot, string catalog, string id)
        => Volatile.Read(ref slot) ?? Publish(ref slot, new TypedColumn<TScope,T>(new(new(catalog), new(id))));
    private static T Publish<T>(ref T slot, T value) where T : class
        => Interlocked.CompareExchange(ref slot, value, null!) ?? value;
}

public sealed class TypedColumn<TScope,TValue> : Token<TValue>
{
    internal TypedColumn(FieldReference reference) : base(reference) { }
    public TypedSelection Select(Row<TScope> row) => new(new(Reference, row.Binding), typeof(TValue));
}

public sealed class TypedField<TValue> : Token<TValue>
{
    internal TypedField(FieldReference reference) : base(reference) { }
    public TypedSelection Select() => new(new(Reference), typeof(TValue));
}

public abstract class Token<TValue>
{
    internal Token(FieldReference reference) => Reference = reference;
    public FieldReference Reference { get; }
#else
public sealed class TypedField<TValue>
{
    internal TypedField(FieldReference reference) => Reference = reference;
    public FieldReference Reference { get; }
    public FieldSelection Select(params RepeatBinding[] bindings) => new(Reference, bindings);
#endif
    public FieldFormat Format(Func<TValue, PresentationContext, string?> formatter)
        => FieldFormat.For(Reference, formatter);
    public FieldCatalog<T> WithComparer<T>(FieldCatalog<T> catalog, IEqualityComparer<TValue> comparer)
        => catalog.WithComparer(Reference, comparer);
}

public static class ReportFormatting
{
#if SI_SCOPED_ROWS
    public static FieldFormat Variant<T>(this Token<ReportValue<T>?> field,
#else
    public static FieldFormat Variant<T>(this TypedField<ReportValue<T>?> field,
#endif
        Func<T, PresentationContext, string?> basic,
        Func<ReportValue<T>?, PresentationContext, string?> other)
        => FieldFormat.Variant(field.Reference, basic, other);
}
