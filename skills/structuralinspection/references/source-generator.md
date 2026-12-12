# Source Generator による宣言的実装

モデルまたは外側ルートに属性を付けられる場合の第一選択。対象ルートに `[GenerateInspection]` を付け、`using StructuralInspection;` で Inspect / CompareStructure の拡張を利用する。Generator は NuGet に同梱される。到達する子型への属性の一律指定、共通インターフェース、partial 宣言は不要。Native AOT / trimming 対象では生成経路を使い、実際に publish/run で検証する。

固定の比較・投影・表示設定はモデルの属性で宣言し、属性で表現できない条件や用途別の上書きには対応する Options を使う。positional record は `[property: ...]`。生成対象型・メンバーが対応していない場合は診断に従う。SI001 を無視して暗黙に Reflection へ切り替えない。

## 項目定義だけを取得する場合

`[GenerateFieldCatalog("method")]` は partial 型に静的な `CreateFieldCatalog()` を生成する。入れ子の外側も partial にする。単独で指定した場合は Inspect / CompareStructure を生成しない。入力インスタンスを用意せずに GetChildren で定義をたどれる。参照は CatalogId と FieldId の組。比較用 ID を維持する改名には InspectionId、論理項目の旧 ID だけを固定する場合は FieldId 属性を使う。

### 型付きの項目選択

`[GenerateFieldCatalog("method", TypedFields = true)]` で宣言上のツリーを `Method.Fields` に生成する。既定は false。対象はオブジェクトと、オブジェクトを要素とする `IReadOnlyList<T>` などのリスト。既存の `Fields` やリスト要素の `Reference` などとの衝突時は名前を変更するか、識別子で選ぶ。

生成したグループの変数は `var` で受ける。複数の経路で型が共有されるため、補助型名を固定したり、型から経路を推論したりしない。永続化と照合には各項目の `Reference` を使う。

- 設定適用後の定義は `catalog.GetChildren()` から `catalog.GetChildren(field.Reference)` で直下をたどる。親は GetParent、祖先は GetAncestors（直近の親が先頭）。静的な `Method.Fields` にない再帰経路も FieldReference でたどれる。全体は `catalog.GetDescendants()`、特定の枝は `catalog.GetDescendants(field.Reference)`。開始位置から再帰に到達する場合は `catalog.GetDescendants(field.Reference, maxDepth: 3)` のように深さを指定する。ID の文字列を分割しない。値を含むツリーは `prepared.Inspect(input)`。
- 繰り返しのない葉は `catalog.Prepare(Method.Fields.Pump.Name)`。`Prepare` への引数で `ScalarField<TValue>` が `FieldSelection` に暗黙変換される。
- `var peaks = Method.Fields.Peaks;` とする。`peaks.Area` は定義（`FieldColumn`）。`Prepare(peaks.Area)` はコンパイル不可。全件は `peaks.All().Area`、キー付きは `peaks.ByKey(7).Area`、位置照合なら `peaks.ByIndex(0).Area`。各繰り返しで明示する。例は `Method.Fields.Runs.ByKey(3).Peaks.ByIndex(0).Area`。
- `var area = peaks.Area;` として `area.Format((value, c) => value.ToString("F2", c.Culture))` を `catalog.CreatePresentation` に渡す。状態を持つ項目は `FieldFormat.Variant<TStorage, TBasic>(area.Reference, ...)`。項目の比較規則は `area.WithComparer(catalog, comparer)` が返すカタログに適用される。
- 実行時に決めた要素指定 `selector` を型付きの項目に適用するには `FieldSelection.From(area, [selector])`。実効カタログとの型の不一致は `Prepare` で検出する。保存データに CLR 型は含まれない。

### 繰り返しから選ぶ

`FieldDefinition.Repetition` が null なら通常項目。繰り返しの場合、位置で選ぶ列は ByIndex、キー付きの列・辞書・集合は ByKey を使う。キーが分かっている場合は ByKey で直接指定すると全行に条件関数を適用せずに済む。`FieldSelection` は `Scalar` の参照を選ぶ。識別子で選ぶ場合、経路上の `Repeated` ごとに外側から順に `ElementSelector` を一つずつ渡す。`Group` には渡さない。Prepare で参照や型を確認し、Read では値を取得できた Present、行がない Missing、途中が null の NullAncestor を区別する。値自体が null なら Present になる。

`ElementSelector.ByIndex(methods.Reference, 1)` は位置で照合する測定一覧の 2 件目を選ぶ。第 1 引数は繰り返しの参照、第 2 引数は 0 始まりの元の位置。ByKey に渡す値はキーの宣言型と一致させる。[実行例](#生成経路の実行例) では、測定を位置で選び、その中のピークをキーで選ぶ。

### 条件検索

UI の翻訳済みの値や表示書式に合わせて検索する場合は WhereDisplayValue に同じ PresentationContext と PresentationConfiguration を渡す。元の数値や状態を判定する場合は Where<TValue> を使う。どちらも対象範囲と判定用の項目を指定し、取得する項目は別に指定できる。Read は対象の入力だけを絞り込む。CompareStructure は前後の一方でも一致すれば同じ行の両側を比較する。辞書のキーだけならキーの増減、キーと値の両方なら各エントリの追加や削除を一度だけ数える。

### 計算項目

モデルに計算用メンバーを追加せずに済むよう、計算項目を持つ View に GenerateFieldCatalog を付ける。View 単独なら `view.MapSource<Order>(order => new Report(order))`、既存のオブジェクトのルートに追加するなら `orders.Extend(view, order => new Report(order))` を使う。追加する View には独自のカタログ ID を与える。各 FieldReference は元のカタログ ID を維持する。変換は遅延実行されるため、安定した読み取り専用の入力を使う。

行ごとに補正後面積を計算する場合は `catalog.Extend(peaks.Reference, calculated, (Peak p) => new PeakResult(p))` を使う。追加した列を選ぶには `new FieldSelection(PeakResult.Fields.CorrectedArea.Reference, ElementSelector.ByKey(peaks.Reference, 7))` として追加側の項目と元の行を組み合わせる。元の要素にある面積と補正係数から値を算出し、元の行のキーで選択する。既存の行を列挙し直す必要はない。対象はオブジェクト要素。FieldReference から要素型は推論できない。ラムダの引数型を明示し、Repetition.ElementType と一致させる。

### 選択を次回も使う

Prepare した選択の Export() で版付き FieldSelectionSnapshot を得る。保存先はアプリが決める。Restore(snapshot) で入力を読む前に復元する。FieldSelectionRestoreException.Errors の SelectionIndex と Reference を使い、設定画面で不正な項目をまとめて示す。復元できない設定は上書きしない。取得対象が実際の入力にない場合は Read の Missing になる。

保存できる指定は All、ByIndex、標準キーの ByKey。正しい UTF-16 の文字列、Guid、8〜64 ビットの符号付き・符号なし整数を扱う。null キーと Where の条件関数は保存できない。検索を再現する場合は、アプリで検索語や言語設定を保存して条件を組み直す。

## 生成経路の実行例

独立 Program.cs（implicit usings 有効）。ピークを ID で照合し、型付きの変更前後の値を得る。表示設定が不要なら Projection / Presentation を使う必要はない。

```csharp
using StructuralInspection;

var catalog = Method.CreateFieldCatalog();
var peaks = Method.Fields.Peaks;
var area = peaks.Area;
if (!catalog.TryGetField(area.Reference, out var field) || field.ValueType != typeof(double))
    throw new InvalidOperationException("Unexpected catalog.");

var before = new Method("A", [new Peak(7, 12.3), new Peak(8, 20)]);
var after = new Method("A", [new Peak(7, 13.5), new Peak(8, 20)]);
var name = Method.Fields.Name;
var byName = name.WithComparer(catalog, StringComparer.OrdinalIgnoreCase).Prepare(name);
if (byName.CompareStructure(before, after with { Name = "a" }).HasChanges)
    throw new InvalidOperationException("Unexpected name comparison.");

if (!catalog.TryGetField(peaks.Reference, out var list) ||
    list.Repetition is not { Kind: GroupKind.KeyedSequence } repeat ||
    repeat.ElementType != typeof(Peak) || repeat.KeyType != typeof(int))
    throw new InvalidOperationException("Unexpected repeat metadata.");
var selected = catalog.Prepare(peaks.ByKey(7).Area);
if (selected.Read(after).Single() is not FieldValue.Present { Scalar.Value: 13.5d } ||
    selected.CompareStructure(before, after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("Unexpected field selection.");

var context = PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture);
var display = catalog.CreatePresentation(area.Format((value, c) => value.ToString("F2", c.Culture)));
var filter = peaks.WhereDisplayValue(area, context, text => text == "13.50", display);
var formatted = catalog.Prepare(filter.Area);
var raw = catalog.Prepare(peaks.Where(area, value => value > 13).Area);
if (formatted.Read(before).Any() || formatted.CompareStructure(before, after).Changes.Single() is not Change.Modified ||
    raw.Read(after).Count() != 2)
    throw new InvalidOperationException("Unexpected predicate selection.");

// 測定は 2 件目、その中のピークは ID 7。繰り返しの指定は外側から渡す。
var series = Series.CreateFieldCatalog();
var methods = Series.Fields.Methods;
var nested = methods.All().Peaks;
var second = series.Prepare(new FieldSelection(nested.Area.Reference,
    ElementSelector.ByIndex(methods.Reference, 1),
    ElementSelector.ByKey(nested.Reference, 7)));
if (second.Read(new Series([before, after])).Single() is not FieldValue.Present { Scalar.Value: 13.5d })
    throw new InvalidOperationException("Unexpected nested selection.");

var snapshot = after.Inspect();
var changes = before.CompareStructure(after).Changes.ToArray();
var comparison = before.CompareStructure(after);

if (changes.Single() is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 12.3d },
        After: InspectionNode.Scalar { Value: 13.5d }
    } ||
    !snapshot.Equals(comparison.After) ||
    !changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Unexpected comparison.");

[GenerateFieldCatalog("series", TypedFields = true)]
public sealed partial record Series(IReadOnlyList<Method> Methods);

[GenerateInspection, GenerateFieldCatalog("method", TypedFields = true)]
public sealed partial record Method(string Name, IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

共通の入力契約と API は [entrypoints.md](entrypoints.md)。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)、出力構造と書式は [projection.md](projection.md) / [presentation.md](presentation.md)、診断は [diagnostics.md](diagnostics.md)。
