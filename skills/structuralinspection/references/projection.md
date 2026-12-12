# 投影：一覧・比較画面向けの構造変換

元の比較結果を変更せず、出力する項目、階層、並び、表示用キーを制御する。単一スナップショットも比較結果も投影できる。

## 投影用属性

| 属性 | 対象 | 意味と注意点 |
| --- | --- | --- |
| ProjectionIgnore | プロパティ・フィールド | 元Inspection・Changeを保持し出力のみ非表示。 |
| ProjectionFlatten(ComposeName=true, Separator="/") | Object直下のObjectメンバー | 子行を親へ昇格する。元Path不変。nullは省略、空Objectは保持。ComposeName既定false、Separator既定"."。 |
| ProjectionAsList | キー付きSequenceメンバー | 照合キーを維持して投影位置（0始まり）を表示キーにする。通常の位置SequenceやMapに適用しない。 |
| Display(Name="面積", Order=1) | プロパティ・フィールド、enum定数 | 名前・静的表示順。Nameは比較IDを変えない。Orderは出力順であり比較順ではない。 |

## 操作と設定

- `snapshot.Project(options)` → ProjectedNode?。
- `comparison.Project(options, changesOnly: true)` → ProjectedComparison。既定は変更のみ、false は全体。
- `comparison.Project(beforeOptions: ..., afterOptions: ..., changesOnly: false)` → 左右に異なる設定を適用。

`ProjectionConfiguration.CreateBuilder()` は Ignore/Include、Order(int?)、Flatten(bool enabled=true,bool composeName=false,string separator=".")、AsList、AsEntries、OriginalShape、DisplayKey(DisplayKeyKind, memberId)、ResetDisplayKey。For<T>(), Member, At(元Path)。属性 ProjectionIgnore / ProjectionFlatten / ProjectionAsList / Display.Order も使用できる。Flatten は Object の直下の Object を展開、null は省略、空 Object は保持。表示用キーは元 Identity・元位置・投影位置・元メンバーID のいずれか。表示キーは照合に影響させない。AsList は KeyedSequence、AsEntries は Map にのみ適用する。AsEntries は合成 MapEntry / MapKey / 値を表示し、新規 Change を作らない。null 側は元の Scalar を保持する。DisplayKeyKind は Identity / SourceIndex / ProjectedIndex / Member。Member を指定する場合は元の直接 Scalar メンバーの比較用 ID（表示名ではない）を渡す。

ProjectedComparison.Before / After は nullable、Changes は元の Change と Visibility の全組。Hidden / PartiallyVisible / Visible を区別。ProjectedNode.Origin は片側の元ノード・元Path・元位置、Index は投影位置。Source は左右の元 Node/Path/Index、DirectChange、RelatedChange、IsBoundary を保持し、同じ投影内の対応する行は共有 Source で照合する。Source.Before / After は元ノード、BeforePath / AfterPath は実パス、BeforeIndex / AfterIndex は元位置。ProjectionVisibility は Visible / PartiallyVisible / Hidden。比較投影は既定で changesOnly: true。左右別の設定は comparison.Project(beforeOptions: ..., afterOptions: ...) を使う。子列は IEnumerable<ProjectedNode>。再列挙時の行参照や内部実体化方式を仮定しない。

ProjectionConfiguration.Empty または null は既定設定。Path > メンバー > 型 > 属性 > 既定を軸別に解決する。UseDefaults(false) は属性由来の既定値を意図的に無効化する場合だけ使用。変更のみの投影でも追加・削除部分木全体を保持する。Order(null) は既定順への解除。Flatten(enabled: false) で既定の展開を解除。ProjectionRole は Node / MapEntry / MapKey、ProjectionShape は Original / AsList / AsEntries。合成行は元Pathを共有し得るので Role と Source を使い分ける。ルート除外時は該当側が null。比較結果の Changes は非表示の差分も含む。行の参照同一性・内部の評価方式は仮定しない。

単一投影の `node.EnumerateRows()` は (Node, Depth) を深さ優先先行順で返す。比較投影の `projected.EnumerateRows()` は左右行と各Depthを持つComparisonRow列を返す。既定はAfter順、ComparisonRowOrder.Beforeで変更前順を優先する。片側行なしと元ノード欠損は異なるのでSourceを参照する。書式化や再比較はしない。比較列挙は開始時に索引を構築する。

### 属性だけの実行例：追加・削除・並べ替えと非表示差分

独立した Program.cs（implicit usings 有効）。安定 ID で要素を照合し、元の差分を保持したまま連番表示する。比較からの除外、出力のみ非表示、表示上の丸めと衝突を区別する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

var before = new Method(10, [new Peak(1, 1.2344), new Peak(2, 2), new Peak(3, 3)], 100);
var after = new Method(11, [new Peak(2, 2), new Peak(1, 1.2345), new Peak(4, 4)], 200);
if (!before.CompareStructure(after).HasChanges) throw new InvalidOperationException("Expected a change.");
var comparison = before.CompareStructure(after);
if (comparison.Changes.Count() != 5 ||
    comparison.Changes.OfType<Change.Added>().Count() != 1 ||
    comparison.Changes.OfType<Change.Removed>().Count() != 1 ||
    comparison.Changes.OfType<Change.Reordered>().Count() != 1 ||
    !before.CompareStructure(after).Changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Unexpected change set.");

var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (comparison.Changes.Any(x => x.Path.LastSegment is PathSegment.Member { Id: "Cache" }))
    throw new InvalidOperationException("InspectionIgnore must exclude Cache.");
var changed = comparison.Project();
var audit = changed.Changes.Single(x =>
    x.Change.Path.LastSegment is PathSegment.Member { Id: "Audit" });
if (audit.Visibility != ProjectionVisibility.Hidden)
    throw new InvalidOperationException("Audit must remain a hidden change.");

var full = comparison.Project(changesOnly: false);
var peaks = full.After!.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Member { Id: "Peaks" });
if (peaks.Shape != ProjectionShape.AsList ||
    peaks.Children.First().GetDisplayKey(context) != "0")
    throw new InvalidOperationException("ProjectionAsList failed.");
var peak = peaks.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Key { Value: 1 });
var area = peak.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Member { Id: "Area" });
var display = area.GetChangeDisplay(context);
if (display is not { HasDisplayCollision: true, Before: "1.23", After: "1.23" } ||
    area.GetDisplayName(context) != "面積" ||
    area.Origin.Node is not InspectionNode.Scalar { Value: 1.2345 })
    throw new InvalidOperationException("Presentation changed comparison semantics.");
Console.WriteLine($"{area.GetDisplayName(context)}: {display.Before} -> {display.After} (collision)");

[GenerateInspection]
public sealed record Method(
    [property: ProjectionIgnore] int Audit,
    [property: ProjectionAsList, Display(Name = "ピーク")] IReadOnlyList<Peak> Peaks,
    [property: InspectionIgnore] int Cache);
public sealed record Peak(
    [property: InspectionKey, ProjectionIgnore] int Id,
    [property: Display(Name = "面積"), DisplayFormat(DataFormatString = "{0:F2}")] double Area);
```


書式と表示名は [presentation.md](presentation.md)。辞書の AsEntries とキー・値の独立書式の実行例も同ファイルにある。

### Flattenの区切りの多言語化

固定区切りは従来の `Flatten(composeName: true, separator: "/")` / `ProjectionFlattenAttribute.Separator`。カルチャ依存の名前合成は `FlattenWithName(culture => resources.GetString("Join", culture))`、宣言型では `[ProjectionFlatten(ComposeName = true, SeparatorResourceKey = "Join", SeparatorResourceType = typeof(MyResources))]` を利用します。属性のリソース型省略時は既存PresentationResourceの既定型を使用します。UICultureは表示時に解決され、同じ投影結果を複数言語で再利用できます。null結果のフォールバックは動的指定ではピリオド、属性ではSeparator。空文字は有効です。
