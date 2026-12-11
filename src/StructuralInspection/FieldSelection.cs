namespace StructuralInspection;

/// <summary>繰り返し定義と、そこから読み取る要素の指定です。</summary>
public sealed class RepeatBinding
{
    private readonly int? index;
    private readonly Type? keyType;
    private readonly object? key;

    private RepeatBinding(FieldReference scope, int? index = null, Type? keyType = null, object? key = null)
    {
        ArgumentNullException.ThrowIfNull(scope);
        Scope = scope;
        this.index = index;
        this.keyType = keyType;
        this.key = key;
    }

    /// <summary>要素を選ぶ繰り返し定義の完全修飾参照です。</summary>
    public FieldReference Scope { get; }

    /// <summary>すべての要素を選びます。空のコレクションでは結果は 0 件です。</summary>
    public static RepeatBinding All(FieldReference scope) => new(scope);

    /// <summary>キーのない列から 0 始まりの元位置で選びます。</summary>
    public static RepeatBinding ByIndex(FieldReference scope, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new(scope, index);
    }

    /// <summary>キー付きの列、辞書、集合の実効キー比較規則で要素を選びます。</summary>
    /// <typeparam name="TKey">対象の繰り返しに宣言されたキー型。</typeparam>
    public static RepeatBinding ByKey<TKey>(FieldReference scope, TKey key)
        => new(scope, keyType: typeof(TKey), key: key);

    internal CatalogPlan<TSource>.Binding Bind<TSource>(FieldCatalog<TSource> catalog)
    {
        if (!catalog.TryGetField(Scope, out var definition) || definition.Kind != FieldKind.Repeated)
            throw new ArgumentException("Expected a known repeat scope: " + Scope.FieldId.Value);
        var id = catalog.Resolve(Scope);
        if (keyType is not null) return new CatalogPlan<TSource>.Binding.ByKey(id, keyType, key);
        if (index is int position) return new CatalogPlan<TSource>.Binding.ByIndex(id, position);
        return new CatalogPlan<TSource>.Binding.All(id);
    }
}

/// <summary>単一値の定義と、その値に到達するための繰り返しごとの選択です。</summary>
public sealed class FieldSelection
{
    /// <summary>対象項目と、外側から内側に順に並べた繰り返しの選択を指定します。</summary>
    public FieldSelection(FieldReference reference, params RepeatBinding[] bindings)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(bindings);
        var copy = bindings.ToArray();
        foreach (var binding in copy) ArgumentNullException.ThrowIfNull(binding);
        Reference = reference;
        Bindings = Array.AsReadOnly(copy);
    }

    /// <summary>選択する単一値の完全修飾参照です。</summary>
    public FieldReference Reference { get; }

    /// <summary>外側から順に並べた繰り返しの選択です。</summary>
    public IReadOnlyList<RepeatBinding> Bindings { get; }

    internal CatalogPlan<TSource>.PreparedSelection Bind<TSource>(FieldCatalog<TSource> catalog)
    {
        if (!catalog.TryGetField(Reference, out var definition) || definition.Kind != FieldKind.Scalar)
            throw new ArgumentException("Expected a known scalar field: " + Reference.FieldId.Value);
        return catalog.Plan.Prepare(catalog.Resolve(Reference),
            Bindings.Select(b => b.Bind(catalog)).ToArray());
    }
}
