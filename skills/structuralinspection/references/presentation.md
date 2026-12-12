# 表示名・書式・表示衝突

元の型付き値・比較Identityを変更せず、利用者向けの文字列を生成する。表示用カルチャとリソース選択を分離する。

## 表示用属性

| 属性 | 対象 | 意味と注意点 |
| --- | --- | --- |
| Display(Name="面積", Order=1) | プロパティ・フィールド、enum定数 | 名前・静的表示順。Nameは比較IDを変えない。Orderは出力順であり比較順ではない。 |
| DisplayFormat(DataFormatString="{0:F3}", NullDisplayText="—") | Scalarメンバー | 複合書式（引数0）とnullの表示。コレクション自体に付けず、要素/キーには下記Formatterを選ぶ。 |
| PresentationFormatter(typeof(MyFormatter), Target=PresentationFormatTarget.Element) | プロパティ・フィールド | 宣言型に厳密に一致する型付きカスタム書式。TargetはValue（既定）/ Element / Key。対象が存在すること。 |

**書式が固定のモデルでは、キー・要素の書式も属性で宣言する。** 例えば辞書メンバーに PresentationFormatter を Target=Key と Target=Element でそれぞれ指定し、対応する IPresentationFormatter<string> / IPresentationFormatter<int> などを実装する。AsEntries のように ProjectionConfiguration が必要でも、書式まで Builder に移す必要はない。

特定の元Pathだけを動的に上書きする場合、属性で宣言済みの既定書式を Builder に再登録しない。例えば `var b = PresentationConfiguration.CreateBuilder(); b.At(valueCell.Origin.Path).Formatter<int>((v,c) => v.ToString("D4",c));` として Build すれば、他の値・キーには属性由来の既定書式が残る。UseDefaults(false) は使用しない。

## 操作と動的設定

`PresentationConfiguration.CreateBuilder()` は For<T>() / Member / At(元Path) の DisplayName / Label / Formatter、コレクションメンバーの Elements<T>() / Keys<T>() の Formatter。型付きスコープでは Formatter の型を固定する。型スコープの Formatter は同じ宣言型の値・キーに適用。元Pathの At(path) だけは Formatter<T> / KeyFormatter<T> / UseDefaultKeyFormatter を提供する。指定した宣言型が対象の元ノード・キーと一致する必要がある。該当ノードがない場合、誤った型設定が未検証になる。Projection と Presentation は元Path > メンバー > 型 > 属性 > 既定を軸別に適用。コレクションスコープは直下の元要素・キーに限定される。同一軸の競合は避ける。UseDefaults(false) は宣言的既定の無効化。個別の UseDefaultLabel / UseDefaultFormatter / UseDefaultKeyFormatter も使える。

Culture は数値・日時等、UICulture はリソースの選択。PresentationContext.ForCulture は両方を設定する。Display / DisplayFormat / PresentationFormatter / IPresentationFormatter<T> / PresentationResource / PresentationResourceKey を使用可能。PresentationFormatTarget は Value / Element / Key。既定の数値表示は精度を保持する。書式で同じ文字列になっても値や差分を変更しない。GetChangeDisplay の HasDisplayCollision を利用側で扱い、自動的に異なる書式へ変更しない。ProjectedNode.GetDisplayName(context,options) は string、GetDisplayValue / GetDisplayKey は string?、GetChangeDisplay は ScalarChangeDisplay?（Before / After / HasDisplayCollision）。非Scalar行では値やScalar差分表示が得られない場合がある。元の Scalar 値は row.Origin.Node を InspectionNode.Scalar としてパターンマッチし、Value から取得する。Change.GetChangeDisplay(context) は既定書式だけを使う。型別 Formatter が null を返す場合は既定書式を使用する。

PresentationContext.Current は呼び出し時のカルチャを取得する。PresentationConfiguration.Empty または null は既定設定。Path > メンバー > 型 > 属性 > 既定を軸別に解決。単一元ノードの既定表示には `segment.GetDisplayName(context)` / `scalar.GetDisplayValue(context)`。左右で異なる表示設定を使うときは `row.GetChangeDisplay(context, beforeOptions: ..., afterOptions: ...)`。Change.GetChangeDisplay(context) は既定書式による表示。ScalarChangeDisplay の Before / After は表示文字列、HasDisplayCollision は異なる元値が同じ文字列となる場合の通知。比較結果は変更しない。

### 属性だけの実行例：構造展開・表示位置・型付き書式

固定設定をモデルに集約し、Optionsなしで動作する独立 Program.cs。Formatter は static class ではなく、アクセス可能な具象 class/struct で `IPresentationFormatter<T>` を実装し、`public static string? Format(T value, CultureInfo culture)` を定義する。null戻り値は標準表示へのフォールバック。Value/Element/Keyごとに1書式のみ。同じTargetにDisplayFormatとPresentationFormatterを併用しない。Elementは対応コレクション直下のScalar値、Keyは対応するキー（Map/Set/キー付きSequence）を指定する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

var before = new Configuration(new Calibration(1), new Calibration(2),
    new Dictionary<int,double> { [7] = 1.25 }, Mode.Disabled);
var after = before with { Details = new Calibration(3), Mode = Mode.Enabled };
var comparison = before.CompareStructure(after);
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var view = comparison.Project(changesOnly: false);
var rows = view.After!.Children.ToArray();
var atomic = rows.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Atomic" });
var slope = rows.Single(x => x.GetDisplayName(context) == "Details/Slope");
var mode = rows.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "stable.mode" });
var limits = rows.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Limits" });
var entry = limits.Children.Single();
if (atomic.Origin.Node is not InspectionNode.Scalar ||
    slope.Origin.Node is not InspectionNode.Scalar { Value: 3d } ||
    slope.Origin.Path.Count != 2 ||
    !ReferenceEquals(rows[0], mode) ||
    mode.GetDisplayValue(context) != "有効" ||
    entry.GetDisplayKey(context) != "#7" ||
    entry.GetDisplayValue(context) != "1.250 mg/L" ||
    comparison.Changes.Count() != 2 ||
    !before.CompareStructure(after).Changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Declarative attribute contract failed.");

[GenerateInspection]
public sealed record Configuration(
    Calibration Atomic,
    [property: InspectionStructural, ProjectionFlatten(ComposeName = true, Separator = "/")]
    Calibration Details,
    [property: PresentationFormatter(typeof(UnitFormatter), Target = PresentationFormatTarget.Element)]
    [property: PresentationFormatter(typeof(KeyFormatter), Target = PresentationFormatTarget.Key)]
    IReadOnlyDictionary<int,double> Limits,
    [property: InspectionId("stable.mode"), Display(Name = "モード", Order = -1)] Mode Mode);

[InspectionAtomic]
public sealed record Calibration(double Slope);
public enum Mode
{
    [Display(Name = "無効")] Disabled,
    [Display(Name = "有効")] Enabled
}
public sealed class UnitFormatter : IPresentationFormatter<double>
{
    public static string Format(double value, CultureInfo culture) => value.ToString("F3", culture) + " mg/L";
}
public sealed class KeyFormatter : IPresentationFormatter<int>
{
    public static string Format(int value, CultureInfo culture) => "#" + value.ToString(culture);
}
```


## 動的設定の実行例 B: 実行時に選ばれる辞書書式の設定

単独の Program.cs。ここではキー・値の既定書式自体が実行時に選択される、またはモデルに属性を追加できない場合を想定する。固定書式のモデルなら上の属性例を選び、動的な Path 上書きだけを Builder に記述する。Map の key の比較は対応 BCL 辞書の Comparer に基づく。表示に使うキー名と等価性を混同しない。AsEntries の合成行は元の Path を共有するため、表示名や Path だけで合成行を区別しない。

```csharp
using System.Globalization;
using StructuralInspection;

var before = new Report(new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 7 });
var after = new Report(new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 8 });
var comparison = before.CompareStructure(after);
var change = comparison.Changes.OfType<Change.Modified>().Single();
if (comparison.Changes.Count() != 1 ||
    change.Before.Segment is not PathSegment.Key { Value: "A" } ||
    change.After.Segment is not PathSegment.Key { Value: "a" })
    throw new InvalidOperationException("Map key identity failed.");

var pb = ProjectionConfiguration.CreateBuilder();
pb.For<Report>().Member(x => x.Values).AsEntries();
var view = comparison.Project(pb.Build(), changesOnly: false);
var entry = view.After!.Children.Single().Children.Single();
var cells = entry.Children.ToArray();
var sb = PresentationConfiguration.CreateBuilder();
sb.For<Report>().Member(x => x.Values).Keys<string>().Formatter((v,_) => "key:" + v);
sb.For<Report>().Member(x => x.Values).Elements<int>().Formatter((v,c) => v.ToString("D3",c));
var presentation = sb.Build();
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (cells.Length != 2 ||
    cells[0].GetDisplayValue(context,presentation) != "key:a" ||
    cells[1].GetDisplayValue(context,presentation) != "008")
    throw new InvalidOperationException("Independent key/value presentation failed.");

// Exact original path overrides a member element formatter, without modifying the key rule.
sb.At(cells[1].Origin.Path).Formatter<int>((v,c) => v.ToString("D4",c));
var pathOverride = sb.Build();
if (cells[0].GetDisplayValue(context,pathOverride) != "key:a" ||
    cells[1].GetDisplayValue(context,pathOverride) != "0008" ||
    cells[1].GetDisplayValue(context,presentation) != "008")
    throw new InvalidOperationException("Path override or immutable settings failed.");

[GenerateInspection]
public sealed record Report(IReadOnlyDictionary<string,int> Values);
```


多言語化は [localization.md](localization.md)。投影の構造・表示位置は [projection.md](projection.md)。

## Markdown と HTML

`comparison.RenderMarkdown(context)` は変更部分だけを左右の列に出力する。全件は `comparison.Project(changesOnly: false).RenderHtml(context)`。単一の構造は `snapshot.RenderMarkdown(context)` で階層リストになる。HTML は断片として返す。既存の ProjectedNode / ProjectedComparison は再利用でき、`view.WriteMarkdown(writer, context)` と `view.WriteHtml(writer, context)` は呼び出し元の TextWriter に書き込む。

最後の引数に RenderConfiguration を渡す。Layout は RenderLayout.Flat / Tree / Grouped、ValueLayout は ComparisonValueLayout.SideBySide / Inline、ChangedSubtrees は SubtreeExpansion.Collapsed / Expanded / DepthLimited。Presentation と左右別の BeforePresentation / AfterPresentation で表示を指定する。Labels は見出しや状態、PathFormat は表示パス書式を UI カルチャから解決する。元の差分件数は Comparison.Changes から取る。

## 計測値と代替状態

通常の列には `catalog.CreatePresentation(FieldFormat.For<decimal>(area, (n, c) => n.ToString("F2", c.Culture)))` を使う。列の等価性を変えるときだけ `WithComparer` を指定する。

数値と測定不能などを保持する新しいモデルでは、列の宣言型を `ReportValue<decimal?>` とする。Value、Text、Unavailable、Error の各状態をそのまま区別できる。基本型は入力なしで取得でき、WithVariant は不要。エラーの詳細は比較し、表示は既定でコードだけを使う。

既存の独自型を使う場合はアプリの型を `[InspectionAtomic]` で一つの値として扱い、`WithVariant<TStorage, TBasic>` で基本値を取り出す。数値なら `(true, 数値)`、状態なら `(false, default)`。格納値自体の null は状態側に届く。画面の書式選択には `BasicType` と `IsNumeric` を使う。`WithVariantComparer` で基本値と状態の等価性を分け、`FieldFormat.Variant<TStorage, TBasic>` に両方の表示関数を渡せる。合成後のカタログで作った表示設定を同じカタログの `FieldValue.Present.GetDisplayValue`、表示検索、出力に渡す。表示結果の一致を値の一致とみなさない。
