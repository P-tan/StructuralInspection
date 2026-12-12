# 元ツリー・差分・パス・走査

宣言型に基づく構造展開。入力は不変・非循環で Getter、Comparer、キーセレクターが安定し副作用がないこと。任意の実行時派生型や未知の比較ポリシーは推測しない。値の比較と表示は独立。

- `InspectionNode.Scalar` は Value / DeclaredType、`InspectionNode.Group` は Kind / KeyType / Children。InspectionArray<T> は読み取り専用・順序付き値等価、default は空。Count・インデクサ・foreach を使える。外部からの構築・変更は不可。
- PathSegment.Root / Member(Id) / Key(Value, KeyType) / Index(Position) は比較用の同一性。InspectionPath.Root は空。パスの通常列挙は root-first。Count / IsRoot / Parent / LastSegment / Append / Concat / StartsWith / RelativeTo / Create / LeafFirst を使用できる。Root segment を Append してはいけない。GetChildren / EnumerateNodes / EnumerateScalars / TryGetNode は元スナップショット用。GetChildren() は InspectionArray<InspectionNode>、EnumerateNodes() は IEnumerable<(InspectionPath Path, InspectionNode Node)>、EnumerateScalars() は IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)>。TryGetNode(InspectionPath path, out InspectionNode? result) は存在確認を返す。部分木を起点とした列挙・検索の Path は相対パス。null Scalar と欠損を区別する。
- Change.Added / Removed / Modified / Reordered はパターンマッチで処理。基底 Change に Kind / Before / After はない。Added.After / Added.AfterIndex、Removed.Before / Removed.BeforeIndex、Modified.Before / Modified.After / Modified.PolicyChanges、Reordered.BeforeOrder / AfterOrder を使う。Reordered は残存キーの相対順序の変化であってパッチ操作ではない。等価キーの実表記は左右で異なり得る。Change.Path は比較用アドレス。GroupKind の Object / Map / Set は順序に依存しない（OrderedDictionary の順序付き Map では相対順序も比較される）。
- 対応 BCL 辞書・集合の有効比較ポリシーは保持する。未知の辞書・集合のポリシーを仮定しない。シーケンスは宣言型の既定等価性、明示 Equality を使える。


## 結果を選ぶ

Inspect はメモ化された遅延 InspectionNode、CompareStructure は Before / After / HasChanges / Changes を保持する Comparison を返す。HasChanges は最初の差分まで短絡する。Changes は IEnumerable<Change> であり、取得済みノードと差分イベントを再利用する。Equals / GetHashCode は必要な値を評価するため、全評価を伴う場合がある。InspectionArray<T> は IReadOnlyList<T>、順序付き値等価、Count・インデクサ・foreach を提供する。

CollectionPolicyChange は Flags: None / Domain / KeyEquality / ValueEquality / Ordering。形状やポリシーの境界では Modified の左右ノード全体を参照する。Added / Removed は部分木全体を保持することがある。PathSegment は元の結果から取得し、表示名や文字列をパスの代用にしない。Path.Parent と LastSegment は root で null、RelativeTo は祖先以外を拒否する。

GetChildren は Scalar では空。EnumerateNodes / EnumerateScalars は起点を含む深さ優先先行順（Scalarのみ抽出する場合は Scalars）、任意の部分木からの相対 Path。元の比較用パスで TryGetNode し、戻り値 false と Scalar(null) を区別する。元ノードの Segment.GetDisplayName(context) や Scalar.GetDisplayValue(context) は [presentation.md](presentation.md) を参照。

詳細な比較と表示の例は [projection.md](projection.md)、キー付き比較の例は [inspection.md](inspection.md)。

主要な結果型にはDebuggerDisplayによる簡易表示がある。任意型の値は型名で表示し、必要に応じValueを展開する。長いプレビューは省略される。デバッグ表示は比較・投影・書式の公開契約とは独立。

## 動的な列と逆引き

1. `FieldCatalog<T>.Define` で列を定義する。単一値は `Field(id, getter, culture => 表示名)`。第 2 引数は型付きの取得関数。第 3 引数は省略可能。子項目には Group、位置またはキーで照合する行には Repeat を使う。
2. `FieldReference` は CatalogId と FieldId の組。表示名・列番号・パスから ID を作らない。保存するのは [選択](source-generator.md#選択を次回も使う) で、計算式はアプリが再構築する。
3. 復元した選択から CompareStructure を一度呼ぶ。差分には Change、表示行には該当側の ProjectedNode を使い、比較に使った同じカタログの TryGetField に渡す。個別値では Selection.Reference を参照する。

次の実行例の `var computed` 以降が定義から逆引きまでの一連の処理。実行には末尾の Row 型も使う。

## 元の差分を種類別・部分木別に数える

元イベントは `Comparison.Changes` に一度ずつ現れる。表示行数は展開や省略で変わる。下の例は3つの要素のうち1つを削除し、1つを追加し、残った2つを並べ替え、1つの値を変更する。部分木のルート自身の並べ替えも数える。全件は `InspectionPath.Root` から集計できる。

```csharp
using StructuralInspection;
using System.Text.Json;

var before = new Report([new(1, 10), new(2, 20), new(3, 30)], 1);
var after = new Report([new(2, 21), new(1, 10), new(4, 40)], 2);
var comparison = before.CompareStructure(after);
var rows = comparison.Before.EnumerateNodes()
    .Single(x => x.Path.LastSegment is PathSegment.Member { Id: "Rows" }).Path;

static (int Added, int Removed, int Modified, int Reordered) CountChanges(
    Comparison result, InspectionPath prefix)
{
    int added = 0, removed = 0, modified = 0, reordered = 0;
    foreach (var change in result.Changes)
    {
        if (!change.Path.StartsWith(prefix)) continue;
        switch (change)
        {
            case Change.Added: added++; break;
            case Change.Removed: removed++; break;
            case Change.Modified: modified++; break;
            case Change.Reordered: reordered++; break;
            default: throw new NotSupportedException();
        }
    }
    return (added, removed, modified, reordered);
}

if (CountChanges(comparison, rows) != (1, 1, 1, 1) ||
    CountChanges(comparison, InspectionPath.Root) != (1, 1, 2, 1) ||
    CountChanges(before.CompareStructure(before), InspectionPath.Root) != (0, 0, 0, 0))
    throw new InvalidOperationException("Unexpected change counts.");

var builder = ProjectionConfiguration.CreateBuilder();
builder.For<Report>().Member(x => x.Revision).Ignore();
var view = comparison.Project(builder.Build());
if (view.Changes.Count(x => x.Visibility == ProjectionVisibility.Hidden) != 1 ||
    view.Changes.Count != 5)
    throw new InvalidOperationException("Unexpected event visibility.");

var catalog = Report.CreateFieldCatalog();
var scope = new FieldReference(catalog.Id, new("auto:m:Rows"));
var value = new FieldReference(catalog.Id, new("auto:m:Rows/e/m:Value"));
var revision = new FieldReference(catalog.Id, new("auto:m:Revision"));
var selected = catalog.Prepare(new FieldSelection(value, ElementSelector.ByKey(scope, 2)),
    new FieldSelection(revision));
var saved = selected.Export();
var restored = catalog.Restore(saved);
var result = restored.CompareStructure(before, after);
var report = result.Project(builder.Build());
if (CountChanges(result, InspectionPath.Root) != (0, 0, 2, 0) ||
    report.Changes.Count(x => x.Visibility == ProjectionVisibility.Hidden) != 1)
    throw new InvalidOperationException("Unexpected selected events.");
var context = PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture);
foreach (var output in new[] { report.RenderMarkdown(context), report.RenderHtml(context) })
    if (!output.Contains("20") || !output.Contains("21") || !output.Contains("Hidden changes: 1"))
        throw new InvalidOperationException("Unexpected selected report.");

// 実行時に選べる計算列。保存するのは選択だけで、式はアプリが定義する。
var computed = FieldCatalog<Row>.Define(new("calculation"), fields =>
    fields.Field(new("double"), row => row.Value * 2, _ => "Double"));
var column = new FieldReference(computed.Id, new("double"));
var json = JsonSerializer.Serialize(computed.Prepare(new FieldSelection(column)).Export());
var snapshot = JsonSerializer.Deserialize<FieldSelectionSnapshot>(json)
    ?? throw new InvalidOperationException("Empty selection.");
var diff = computed.Restore(snapshot).CompareStructure(new Row(2, 20), new Row(2, 21));
var changeLog = diff.Changes.Single();
var clicked = diff.Project().EnumerateRows().Single(r => r.After?.DirectChange is Change.Modified).After!;
if (!computed.TryGetField(changeLog, out var logged) || logged.Reference != column ||
    !computed.TryGetField(clicked, out var visible) || visible.Reference != column)
    throw new InvalidOperationException("Unexpected column.");

[GenerateInspection, GenerateFieldCatalog("report")]
public sealed partial record Report(IReadOnlyList<Row> Rows, int Revision);
public sealed record Row([property: InspectionKey] int Id, int Value);
```

生成したカタログでは ID 2 の値と Revision だけを選ぶ。比較の対象は 20 → 21 とリビジョンの変更の 2 件。投影で Revision を非表示にしても、両形式に非表示の差分 1 件が注記される。集計と出力は同じ Comparison を使う。

最後の計算列は 40 → 42 に変わる。比較に使ったカタログの**同一インスタンス**で TryGetField を呼ぶと、差分と投影行から field.Reference を取得できる。Read の再実行は不要。同じ ID で作り直したカタログや、単一の項目に対応しない行では false が返る。

例の JSON 変換は通常の .NET 向け。Native AOT やトリミングを使う場合は System.Text.Json のソース生成を使う。保存先はアプリが決める。

親と子の合計をさらに足すと子のイベントが重複する。Modified の PolicyChanges は付随情報として扱う。左右非対称の投影では `ProjectedComparison.Changes` の Visibility から Visible / PartiallyVisible / Hidden を数える。
