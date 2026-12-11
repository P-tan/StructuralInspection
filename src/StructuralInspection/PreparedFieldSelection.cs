namespace StructuralInspection;

/// <summary>カタログの定義と照合し、複数の入力に再利用できる項目の選択です。</summary>
/// <typeparam name="TSource">入力ルートの宣言型。</typeparam>
public sealed class PreparedFieldSelection<TSource>
{
    private readonly CatalogPlan<TSource> plan;
    private readonly CatalogPlan<TSource>.PreparedBatch batch;
    private readonly FieldSelection[] selections;

    internal PreparedFieldSelection(FieldCatalog<TSource> catalog, FieldSelection[] selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        this.selections = selections.ToArray();
        plan = catalog.Plan;
        var bound = new CatalogPlan<TSource>.PreparedSelection[this.selections.Length];
        for (int i = 0; i < bound.Length; i++)
        {
            var selection = this.selections[i];
            ArgumentNullException.ThrowIfNull(selection);
            bound[i] = selection.Bind(catalog);
        }
        batch = new(plan, bound);
    }

    /// <summary>選択順に値を遅延取得します。同じ戻り値を再列挙すると入力の評価を共有します。</summary>
    public IEnumerable<FieldValue> Read(TSource source)
        => batch.Read(plan.Open(source)).Select(entry =>
        {
            var selection = selections[entry.SelectionIndex];
            var result = entry.Result;
            return result.Status switch
            {
                CatalogPlan<TSource>.Status.Present when result.Node is InspectionNode.Scalar scalar =>
                    (FieldValue)new FieldValue.Present(selection, result.Path, scalar, result.IsMapKey),
                CatalogPlan<TSource>.Status.Missing => new FieldValue.Missing(selection, result.Path),
                CatalogPlan<TSource>.Status.NullAncestor => new FieldValue.NullAncestor(selection, result.Path),
                _ => throw new InvalidOperationException("Invalid field result.")
            };
        });

    /// <summary>選択した項目だけを対象に左右の入力を遅延比較します。</summary>
    /// <remarks>辞書のキーだけを選ぶと実効キーの増減を比較します。条件を指定すると対応する左右の一方でも一致した行を比較します。</remarks>
    public Comparison Compare(TSource before, TSource after)
        => batch.Compare(plan.Open(before), plan.Open(after));
}

/// <summary>選択した単一値への到達結果です。</summary>
public abstract class FieldValue
{
    private FieldValue(FieldSelection selection, InspectionPath path)
    {
        Selection = selection;
        Path = path;
    }

    /// <summary>この結果に対応する元の選択です。</summary>
    public FieldSelection Selection { get; }

    /// <summary>実際に到達したパスです。欠損時は親のコレクションまでを示します。</summary>
    public InspectionPath Path { get; }

    /// <summary>目的の項目に到達しました。値自体が null の場合も含みます。</summary>
    public sealed class Present : FieldValue
    {
        internal Present(FieldSelection selection, InspectionPath path, InspectionNode.Scalar scalar, bool isMapKey)
            : base(selection, path)
        {
            Scalar = scalar;
            IsMapKey = isMapKey;
        }

        /// <summary>到達した項目の値ノードです。</summary>
        public InspectionNode.Scalar Scalar { get; }

        /// <summary>同じパスを持つ辞書のキーと値を区別します。キーの場合は true です。</summary>
        public bool IsMapKey { get; }
    }

    /// <summary>指定した位置またはキーに対応する要素がありません。</summary>
    public sealed class Missing : FieldValue
    {
        internal Missing(FieldSelection selection, InspectionPath path) : base(selection, path) { }
    }

    /// <summary>途中のオブジェクトやコレクションが null のため項目に到達できません。</summary>
    public sealed class NullAncestor : FieldValue
    {
        internal NullAncestor(FieldSelection selection, InspectionPath path) : base(selection, path) { }
    }
}
