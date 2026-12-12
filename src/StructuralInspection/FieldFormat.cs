namespace StructuralInspection;

/// <summary>繰り返しの位置に依存しない、論理項目ごとの表示書式です。</summary>
public sealed class FieldFormat
{
    internal FieldReference Reference { get; }
    internal Func<FieldDefinition, CatalogFieldFormatter> Bind { get; }

    private FieldFormat(FieldReference reference, Func<FieldDefinition, CatalogFieldFormatter> bind)
    {
        ArgumentNullException.ThrowIfNull(reference);
        Reference = reference;
        Bind = bind;
    }

    /// <summary>通常の単一値に書式を指定します。null を返すと既存の表示規則を使います。</summary>
    public static FieldFormat For<TValue>(FieldReference field, Func<TValue, PresentationContext, string?> format)
    {
        var formatter = CatalogFieldFormatter.Ordinary(format);
        return new(field, _ => formatter);
    }

    /// <summary>基本値だけに書式を適用し、その他の状態と格納値自体の null は別の関数に渡します。</summary>
    public static FieldFormat Variant<TStorage, TBasic>(FieldReference field,
        Func<TBasic, PresentationContext, string?> basic, Func<TStorage, PresentationContext, string?> other)
    {
        ArgumentNullException.ThrowIfNull(basic);
        ArgumentNullException.ThrowIfNull(other);
        return new(field, definition =>
        {
            var descriptor = definition.Variant ?? throw new ArgumentException("Expected a variant field.", nameof(field));
            return CatalogFieldFormatter.VariantValue(descriptor, descriptor.Extractor<TStorage, TBasic>(), basic, other);
        });
    }
}

public sealed partial class FieldCatalog<TSource>
{
    private FieldDefinition RequireScalar(FieldReference field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return TryGetField(field, out var definition) && definition.Kind == FieldKind.Scalar
            ? definition : throw new ArgumentException("Expected a known scalar field.", nameof(field));
    }

    /// <summary>独自型から基本値を取り出す規則を宣言します。比較規則は変更しません。</summary>
    /// <remarks>格納値が null のときは抽出しません。基本値の null は (true, null) で返せます。</remarks>
    public FieldCatalog<TSource> WithVariant<TStorage, TBasic>(FieldReference field,
        Func<TStorage, (bool IsValue, TBasic Value)> extract)
    {
        ArgumentNullException.ThrowIfNull(extract);
        var definition = RequireScalar(field);
        if (sparse is not null) return Configure(field, c => c.WithVariant(field, extract));
        var descriptor = CatalogVariantDescriptor.Runtime(extract);
        var plan = Plan.BindVariants(new Dictionary<string, CatalogVariantDescriptor> { [Resolve(field)] = descriptor });
        var fields = Fields.Select(f => f == definition ? f.WithVariant(descriptor) : f).ToArray();
        return new(Id, Array.AsReadOnly(fields), Prefixes, plan);
    }

    /// <summary>この項目の論理比較だけに格納型の等価性を指定します。照合キーの規則は維持します。</summary>
    public FieldCatalog<TSource> WithComparer<TValue>(FieldReference field, IEqualityComparer<TValue> comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        RequireScalar(field);
        if (sparse is not null) return Configure(field, c => c.WithComparer(field, comparer));
        var plan = Plan.BindFieldComparers(new Dictionary<string, IInspectionEquality>
        {
            [Resolve(field)] = InspectionIdentity.CreateTyped(comparer)
        });
        return new(Id, Fields, Prefixes, plan);
    }

    /// <summary>基本値どうしとその他の状態どうしの論理比較を指定します。異なる区分は常に区別します。</summary>
    public FieldCatalog<TSource> WithVariantComparer<TStorage, TBasic>(FieldReference field,
        IEqualityComparer<TBasic> basic, IEqualityComparer<TStorage> other)
    {
        var descriptor = RequireScalar(field).Variant ?? throw new ArgumentException("Expected a variant field.", nameof(field));
        ArgumentNullException.ThrowIfNull(basic);
        ArgumentNullException.ThrowIfNull(other);
        var extract = descriptor.Extractor<TStorage, TBasic>();
        return WithComparer(field, new CatalogVariantComparer<TStorage, TBasic>(extract, basic, other));
    }

    /// <summary>このカタログの取得結果、表示検索と比較出力に使う表示設定を作ります。</summary>
    public PresentationConfiguration CreatePresentation(params FieldFormat[] formats)
        => CreatePresentation(PresentationConfiguration.Empty, formats);

    /// <summary>既存の表示設定に、このカタログの項目別書式を優先して適用します。</summary>
    public PresentationConfiguration CreatePresentation(PresentationConfiguration defaults, params FieldFormat[] formats)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        ArgumentNullException.ThrowIfNull(formats);
        if (sparse is not null)
        {
            var paths = new HashSet<FieldReference>();
            foreach (var format in formats)
            {
                ArgumentNullException.ThrowIfNull(format);
                paths.Add(format.Reference);
            }
            return Reduce(paths).CreatePresentation(defaults, formats);
        }
        var bound = new Dictionary<string, CatalogFieldFormatter>(StringComparer.Ordinal);
        foreach (var format in formats)
        {
            ArgumentNullException.ThrowIfNull(format);
            var definition = RequireScalar(format.Reference);
            bound.Add(Resolve(format.Reference), format.Bind(definition));
        }
        return Plan.BindFieldFormatters(bound, defaults);
    }
}
