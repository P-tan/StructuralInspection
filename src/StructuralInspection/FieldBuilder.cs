using StructuralInspection.Generated;

namespace StructuralInspection;

public sealed partial class FieldCatalog<TSource>
{
    internal static FieldCatalog<TSource> Define(CatalogId id, Action<FieldBuilder<TSource>> define)
        => FieldBuilder<TSource>.Bind(define).CreateFieldCatalog(id);
}

internal sealed class FieldBuilder<TSource>
{
    private readonly List<GeneratedMember<TSource>> members = [];
    private FieldBuilder() { }

    internal static GeneratedSchema<TSource> Bind(Action<FieldBuilder<TSource>> define)
    {
        ArgumentNullException.ThrowIfNull(define);
        var fields = new FieldBuilder<TSource>();
        define(fields);
        return GeneratedSchema<TSource>.Object([.. fields.members.OrderBy(m => m.Address.Name, StringComparer.Ordinal)]);
    }

    internal void Field<TValue>(FieldId id, Func<TSource, TValue> getter)
        => Add(id, getter, GeneratedSchema<TValue>.Scalar(null, null, null));

    internal void Group<TGroup>(FieldId id, Func<TSource, TGroup> getter, Action<FieldBuilder<TGroup>> define)
        => Add(id, getter, FieldBuilder<TGroup>.Bind(define));

    internal void Repeat<TElement>(FieldId id, Func<TSource, IReadOnlyList<TElement>?> getter,
        Action<FieldBuilder<TElement>> define)
    {
        var element = FieldBuilder<TElement>.Bind(define);
        Add(id, getter, GeneratedSchemaFactory.Sequence<IReadOnlyList<TElement>?, TElement>(x => x!, () => element));
    }

    internal void Repeat<TElement, TKey>(FieldId id, Func<TSource, IReadOnlyList<TElement>?> getter,
        Func<TElement, TKey> key, Action<FieldBuilder<TElement>> define) where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        var element = FieldBuilder<TElement>.Bind(define);
        Add(id, getter, GeneratedSchemaFactory.KeyedSequence<IReadOnlyList<TElement>?, TElement, TKey>(x => x!, () => element, key));
    }

    private void Add<TValue>(FieldId id, Func<TSource, TValue> getter, GeneratedSchema<TValue> schema)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(getter);
        members.Add(GeneratedMember<TSource>.Create(new(id.Value), getter, () => schema, fieldId: id.Value));
    }
}
