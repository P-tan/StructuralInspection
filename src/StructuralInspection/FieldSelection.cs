namespace StructuralInspection;

/// <summary>繰り返し定義と、そこから読み取る要素の指定です。</summary>
public sealed class RepeatBinding
{
    private readonly int? index;
    private readonly Type? keyType;
    private readonly object? key;
    private readonly Condition? condition;
    private sealed record Condition(FieldReference Field, Type? ValueType, Func<object?, bool> Test,
        PresentationContext? Context = null, PresentationConfiguration? Configuration = null);

    private RepeatBinding(FieldReference scope, int? index = null, Type? keyType = null, object? key = null, Condition? condition = null)
    {
        ArgumentNullException.ThrowIfNull(scope);
        Scope = scope;
        this.index = index;
        this.keyType = keyType;
        this.key = key;
        this.condition = condition;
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

    /// <summary>対象の繰り返しにある単一値を元の型で判定し、一致する要素を選びます。</summary>
    /// <typeparam name="TValue">判定に使う項目の宣言型。</typeparam>
    /// <remarks>比較では対応する行の一方でも一致すれば両側を対象にします。判定には安定した関数を指定します。</remarks>
    public static RepeatBinding Where<TValue>(FieldReference scope, FieldReference field, Func<TValue, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(predicate);
        return new(scope, condition: new(field, typeof(TValue), value => predicate((TValue)value!)));
    }

    /// <summary>表示設定とカルチャを適用した単一値の表示文字列で要素を選びます。</summary>
    /// <remarks>比較には元の値と比較規則を使います。画面と同じ表示設定を指定してください。</remarks>
    public static RepeatBinding WhereDisplayValue(FieldReference scope, FieldReference field,
        PresentationContext context, Func<string, bool> predicate, PresentationConfiguration? presentation = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(predicate);
        return new(scope, condition: new(field, null, text => predicate((string)text!), context, presentation));
    }

    internal SavedRepeatBinding Export()
    {
        if (condition is not null)
            throw new NotSupportedException("Predicate bindings cannot be saved.");
        FieldSelectionSnapshot.RequireReference(Scope);
        if (index is int position) return new(Scope, SavedRepeatKind.ByIndex, Index: position);
        if (keyType is null) return new(Scope, SavedRepeatKind.All);
        if (key is null || CatalogKeyCodec.Standard(keyType) is not { } codec)
            throw new NotSupportedException("No standard codec for this key.");
        return new(Scope, SavedRepeatKind.ByKey, Key: codec.Encode(key));
    }

    internal static RepeatBinding FromBinding<T>(FieldReference scope, CatalogPlan<T>.Binding binding)
        => binding switch
        {
            CatalogPlan<T>.Binding.All => All(scope),
            CatalogPlan<T>.Binding.ByIndex position => ByIndex(scope, position.Index),
            CatalogPlan<T>.Binding.ByKey value => new(scope, keyType: value.KeyType, key: value.Key),
            _ => throw new InvalidOperationException("Unexpected restored binding.")
        };

    internal CatalogPlan<TSource>.Binding Bind<TSource>(FieldCatalog<TSource> catalog)
    {
        if (!catalog.TryGetField(Scope, out var definition) || definition.Kind != FieldKind.Repeated)
            throw new ArgumentException("Expected a known repeat scope: " + Scope.FieldId.Value);
        var id = catalog.Resolve(Scope);
        if (condition is not null)
        {
            if (!catalog.TryGetField(condition.Field, out var field) || field.ValueType is null)
                throw new ArgumentException("Expected a scalar predicate field: " + condition.Field.FieldId.Value);
            return new CatalogPlan<TSource>.Binding.Filter(id, catalog.Resolve(condition.Field),
                condition.ValueType ?? field.ValueType, condition.Test, condition.Context, condition.Configuration);
        }
        if (keyType is not null) return new CatalogPlan<TSource>.Binding.ByKey(id, keyType, key);
        if (index is int position) return new CatalogPlan<TSource>.Binding.ByIndex(id, position);
        return new CatalogPlan<TSource>.Binding.All(id);
    }
}

/// <summary>単一値の定義と、その値に到達するための繰り返しごとの選択です。</summary>
public sealed class FieldSelection
{
    private readonly Type? expectedType;

    internal FieldSelection(Type expectedType, FieldReference reference, params RepeatBinding[] bindings)
        : this(reference, bindings) => this.expectedType = expectedType;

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
        if (expectedType is not null && definition.ValueType != expectedType)
            throw new ArgumentException($"Field '{Reference.FieldId.Value}' expects {expectedType}, found {definition.ValueType}.");
        return catalog.Plan.Prepare(catalog.Resolve(Reference),
            Bindings.Select(b => b.Bind(catalog)).ToArray());
    }
}
