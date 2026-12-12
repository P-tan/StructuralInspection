# Source Generator による宣言的実装

モデルまたは外側ルートに属性を付けられる場合の第一選択。対象ルートに `[GenerateInspection]` を付け、`using StructuralInspection;` で Inspect / CompareStructure の拡張を利用する。Generator は NuGet に同梱される。到達する子型への属性の一律指定、共通インターフェース、partial 宣言は不要。Native AOT / trimming 対象では生成経路を使い、実際に publish/run で検証する。

固定の比較・投影・表示設定はモデルの属性で宣言し、属性で表現できない条件や用途別の上書きには対応する Options を使う。positional record は `[property: ...]`。生成対象型・メンバーが対応していない場合は診断に従う。SI001 を無視して暗黙に Reflection へ切り替えない。

## 項目定義だけを取得する場合

`[GenerateFieldCatalog("method")]` は partial 型に静的な `CreateFieldCatalog()` を生成する。入れ子の外側も partial にする。単独で指定した場合は Inspect / CompareStructure を生成しない。入力インスタンスを用意せずに Fields を親から順に走査できる。参照は CatalogId と FieldId の組。比較用 ID を維持する改名には InspectionId、論理項目の旧 ID だけを固定する場合は FieldId 属性を使う。

### 型付きの項目選択

`[GenerateFieldCatalog("method", TypedFields = true)]` を指定すると、宣言上の項目に `Method.Fields` からアクセスできる。既定は false。実行時の項目一覧は `catalog.Fields`。生成される対象はルート直下の単一値と、直下の `IReadOnlyList<TRow>` などの行リストおよび各行直下の単一値。行に直接の単一値がない場合は生成されない。既存の `Fields` や生成する行の `Reference` などと名前が衝突したら、名前を変更するか `TypedFields` を省略する。

- 定義をツリー表示するときは `var children = catalog.Fields.ToLookup(f => f.Parent);` を作り、`children[null]` から `children[field.Reference]` をたどる。ID の文字列を分割しない。値を含むツリーは `prepared.Inspect(input)` で得る。
- `FieldColumn` は繰り返し内の単一値、`FieldRow` は同じ繰り返しの要素指定。投影行や表示位置とは別に扱う。
- ルートの値は `Method.Fields.Name.Select()`。繰り返し内の値は `var peaks = Method.Fields.Peaks;` として `peaks.Area.Select(peaks.ByKey(7))`。キーを宣言しないリストには `ByIndex(0)`、全要素には `All()`。別の繰り返しの指定とは組み合わせられない。
- 通常の列は `area.Format((value, c) => value.ToString("F2", c.Culture))` を `catalog.CreatePresentation` に渡す。状態を持つ列は `FieldFormat.Variant<TStorage, TBasic>(area.Reference, ...)`。項目の比較規則を指定する場合は `area.WithComparer(catalog, comparer)` が返すカタログを使う。
- `Select` が返す `FieldSelection` は `catalog.Prepare(...)` に渡す。実効カタログとの型の不一致は準備時に検出する。保存データに CLR 型は含まれない。
- 列が実行時に決まる場合や深い入れ子では `FieldReference` と `RepeatBinding` を使う。生成済みの列参照は `area.Reference`、行指定は `peaks.ByKey(7).Binding` で取り出せる。

### 繰り返しから選ぶ

`FieldDefinition.Repetition` が null なら通常項目。繰り返しの場合、位置で選ぶ列は ByIndex、キー付きの列・辞書・集合は ByKey を使う。キーが分かっている場合は ByKey で直接指定すると全行に条件関数を適用せずに済む。`FieldSelection` は `Scalar` の参照を選ぶ。経路上の `Repeated` ごとに外側から順に `RepeatBinding` を一つずつ渡す。`Group` には渡さない。Prepare で参照や型を確認し、Read では値を取得できた Present、行がない Missing、途中が null の NullAncestor を区別する。値自体が null なら Present になる。

### 条件検索

UI の翻訳済みの値や表示書式に合わせて検索する場合は WhereDisplayValue に同じ PresentationContext と PresentationConfiguration を渡す。元の数値や状態を判定する場合は Where<TValue> を使う。どちらも対象範囲と判定用の項目を指定し、取得する項目は別に指定できる。Read は対象の入力だけを絞り込む。CompareStructure は前後の一方でも一致すれば同じ行の両側を比較する。辞書のキーだけならキーの増減、キーと値の両方なら各エントリの追加や削除を一度だけ数える。

### 計算項目

モデルに計算用メンバーを追加せずに済むよう、計算項目を持つ View に GenerateFieldCatalog を付ける。View 単独なら `view.MapSource<Order>(order => new Report(order))`、既存のオブジェクトのルートに追加するなら `orders.Extend(view, order => new Report(order))` を使う。追加する View には独自のカタログ ID を与える。各 FieldReference は元のカタログ ID を維持する。変換は遅延実行されるため、安定した読み取り専用の入力を使う。

行ごとに補正後面積を計算する場合は `catalog.ExtendElement(peaks.Reference, calculated, (Peak p) => new PeakResult(p))` を使う。追加した列を選ぶには `new FieldSelection(PeakResult.Fields.CorrectedArea.Reference, peaks.ByKey(7).Binding)` として追加側の項目と元の行を組み合わせる。元の要素にある面積と補正係数から値を算出し、元の行のキーで選択する。既存の行を列挙し直す必要はない。対象はオブジェクト要素。変換の引数型は Repetition.ElementType と一致させる。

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
var byName = name.WithComparer(catalog, StringComparer.OrdinalIgnoreCase).Prepare(name.Select());
if (byName.CompareStructure(before, after with { Name = "a" }).HasChanges)
    throw new InvalidOperationException("Unexpected name comparison.");

if (!catalog.TryGetField(peaks.Reference, out var list) ||
    list.Repetition is not { Kind: GroupKind.KeyedSequence } repeat ||
    repeat.ElementType != typeof(Peak) || repeat.KeyType != typeof(int))
    throw new InvalidOperationException("Unexpected repeat metadata.");
var selected = catalog.Prepare(area.Select(peaks.ByKey(7)));
if (selected.Read(after).Single() is not FieldValue.Present { Scalar.Value: 13.5d } ||
    selected.CompareStructure(before, after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("Unexpected field selection.");

var context = PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture);
var display = catalog.CreatePresentation(area.Format((value, c) => value.ToString("F2", c.Culture)));
var filter = peaks.WhereDisplayValue(area, context, text => text == "13.50", display);
var formatted = catalog.Prepare(area.Select(filter));
var raw = catalog.Prepare(area.Select(peaks.Where(area, value => value > 13)));
if (formatted.Read(before).Any() || formatted.CompareStructure(before, after).Changes.Single() is not Change.Modified ||
    raw.Read(after).Count() != 2)
    throw new InvalidOperationException("Unexpected predicate selection.");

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

[GenerateInspection, GenerateFieldCatalog("method", TypedFields = true)]
public sealed partial record Method(string Name, IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

共通の入力契約と API は [entrypoints.md](entrypoints.md)。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)、出力構造と書式は [projection.md](projection.md) / [presentation.md](presentation.md)、診断は [diagnostics.md](diagnostics.md)。
