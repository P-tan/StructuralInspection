# StructuralInspection API利用契約

[基本の使い方](../SKILL.md) で目的と操作を確認し、以下から必要な契約・実装例を選ぶ。


## 宣言的属性リファレンス

固定の比較・出力・表示契約は、変更可能なモデル上の属性を第一選択とする。下記の表は公開属性の一覧。動的 Options は属性で表現できない設定または用途別の上書き用であり、属性設定と二重に実装しない。すべての独自属性は `using StructuralInspection;`、標準の Display / DisplayFormat は `using System.ComponentModel.DataAnnotations;` で使用する。

| 属性 | 対象 | 意味と注意点 |
| --- | --- | --- |
| GenerateInspection | class / struct / interface | 宣言型に対する Inspect / Diff / Compare 拡張を生成。ルートに付ける。到達する子型に一律に付ける必要はない。 |
| InspectionKey | 要素型の公開プロパティ・フィールド | 順序付き要素の直接メンバーを照合キーに指定。1メンバーのみ。複数属性では複合キーにならない。複合キーは KeyBy。キーは非null、一意、安定。 |
| InspectionId("stable.id") | 公開プロパティ・フィールド | メンバーの比較IDを明示。未指定はメンバー名。空白・重複不可。表示名やリソースキーとは独立。 |
| InspectionIgnore | プロパティ・フィールド | 既定の検査・比較から除外。取得済みSnapshotの後段Projectionでは復元できない。 |
| InspectionAtomic | class / struct / interface、プロパティ・フィールド | 値をScalarとして扱う。型の既定等価性（または明示Equality）が用途に合う場合だけ使う。 |
| InspectionStructural | class / struct / interface、プロパティ・フィールド | 対応する構造展開を明示。メンバー指定で型のAtomicを上書き可能。非対応型を対応可能にはしない。同一箇所のAtomicとの併用不可。 |
| ProjectionIgnore | プロパティ・フィールド | 元Snapshot・Diffを保持し出力のみ非表示。 |
| ProjectionFlatten(ComposeName=true, Separator="/") | Object直下のObjectメンバー | 子行を親へ昇格する。元Path不変。nullは省略、空Objectは保持。ComposeName既定false、Separator既定"."。 |
| ProjectionAsList | キー付きSequenceメンバー | 照合キーを維持して投影位置（0始まり）を表示キーにする。通常の位置SequenceやMapに適用しない。 |
| Display(Name="面積", Order=1) | プロパティ・フィールド、enum定数 | 名前・静的表示順。Nameは比較IDを変えない。Orderは出力順であり比較順ではない。 |
| DisplayFormat(DataFormatString="{0:F3}", NullDisplayText="—") | Scalarメンバー | 複合書式（引数0）とnullの表示。コレクション自体に付けず、要素/キーには下記Formatterを選ぶ。 |
| PresentationFormatter(typeof(MyFormatter), Target=PresentationFormatTarget.Element) | プロパティ・フィールド | 宣言型に厳密に一致する型付きカスタム書式。TargetはValue（既定）/ Element / Key。対象が存在すること。 |
| PresentationResource(typeof(Labels), KeyPattern="{Type}_{Member}") | assembly / class / struct / interface / enum | 既定の表示リソース型・キー命名。型指定がassembly指定に優先。 |
| PresentationResourceKey("Custom", ResourceType=typeof(Labels)) | プロパティ・フィールド（enum定数含む） | 個別キーと任意のリソース型を指定。型省略時は既定リソース型が必要。Display.Name/ResourceTypeによる明示名と競合させない。 |

positional record では `[property: InspectionKey]` や `[property: Display(Name = "面積")]` のようにプロパティを対象にする。型属性は型宣言の直前、enum定数は `[Display(Name = "有効")] Enabled = 1` のように指定する。Generatorの対象は公開のインスタンスGetter・フィールド等の対応宣言メンバーであり、privateやstaticを勝手に検査しない。アクセス可能性や非対応型はコンパイラ診断に従う。

### 属性だけの実行例：追加・削除・並べ替えと非表示差分

独立した Program.cs（implicit usings 有効）。安定 ID で要素を照合し、元の差分を保持したまま連番表示する。比較からの除外、出力のみ非表示、表示上の丸めと衝突を区別する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

var before = new Method(10, [new Peak(1, 1.2344), new Peak(2, 2), new Peak(3, 3)], 100);
var after = new Method(11, [new Peak(2, 2), new Peak(1, 1.2345), new Peak(4, 4)], 200);
if (!before.Diff(after).Any()) throw new InvalidOperationException("Expected a change.");
var comparison = before.Compare(after);
if (comparison.Changes.Count != 5 ||
    comparison.Changes.OfType<Change.Added>().Count() != 1 ||
    comparison.Changes.OfType<Change.Removed>().Count() != 1 ||
    comparison.Changes.OfType<Change.Reordered>().Count() != 1 ||
    !before.Diff(after).SequenceEqual(comparison.Changes))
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

### 属性だけの実行例：構造展開・表示位置・型付き書式

固定設定をモデルに集約し、Optionsなしで動作する独立 Program.cs。Formatter は static class ではなく、アクセス可能な具象 class/struct で `IPresentationFormatter<T>` を実装し、`public static string? Format(T value, CultureInfo culture)` を定義する。null戻り値は標準表示へのフォールバック。Value/Element/Keyごとに1書式のみ。同じTargetにDisplayFormatとPresentationFormatterを併用しない。Elementは対応コレクション直下のScalar値、Keyは対応するキー（Map/Set/キー付きSequence）を指定する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

var before = new Configuration(new Calibration(1), new Calibration(2),
    new Dictionary<int,double> { [7] = 1.25 }, Mode.Disabled);
var after = before with { Details = new Calibration(3), Mode = Mode.Enabled };
var comparison = before.Compare(after);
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
    comparison.Changes.Count != 2 ||
    !before.Diff(after).SequenceEqual(comparison.Changes))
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

### リソースとenumのローカライズ

- 単純な固定名は Display(Name=...)。個別リソースなら Display(Name=nameof(Labels.SomeKey), ResourceType=typeof(Labels))。多数のメンバー・enumには型またはassemblyの PresentationResource を使い、例外のみ PresentationResourceKey で上書きする。型の既定 > assemblyの既定。明示名 > 既定命名。リソース型はアクセス可能で、キーに対応する public static string プロパティ（public getter）が必要。実際の翻訳は ResourceManager を使用する。
- 既定 KeyPattern は {Type}_{Member}。Type は宣言型名（ネスト型は "_" 連結、ジェネリックのarityを除く）、Member は元のメンバー名（InspectionIdではない）、Namespace は "." を "_" に変換した名前。自動キーの重複・未知のトークンは診断対象。
- Visual Studio等でneutral .resxからアクセス可能な強い型付きリソースクラスを生成し、カルチャ別 .ja.resx 等を追加する。neutralのキーと型のプロパティを同期する。外部リソースアセンブリも利用可能。Generatorにneutral .resxを AdditionalFiles として登録すると内容を追加検証できる（任意、同名の候補を複数登録しない）。翻訳欠落は親/neutralへフォールバック。表示のCultureとUICultureを分離する。
- enum定数のDisplay/PresentationResourceを値・キーの既定表示に利用できる。通常enumの別名や未定義値は新しいIdentityを作らない。[Flags] enumはビット単位の集合として検査される。値全体をScalarで比較したい場合はメンバーをInspectionAtomicで指定する。

次のリソース例は複数ファイル構成。Consoleプロジェクトの RootNamespace を SkillExamples に設定（csprojの PropertyGroupに RootNamespace=SkillExamples）、Program.csと2個の.resxをプロジェクトルートに配置する。実プロジェクトでは対応する生成済みリソースクラスを使用してよい。ここでは手書きの最小型で要件を明示する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Resources;
using StructuralInspection;

var snapshot = new LocalizedMethod(1.25, Mode.B, 7).Inspect();
var view = snapshot.Project()!;
var ja = new PresentationContext(CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ja-JP"));
var en = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("en-US"));
var threshold = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Threshold" });
var mode = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Mode" });
var manual = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Manual" });
if (threshold.GetDisplayName(ja) != "閾値" ||
    threshold.GetDisplayName(en) != "Threshold" ||
    threshold.GetDisplayValue(ja) != "1,25" ||
    mode.GetDisplayValue(ja) != "Mode B" ||
    manual.GetDisplayName(ja) != "手動" ||
    manual.GetDisplayName(en) != "Manual")
    throw new InvalidOperationException("Resource or culture contract failed.");

[GenerateInspection, PresentationResource(typeof(Labels))]
public sealed record LocalizedMethod(
    [property: DisplayFormat(DataFormatString = "{0:F2}")] double Threshold,
    Mode Mode,
    [property: PresentationResourceKey(nameof(Labels.ManualLabel))] int Manual);

[PresentationResource(typeof(Labels))]
public enum Mode { A, B }

public static class Labels
{
    public static ResourceManager ResourceManager { get; } = new("SkillExamples.Labels", typeof(Labels).Assembly);
    public static string LocalizedMethod_Threshold => ResourceManager.GetString(nameof(LocalizedMethod_Threshold), CultureInfo.CurrentUICulture)!;
    public static string LocalizedMethod_Mode => ResourceManager.GetString(nameof(LocalizedMethod_Mode), CultureInfo.CurrentUICulture)!;
    public static string ManualLabel => ResourceManager.GetString(nameof(ManualLabel), CultureInfo.CurrentUICulture)!;
    public static string Mode_A => ResourceManager.GetString(nameof(Mode_A), CultureInfo.CurrentUICulture)!;
    public static string Mode_B => ResourceManager.GetString(nameof(Mode_B), CultureInfo.CurrentUICulture)!;
}
```

### Labels.resx

```xml
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <data name="LocalizedMethod_Threshold"><value>Threshold</value></data>
  <data name="LocalizedMethod_Mode"><value>Mode</value></data>
  <data name="ManualLabel"><value>Manual</value></data>
  <data name="Mode_A"><value>Mode A</value></data>
  <data name="Mode_B"><value>Mode B</value></data>
</root>
```

### Labels.ja.resx

```xml
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <data name="LocalizedMethod_Threshold"><value>閾値</value></data>
  <data name="ManualLabel"><value>手動</value></data>
  <data name="Mode_A"><value>モードA</value></data>
</root>
```

この例では明示したCultureによる数値書式とUICultureによる名前解決、欠落したMode_Bのneutral fallbackを検証する。PresentationContextを変えるだけで再表示でき、比較のやり直しは不要。


## 比較と結果

宣言型に基づく構造展開。入力は不変・非循環で Getter、Comparer、キーセレクターが安定し副作用がないこと。任意の実行時派生型や未知の比較ポリシーは推測しない。値の比較と表示は独立。

- `InspectionNode.Scalar` は Value / DeclaredType、`InspectionNode.Group` は Kind / KeyType / Children。InspectionArray<T> は読み取り専用・順序付き値等価、default は空。Count・インデクサ・foreach を使える。外部からの構築・変更は不可。
- PathSegment.Root / Member(Id) / Key(Value, KeyType) / Index(Position) は比較用の同一性。InspectionPath.Root は空。パスの通常列挙は root-first。Count / IsRoot / Parent / LastSegment / Append / Concat / StartsWith / RelativeTo / Create / LeafFirst を使用できる。Root segment を Append してはいけない。GetChildren / EnumerateNodes / EnumerateScalars / TryGetNode は元スナップショット用。GetChildren() は InspectionArray<InspectionNode>、EnumerateNodes() は IEnumerable<(InspectionPath Path, InspectionNode Node)>、EnumerateScalars() は IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)>。TryGetNode(InspectionPath path, out InspectionNode? result) は存在確認を返す。部分木を起点とした列挙・検索の Path は相対パス。null Scalar と欠損を区別する。
- Change.Added / Removed / Modified / Reordered はパターンマッチで処理。基底 Change に Kind / Before / After はない。Added.After / Added.AfterIndex、Removed.Before / Removed.BeforeIndex、Modified.Before / Modified.After / Modified.PolicyChanges、Reordered.BeforeOrder / AfterOrder を使う。Reordered は残存キーの相対順序の変化であってパッチ操作ではない。等価キーの実表記は左右で異なり得る。Change.Path は比較用アドレス。GroupKind の Object / Map / Set は順序に依存しない（OrderedDictionary の順序付き Map では相対順序も比較される）。
- 対応 BCL 辞書・集合の有効比較ポリシーは保持する。未知の辞書・集合のポリシーを仮定しない。シーケンスは宣言型の既定等価性、明示 Equality を使える。

## 動的設定（宣言的属性の補完・上書き）

固定のルールは属性を使用する。Options は属性が付けられない型・メンバー、複合キー、カスタムComparer、画面や実行時の条件に応じた上書きなどに利用する。UseDefaults(false) はProjection/Presentation各軸の宣言的既定値を意図的に無効にする場合だけ使用する。


`InspectionOptions.CreateBuilder()` で比較の対象・展開・等価性・キーを設定し Build。For<T>() / Member(x=>x.Property) / Elements<T>()。Key は直接メンバー、KeyBy は型付き計算キー（タプル等）。キーは安定、非null、一意。Comparer の等価性・ハッシュは整合させる。メンバー設定 > 型設定 > メンバー属性 > 型属性 > 既定。要素キーはコレクションメンバーの Elements 設定 > 要素型設定 > InspectionKey > 位置。InspectionIgnore は元データから除外する。非表示だけなら ProjectionIgnore を選ぶ。設定済みBuilderを変更しても Build 済みの設定は変化しない。型・メンバーの選択式は直接の宣言メンバーに限る（ネスト・算術式は KeyBy の計算式とは区別）。同一スコープ・軸の矛盾は拒否される。

`ProjectionOptions.CreateBuilder()` は Ignore/Include、Order(int?)、Flatten(bool enabled=true,bool composeName=false,string separator=".")、AsList、AsEntries、OriginalShape、DisplayKey(DisplayKeyKind, memberId)、ResetDisplayKey。For<T>(), Member, At(元Path)。属性 ProjectionIgnore / ProjectionFlatten / ProjectionAsList / Display.Order も使用できる。Flatten は Object の直下の Object を展開、null は省略、空 Object は保持。表示用キーは元 Identity・元位置・投影位置・元メンバーID のいずれか。表示キーは照合に影響させない。AsList は KeyedSequence、AsEntries は Map にのみ適用する。AsEntries は合成 MapEntry / MapKey / 値を表示し、新規 Change を作らない。null 側は元の Scalar を保持する。DisplayKeyKind は Identity / SourceIndex / ProjectedIndex / Member。Member を指定する場合は元の直接 Scalar メンバーの比較用 ID（表示名ではない）を渡す。

ProjectedComparison.Before / After は nullable、Changes は元の Change と Visibility の全組。Hidden / PartiallyVisible / Visible を区別。ProjectedNode.Origin は片側の元ノード・元Path・元位置、Index は投影位置。Source は左右の元 Node/Path/Index、DirectChange、RelatedChange、IsBoundary を保持し、同じ投影内の対応する行は共有 Source で照合する。Source.Before / After は元ノード、BeforePath / AfterPath は実パス、BeforeIndex / AfterIndex は元位置。ProjectionVisibility は Visible / PartiallyVisible / Hidden。比較投影は既定で changesOnly: true。左右別の設定は comparison.Project(beforeOptions: ..., afterOptions: ...) を使う。子列は IEnumerable<ProjectedNode>。再列挙時の行参照や内部実体化方式を仮定しない。

`PresentationOptions.CreateBuilder()` は For<T>() / Member / At(元Path) の DisplayName / Label / Formatter、コレクションメンバーの Elements<T>() / Keys<T>() の Formatter。型付きスコープでは Formatter の型を固定する。型スコープの Formatter は同じ宣言型の値・キーに適用。元Pathの At(path) だけは Formatter<T> / KeyFormatter<T> / UseDefaultKeyFormatter を提供する。指定した宣言型が対象の元ノード・キーと一致する必要がある。該当ノードがない場合、誤った型設定が未検証になる。Projection と Presentation は元Path > メンバー > 型 > 属性 > 既定を軸別に適用。コレクションスコープは直下の元要素・キーに限定される。同一軸の競合は避ける。UseDefaults(false) は宣言的既定の無効化。個別の UseDefaultLabel / UseDefaultFormatter / UseDefaultKeyFormatter も使える。

Culture は数値・日時等、UICulture はリソースの選択。PresentationContext.ForCulture は両方を設定する。Display / DisplayFormat / PresentationFormatter / IPresentationFormatter<T> / PresentationResource / PresentationResourceKey を使用可能。PresentationFormatTarget は Value / Element / Key。既定の数値表示は精度を保持する。書式で同じ文字列になっても値や差分を変更しない。GetChangeDisplay の HasDisplayCollision を利用側で扱い、自動的に異なる書式へ変更しない。ProjectedNode.GetDisplayName(context,options) は string、GetDisplayValue / GetDisplayKey は string?、GetChangeDisplay は ScalarChangeDisplay?（Before / After / HasDisplayCollision）。非Scalar行では値やScalar差分表示が得られない場合がある。元の Scalar 値は row.Origin.Node を InspectionNode.Scalar としてパターンマッチし、Value から取得する。Change.GetChangeDisplay(context) は既定書式だけを使う。型別 Formatter が null を返す場合は既定書式を使用する。

## 診断と検証

SI001: 非対応の構造。宣言型、アクセス可能なメンバー、非対応コレクションを確認。明示 Atomic は型の等価性が用途に合う場合に限る。
SI002: 表示リソース型・キー設定を確認。SI003: 登録したリソース定義を確認。部分翻訳や外部アセンブリも考慮する。
SI005: Formatter の型・Target・アクセス可能性・IPresentationFormatter<T> の実装を確認。
診断メッセージの詳細に従い、警告抑制や暗黙の Reflection フォールバックで回避しない。

Generator の実際のコンパイル、既定・設定付き・Reflection（対象環境のみ）の意味論、直接 Diff と取得済み snapshot の Diff を検証する。空コレクション・null・NaN・キー重複・並べ替え・非表示差分・複合キー・カルチャ・表示衝突・Any の短絡を必要に応じてカバー。Native AOT は生成経路で実際に publish/run する。

## 動的設定の実行例 A: 属性を持たない要素の複合キーと等価性

単独の Program.cs。InspectionOptions は比較時に渡す。文字列の大文字小文字を比較上無視する場合の設定と、表示のための書式変更は別物。複合キーには要素型の KeyBy を使う。

```csharp
using StructuralInspection;

var builder = InspectionOptions.CreateBuilder();
builder.For<Reading>().KeyBy(x => (x.Channel, x.Number));
builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
var options = builder.Build();
var before = new Run([new(1, 1, "Peak", 10), new(2, 1, "Other", 20)]);
var after = new Run([new(2, 1, "OTHER", 20), new(1, 1, "PEAK", 11)]);
var changes = before.Diff(after, options).ToArray();
var modified = changes.OfType<Change.Modified>().Single();
if (changes.Length != 2 || changes.OfType<Change.Reordered>().Count() != 1 ||
    modified.Path.LastSegment is not PathSegment.Member { Id: "Area" } ||
    modified.Before is not InspectionNode.Scalar { Value: 10d } ||
    modified.After is not InspectionNode.Scalar { Value: 11d })
    throw new InvalidOperationException("Composite key or equality contract failed.");

var oldTree = before.Inspect(options);
var newTree = after.Inspect(options);
if (!changes.SequenceEqual(oldTree.Diff(newTree)) ||
    !newTree.TryGetNode(modified.Path, out var found) ||
    found is not InspectionNode.Scalar { Value: 11d })
    throw new InvalidOperationException("Snapshot or path contract failed.");
foreach (var (path, scalar) in newTree.EnumerateScalars())
    Console.WriteLine($"{path.Count}: {scalar.Value}");

// 明示的 Reflection が必要な環境では宣言型を同じにする。
if (!changes.SequenceEqual(ReflectionInspection.Diff<Run>(before, after, options)))
    throw new InvalidOperationException("Reflection parity failed.");

[GenerateInspection]
public sealed record Run(IReadOnlyList<Reading> Readings);
public sealed record Reading(int Channel, int Number, string Label, double Area);
```

別のコレクションだけキーを変更する場合は `builder.For<Run>().Member(x => x.Readings).Elements<Reading>().KeyBy(x => (x.Channel,x.Number))`。位置比較へ戻すには同じ Elements スコープの Positional()。どちらも元の比較契約の変更なので同じ InspectionOptions で左右を Inspect/Diff/Compare する。

## 動的設定の実行例 B: 辞書の比較Identityとキー・値書式の独立

単独の Program.cs。Map の key の比較は対応 BCL 辞書の Comparer に基づく。表示に使うキー名と等価性を混同しない。AsEntries の合成行は元の Path を共有するため、表示名や Path だけで合成行を区別しない。

```csharp
using System.Globalization;
using StructuralInspection;

var before = new Report(new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 7 });
var after = new Report(new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 8 });
var comparison = before.Compare(after);
var change = comparison.Changes.OfType<Change.Modified>().Single();
if (comparison.Changes.Count != 1 ||
    change.Before.Segment is not PathSegment.Key { Value: "A" } ||
    change.After.Segment is not PathSegment.Key { Value: "a" })
    throw new InvalidOperationException("Map key identity failed.");

var pb = ProjectionOptions.CreateBuilder();
pb.For<Report>().Member(x => x.Values).AsEntries();
var view = comparison.Project(pb.Build(), changesOnly: false);
var entry = view.After!.Children.Single().Children.Single();
var cells = entry.Children.ToArray();
var sb = PresentationOptions.CreateBuilder();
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

## 実装レビューのチェック

- 固定のルールを属性で宣言できないか最初に確認したか。Builderで属性の内容を二重管理していないか。Source Generatorを優先し、属性なしのReflectionを安易に選択していないか。

- 比較対象を隠したいだけなのに InspectionIgnore を使っていないか。変更なし判定に投影結果の行数を使用していないか。
- キーの安定性・一意性・非null、Comparer の等価性とハッシュの整合、宣言型の一致を確認したか。
- Reordered を追加/削除のパッチとして扱っていないか。表示位置と元位置・元Pathを混同していないか。
- 元の Scalar(null) とノード不在を区別したか。表示文字列を元の値や Identity として扱っていないか。
- 適切なカルチャと型付きFormatterを使い、衝突を通知しているか。設定変更時に再Inspect/Compareしていないか。
- 実パッケージでコンパイルし、用途に対応する期待差分、境界値、表示結果のアサーションをテストしたか。Native AOT 対象なら Reflection を使用せず生成経路で publish/run したか。
