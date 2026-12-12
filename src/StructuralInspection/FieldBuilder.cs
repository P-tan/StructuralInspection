using System.Globalization;
using StructuralInspection.Generated;

namespace StructuralInspection;

public sealed partial class FieldCatalog<TSource>
{
    /// <summary>入力を読まずに、型付きの取得規則から不変のカタログを構築します。</summary>
    /// <remarks>構築時に define を一度呼び出します。各 ID は階層をまたいで一意にしてください。</remarks>
    public static FieldCatalog<TSource> Define(CatalogId id, Action<FieldBuilder<TSource>> define)
    {
        ArgumentNullException.ThrowIfNull(id);
        var schema = FieldBuilder<TSource>.Bind(define);
        return new(id, metadata => schema.CreateCatalogPlan(metadata: metadata, finiteDefinition: true));
    }
}

/// <summary>動的な論理構造の一階層に、値、グループ、繰り返しを登録します。</summary>
/// <typeparam name="TSource">この階層で Getter に渡す入力型。</typeparam>
/// <remarks>構築用のコールバック内でのみ使用します。登録した関数は同じ入力に対して安定した値を返す必要があります。</remarks>
public sealed class FieldBuilder<TSource>
{
    private readonly List<GeneratedMember<TSource>> members = [];
    private bool closed;

    private FieldBuilder() { }

    internal static GeneratedSchema<TSource> Bind(Action<FieldBuilder<TSource>> define)
    {
        ArgumentNullException.ThrowIfNull(define);
        var fields = new FieldBuilder<TSource>();
        try { define(fields); }
        finally { fields.closed = true; }
        return GeneratedSchema<TSource>.Object([.. fields.members.OrderBy(m => m.Address.Name, StringComparer.Ordinal)]);
    }

    /// <summary>取得値を分解せず、単一の値として比較する項目を登録します。</summary>
    public void Field<TValue>(FieldId id, Func<TSource, TValue> getter, Func<CultureInfo, string?>? label = null)
        => Add(id, getter, GeneratedSchema<TValue>.Scalar(null, null, null), label);

    /// <summary>取得した値を子項目の入力として共有します。</summary>
    public void Group<TGroup>(FieldId id, Func<TSource, TGroup> getter,
        Action<FieldBuilder<TGroup>> define, Func<CultureInfo, string?>? label = null)
        => Add(id, getter, FieldBuilder<TGroup>.Bind(define), label);

    /// <summary>元の位置で照合する列と、その要素の構造を定義します。</summary>
    public void Repeat<TElement>(FieldId id, Func<TSource, IReadOnlyList<TElement>?> getter,
        Action<FieldBuilder<TElement>> define, Func<CultureInfo, string?>? label = null)
    {
        var element = FieldBuilder<TElement>.Bind(define);
        Add(id, getter, GeneratedSchemaFactory.Sequence<IReadOnlyList<TElement>?, TElement>(x => x!, () => element), label);
    }

    /// <summary>一意のキーで照合する列と、その要素の構造を定義します。</summary>
    /// <remarks>キーと値で同じ取得処理を使う場合は同じ関数を渡してください。キー照合は項目の値比較と独立です。</remarks>
    public void Repeat<TElement, TKey>(FieldId id, Func<TSource, IReadOnlyList<TElement>?> getter,
        Func<TElement, TKey> key, Action<FieldBuilder<TElement>> define,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null, Func<CultureInfo, string?>? label = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        _ = InspectionIdentity.CreateTyped(comparer, policyId);
        var element = FieldBuilder<TElement>.Bind(define);
        Add(id, getter, GeneratedSchemaFactory.KeyedCore<IReadOnlyList<TElement>?, TElement, TKey>(
            x => x!, () => element, key, comparer ?? EqualityComparer<TKey>.Default, policyId), label);
    }

    private void Add<TValue>(FieldId id, Func<TSource, TValue> getter, GeneratedSchema<TValue> schema,
        Func<CultureInfo, string?>? label)
    {
        if (closed) throw new InvalidOperationException("Field definition has already completed.");
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(getter);
        members.Add(GeneratedMember<TSource>.Create(new(id.Value, label: label), getter, () => schema, fieldId: id.Value));
    }
}
