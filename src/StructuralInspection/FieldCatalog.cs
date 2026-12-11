using System.Diagnostics.CodeAnalysis;

namespace StructuralInspection;

/// <summary>partial 型に静的な CreateFieldCatalog メソッドを生成します。</summary>
/// <param name="catalogId">論理カタログの名前空間。</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = false)]
public sealed class GenerateFieldCatalogAttribute(string catalogId) : Attribute
{
    /// <summary>宣言したカタログの識別子です。</summary>
    public string CatalogId { get; } = catalogId;
}

/// <summary>メンバーの自動 ID をカタログ内の絶対 ID で置き換えます。比較用 ID には影響しません。</summary>
/// <param name="id">旧自動 ID も指定できる固定の識別子。</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class FieldIdAttribute(string id) : Attribute
{
    /// <summary>宣言したフィールドの識別子です。</summary>
    public string Id { get; } = id ?? throw new ArgumentNullException(nameof(id));
}

/// <summary>フィールドの構造上の役割です。</summary>
public enum FieldKind
{
    /// <summary>単一値です。</summary>
    Scalar,
    /// <summary>名前付きメンバーのまとまりです。</summary>
    Group,
    /// <summary>コレクションの繰り返しです。</summary>
    Repeated
}

/// <summary>入力値や出現位置に依存しない論理項目の定義です。</summary>
public sealed class FieldDefinition
{
    private readonly PathSegment.Member? member;
    private readonly bool mapKey;

    internal FieldDefinition(FieldReference reference, FieldReference? parent, FieldKind kind,
        Type? valueType, PathSegment.Member? member, bool mapKey)
    {
        Reference = reference;
        Parent = parent;
        Kind = kind;
        ValueType = valueType;
        this.member = member;
        this.mapKey = mapKey;
    }

    /// <summary>この定義の完全修飾参照です。</summary>
    public FieldReference Reference { get; }

    /// <summary>直上の定義の参照です。最上位では null です。</summary>
    public FieldReference? Parent { get; }

    /// <summary>定義の種別です。</summary>
    public FieldKind Kind { get; }

    /// <summary>単一値の宣言型です。グループと繰り返しでは null です。</summary>
    public Type? ValueType { get; }

    /// <summary>指定した UI カルチャで既定の表示名を取得します。</summary>
    public string GetDisplayName(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (member is not null) return member.GetDisplayName(context);
        var labels = context.UICulture.TwoLetterISOLanguageName == "ja" ? Japanese.Value : English;
        return Parent is null ? labels.Root : mapKey ? labels.Key : labels.Item;
    }

    private static readonly RenderLabelSet English = RenderLabelSet.FromCulture(System.Globalization.CultureInfo.InvariantCulture);
    private static readonly Lazy<RenderLabelSet> Japanese = new(() =>
        RenderLabelSet.FromCulture(System.Globalization.CultureInfo.GetCultureInfo("ja")));
}

/// <summary>宣言型の実効スキーマから入力値を読まずに構築した論理項目の一覧です。</summary>
/// <typeparam name="TSource">入力ルートの宣言型。</typeparam>
public sealed class FieldCatalog<TSource>
{
    private readonly Dictionary<FieldReference, FieldDefinition> index;
    internal CatalogPlan<TSource> Plan { get; }

    internal FieldCatalog(CatalogId id, Func<CatalogMetadata, CatalogPlan<TSource>> build)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
        var metadata = new CatalogMetadata(id);
        Plan = build(metadata);
        Fields = metadata.Fields.AsReadOnly();
        index = Fields.ToDictionary(f => f.Reference);
    }

    /// <summary>カタログの名前空間です。</summary>
    public CatalogId Id { get; }

    /// <summary>仮想ルートを除く定義を親が先に現れる順序で取得します。</summary>
    public IReadOnlyList<FieldDefinition> Fields { get; }

    /// <summary>選択対象、繰り返しの順序と型、指定の重複を入力値を読まずに確認します。</summary>
    /// <remarks>入力のキー比較規則に依存する重複は実際の値の取得時に判定します。</remarks>
    public PreparedFieldSelection<TSource> Prepare(params FieldSelection[] selections)
        => new(this, selections);

    /// <summary>完全修飾参照に一致する定義を探します。未知の参照では false を返します。</summary>
    public bool TryGetField(FieldReference reference, [NotNullWhen(true)] out FieldDefinition? field)
        => index.TryGetValue(reference, out field);
}

internal sealed class CatalogMetadata(CatalogId id)
{
    internal List<FieldDefinition> Fields { get; } = [];

    internal FieldReference Add(string localId, FieldReference? parent, FieldKind kind,
        Type? valueType, PathSegment.Member? member, bool mapKey = false)
    {
        var reference = new FieldReference(id, new FieldId(localId));
        Fields.Add(new(reference, parent, kind, valueType, member, mapKey));
        return reference;
    }
}
