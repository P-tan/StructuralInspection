# API利用契約（v3）

## 比較と結果

宣言型に基づく構造展開。入力は不変・非循環で Getter、Comparer、キーセレクターが安定し副作用がないこと。任意の実行時派生型や未知の比較ポリシーは推測しない。値の比較と表示は独立。

- `InspectionNode.Scalar` は Value / DeclaredType、`InspectionNode.Group` は Kind / KeyType / Children。InspectionArray<T> は読み取り専用・順序付き値等価、default は空。Count・インデクサ・foreach を使える。外部からの構築・変更は不可。
- PathSegment.Root / Member(Id) / Key(Value, KeyType) / Index(Position) は比較用の同一性。InspectionPath.Root は空。パスの通常列挙は root-first。Count / IsRoot / Parent / LastSegment / Append / Concat / StartsWith / RelativeTo / Create / LeafFirst を使用できる。Root segment を Append してはいけない。GetChildren / EnumerateNodes / EnumerateScalars / TryGetNode は元スナップショット用。GetChildren() は InspectionArray<InspectionNode>、EnumerateNodes() は IEnumerable<(InspectionPath Path, InspectionNode Node)>、EnumerateScalars() は IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)>。TryGetNode(InspectionPath path, out InspectionNode? result) は存在確認を返す。部分木を起点とした列挙・検索の Path は相対パス。null Scalar と欠損を区別する。
- Change.Added / Removed / Modified / Reordered はパターンマッチで処理。基底 Change に Kind / Before / After はない。Added.After / Added.AfterIndex、Removed.Before / Removed.BeforeIndex、Modified.Before / Modified.After / Modified.PolicyChanges、Reordered.BeforeOrder / AfterOrder を使う。Reordered は残存キーの相対順序の変化であってパッチ操作ではない。等価キーの実表記は左右で異なり得る。Change.Path は比較用アドレス。GroupKind の Object / Map / Set は順序に依存しない（OrderedDictionary の順序付き Map では相対順序も比較される）。
- 対応 BCL 辞書・集合の有効比較ポリシーは保持する。未知の辞書・集合のポリシーを仮定しない。シーケンスは宣言型の既定等価性、明示 Equality を使える。

## 設定

`InspectionOptions.CreateBuilder()` で比較の対象・展開・等価性・キーを設定し Build。For<T>() / Member(x=>x.Property) / Elements<T>()。Key は直接メンバー、KeyBy は型付き計算キー（タプル等）。キーは安定、非null、一意。Comparer の等価性・ハッシュは整合させる。メンバー設定 > 型設定 > メンバー属性 > 型属性 > 既定。要素キーはコレクションメンバーの Elements 設定 > 要素型設定 > InspectionKey > 位置。InspectionIgnore は元データから除外する。非表示だけなら ProjectionIgnore を選ぶ。設定済みBuilderを変更しても Build 済みの設定は変化しない。型・メンバーの選択式は直接の宣言メンバーに限る（ネスト・算術式は KeyBy の計算式とは区別）。同一スコープ・軸の矛盾は拒否される。

`ProjectionOptions.CreateBuilder()` は Ignore/Include、Order(int?)、Flatten(bool enabled=true,bool composeName=false,string separator=".")、AsList、AsEntries、OriginalShape、DisplayKey(DisplayKeyKind, memberId)、ResetDisplayKey。For<T>(), Member, At(元Path)。属性 ProjectionIgnore / ProjectionFlatten / ProjectionAsList / Display.Order も使用できる。Flatten は Object の直下の Object を展開、null は省略、空 Object は保持。表示用キーは元 Identity・元位置・投影位置・元メンバーID のいずれか。表示キーは照合に影響させない。AsList は KeyedSequence、AsEntries は Map にのみ適用する。AsEntries は合成 MapEntry / MapKey / 値を表示し、新規 Change を作らない。null 側は元の Scalar を保持する。DisplayKeyKind は Identity / SourceIndex / ProjectedIndex / Member。Member を指定する場合は元の直接 Scalar メンバーの比較用 ID（表示名ではない）を渡す。

ProjectedComparison.Before / After は nullable、Changes は元の Change と Visibility の全組。Hidden / PartiallyVisible / Visible を区別。ProjectedNode.Origin は片側の元ノード・元Path・元位置、Index は投影位置。Source は左右の元 Node/Path/Index、DirectChange、RelatedChange、IsBoundary を保持し、同じ投影内の対応する行は共有 Source で照合する。Source.Before / After は元ノード、BeforePath / AfterPath は実パス、BeforeIndex / AfterIndex は元位置。ProjectionVisibility は Visible / PartiallyVisible / Hidden。比較投影は既定で changesOnly: true。左右別の設定は comparison.Project(beforeOptions: ..., afterOptions: ...) を使う。子列は IEnumerable<ProjectedNode>。再列挙時の行参照や内部実体化方式を仮定しない。

`PresentationOptions.CreateBuilder()` は For<T>() / Member / At(元Path) の DisplayName / Label / Formatter、コレクションメンバーの Elements<T>() / Keys<T>() の Formatter。型付きスコープでは Formatter の型を固定する。型スコープの Formatter は同じ宣言型の値・キーに適用。元Pathの At(path) だけは Formatter<T> / KeyFormatter<T> / UseDefaultKeyFormatter を提供する。指定した宣言型が対象の元ノード・キーと一致する必要がある。該当ノードがない場合、誤った型設定が未検証になる。Projection と Presentation は元Path > メンバー > 型 > 属性 > 既定を軸別に適用。コレクションスコープは直下の元要素・キーに限定される。同一軸の競合は避ける。UseDefaults(false) は宣言的既定の無効化。個別の UseDefaultLabel / UseDefaultFormatter / UseDefaultKeyFormatter も使える。

Culture は数値・日時等、UICulture はリソースの選択。PresentationContext.ForCulture は両方を設定する。Display / DisplayFormat / PresentationFormatter / IPresentationFormatter<T> / PresentationResource / PresentationResourceKey を使用可能。PresentationFormatTarget は Value / Element / Key。既定の数値表示は精度を保持する。書式で同じ文字列になっても値や差分を変更しない。GetChangeDisplay の HasDisplayCollision を利用側で扱い、自動的に異なる書式へ変更しない。ProjectedNode.GetDisplayName(context,options) は string、GetDisplayValue / GetDisplayKey は string?、GetChangeDisplay は ScalarChangeDisplay?（Before / After / HasDisplayCollision）。非Scalar行では値やScalar差分表示が得られない場合がある。ProjectedNode.Value は存在しない。元の Scalar は row.Origin.Node をパターンマッチする。Change.GetChangeDisplay(context) は既定書式だけを使う。型別 Formatter が null を返す場合は既定書式を使用する。

## 診断と検証

SI001: 非対応の構造。宣言型、アクセス可能なメンバー、非対応コレクションを確認。明示 Atomic は型の等価性が用途に合う場合に限る。
SI002: 表示リソース型・キー設定を確認。SI003: 登録したリソース定義を確認。部分翻訳や外部アセンブリも考慮する。
SI005: Formatter の型・Target・アクセス可能性・IPresentationFormatter<T> の実装を確認。
診断メッセージの詳細に従い、警告抑制や暗黙の Reflection フォールバックで回避しない。

Generator の実際のコンパイル、既定・設定付き・Reflection（対象環境のみ）の意味論、直接 Diff と取得済み snapshot の Diff を検証する。空コレクション・null・NaN・キー重複・並べ替え・非表示差分・複合キー・カルチャ・表示衝突・Any の短絡を必要に応じてカバー。Native AOT は生成経路で実際に publish/run する。本体は ValueCollections に依存しない。Private NuGet の取得権限は利用者の環境に従い、秘密情報をコードやログに含めない。

## 実行例 A: 属性を持たない要素の複合キーと等価性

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

## 実行例 B: 辞書の比較Identityとキー・値書式の独立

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

- 比較対象を隠したいだけなのに InspectionIgnore を使っていないか。変更なし判定に投影結果の行数を使用していないか。
- キーの安定性・一意性・非null、Comparer の等価性とハッシュの整合、宣言型の一致を確認したか。
- Reordered を追加/削除のパッチとして扱っていないか。表示位置と元位置・元Pathを混同していないか。
- 元の Scalar(null) とノード不在を区別したか。表示文字列を元の値や Identity として扱っていないか。
- 適切なカルチャと型付きFormatterを使い、衝突を通知しているか。設定変更時に再Inspect/Compareしていないか。
- 実パッケージでコンパイルし、用途に対応する期待差分、境界値、表示結果のアサーションをテストしたか。Native AOT 対象なら Reflection を使用せず生成経路で publish/run したか。
