namespace StructuralInspection;

/// <summary>繰り返しを通らずに選べる単一値です。生成されたモデルの Fields から取得します。</summary>
/// <typeparam name="TValue">メンバーの宣言型。</typeparam>
public sealed class ScalarField<TValue>
{
    /// <summary>完全修飾参照に選択時の期待型を付けます。実効定義との照合は Prepare 時に行います。</summary>
    public ScalarField(FieldReference reference)
        => Reference = reference ?? throw new ArgumentNullException(nameof(reference));

    /// <summary>実行時に構成する View や表示設定でも使える完全修飾参照です。</summary>
    public FieldReference Reference { get; }

    /// <summary>この値を選びます。期待型は保存データには含まれません。</summary>
    public static implicit operator FieldSelection(ScalarField<TValue> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return new(typeof(TValue), field.Reference);
    }

    /// <summary>この値の表示書式を指定します。</summary>
    public FieldFormat Format(Func<TValue, PresentationContext, string?> formatter)
        => FieldFormat.For(Reference, formatter);

    /// <summary>この値の論理比較に使う等価性を設定したカタログを返します。</summary>
    public FieldCatalog<TSource> WithComparer<TSource>(FieldCatalog<TSource> catalog, IEqualityComparer<TValue> comparer)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.WithComparer(Reference, comparer);
    }
}

/// <summary>繰り返しに属する項目の定義です。書式、比較規則、絞り込み条件に使います。</summary>
/// <typeparam name="TScope">一覧ごとに生成されるスコープ型。</typeparam>
/// <typeparam name="TValue">列の宣言型。</typeparam>
public sealed class FieldColumn<TScope, TValue>
{
    /// <summary>完全修飾参照に所属する一覧と選択時の期待型を付けます。</summary>
    public FieldColumn(FieldReference reference)
        => Reference = reference ?? throw new ArgumentNullException(nameof(reference));

    /// <summary>実行時に構成する View や表示設定でも使える完全修飾参照です。</summary>
    public FieldReference Reference { get; }

    /// <summary>この列の表示書式を指定します。</summary>
    public FieldFormat Format(Func<TValue, PresentationContext, string?> formatter)
        => FieldFormat.For(Reference, formatter);

    /// <summary>この列の論理比較に使う等価性を設定したカタログを返します。</summary>
    public FieldCatalog<TSource> WithComparer<TSource>(FieldCatalog<TSource> catalog, IEqualityComparer<TValue> comparer)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.WithComparer(Reference, comparer);
    }
}
