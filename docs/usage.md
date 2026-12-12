# StructuralInspection v4 利用ガイド

対象は[開発版 v4](../Directory.Build.props)（.NET 10 / .NET 11）です。[開発版のローカルビルドと導入](nuget.md#開発版-v4)、[安定版 v3.0.0 からの移行](v4-release-review.md#v300-からの移行) を参照してください。

| 目的 | 最初に読む箇所 |
|---|---|
| モデルの構造と差分を取得する | [モデルと比較](#1-モデルと比較) |
| 表示だけを変える | [投影](#3-投影と比較表示)、[書式](#4-表示とローカライズ)、[Markdown / HTML](#markdown-と-html-への出力) |
| カタログの構造を理解する | [定義のツリーと入力ごとの値](#定義のツリーから値をたどる) |
| 比較対象を選び、設定を再利用する | [項目の選択](#項目の選択と値取得)、[保存と復元](#保存した項目をモデル変更後も使う) |
| 計算値も比較する | [宣言した View](#計算項目の-view)、[実行時に決まる列](#実行時に列そのものが決まる場合) |
| 変更された列の設定を開く | [差分や投影行からの逆引き](#帳票の変更行から項目設定を開く) |

## 1. モデルと比較

[クイックスタート](../README.md#クイックスタート) のピークに、管理用の `InternalId` を加えます。**監査では管理番号の変更も記録し、画面では管理番号を隠す**例です。

次のコードをコンソールアプリの `Program.cs` に置きます。入力は不変で、循環参照を含まないものを使います。結果を使い終えるまで入力を変更しないでください。

<!-- Program.cs -->
```csharp
using StructuralInspection;

var oldMethod = new Method(1, [new Peak(1, 120), new Peak(2, 200)]);
var newMethod = new Method(2, [new Peak(1, 135), new Peak(3, 300)]);

InspectionNode snapshot = newMethod.Inspect();
Comparison comparison = oldMethod.CompareStructure(newMethod);
bool hasChanges = comparison.HasChanges;
IEnumerable<Change> changes = comparison.Changes;
Console.WriteLine(changes.Count());

[GenerateInspection]
public sealed record Method(
    [property: ProjectionIgnore] int InternalId,
    [property: ProjectionAsList] IReadOnlyList<Peak> Peaks);

public sealed record Peak(
    [property: InspectionKey, ProjectionIgnore] int Id,
    double Area);
```

出力は **4** です。ピークの変更・追加・削除が 1 件ずつあり、管理番号も 1 から 2 に変わっています。

| 要望 | 指定 | この例での効果 |
|---|---|---|
| 同じピークを追跡する | `InspectionKey` | 配列の位置が同じでも、ID 2 と ID 3 を別の行として扱う |
| 管理番号を画面に出さない | `ProjectionIgnore` | [投影](#3-投影と比較表示)で隠し、元の差分は 4 件のまま |
| 管理番号を監査の対象からも外す | `InternalId` の属性を `InspectionIgnore` に変更 | 元の差分が 3 件になる |

### 結果を再利用する

`Inspect()` は必要な値を順に読み取り、取得済みの値を保持します。`CompareStructure()` が返す `Comparison` には左右のツリー（`Before` と `After`）と差分が含まれます。`HasChanges` は最初の差分まで調べます。その後、同じ結果の `Changes` を列挙すると、確認済みの差分を再利用できます。取得済みのツリー同士で `before.CompareStructure(after)` を呼ぶ場合は両方のルートを渡します。

この例の生成経路では、共通インターフェースや partial 宣言は不要です。型は宣言型に従って検査されます。Getter・Comparer・キーセレクターは安定して動作し、副作用のないものを使ってください。生成できない型には自動で切り替わらないため、必要なら明示的に `ReflectionInspection.Inspect` / `CompareStructure` を使います。Reflection 経路は Native AOT とトリミングの保証対象外です。

### 順序比較と構造比較の使い分け

`before.CompareStructure(after)` は左右の構造と差分を保持する `Comparison` を返します。モデルに独自の `Compare(other)` があっても併用できます。標準の `IComparable<T>.CompareTo(other)` や `IComparer<T>.Compare(x, y)` は順序を表す整数を返します。

モデル自身にも `CompareStructure(other)` がある場合、C# は呼び出し可能なインスタンスメソッドを優先します。同名の拡張メソッドと競合する場合も含め、`InspectionComparison.CompareStructure(before.Inspect(), after.Inspect())` と明示できます。

### 元モデルの読み取り

InspectionNode は Scalar（Value / DeclaredType）または Group（Kind / KeyType / Children）。Segment は Root / Member（Id）/ Key（Value / KeyType）/ Index（Position）です。ルートからの InspectionPath は root-first の列挙で、Root は空パスです。表示名ではなく比較用の同一性を使用します。

```csharp
foreach (var (path, scalar) in snapshot.EnumerateScalars())
    Console.WriteLine($"{path.Count}: {scalar.Value}");

foreach (var change in comparison.Changes)
{
    switch (change)
    {
        case Change.Added a: Console.WriteLine(a.After); break;
        case Change.Removed r: Console.WriteLine(r.Before); break;
        case Change.Modified m: Console.WriteLine(m.After); break;
        case Change.Reordered r: Console.WriteLine(r.AfterOrder.Count); break;
    }
}
```

GetChildren は直下の子（Scalar は空）。EnumerateNodes / EnumerateScalars は任意部分木を起点とする深さ優先先行順。TryGetNode(path, out node) は起点からの相対パスを使います。存在する Scalar(null) と欠損を区別します。結果配列 InspectionArray<T> は読み取り専用で、default は空、等価性は順序・要素の既定等価性によります。外部構築は不要です。

Change.Reordered は残存キーの相対順序の変化であり、挿入・削除を移動に見立てたパッチではありません。Object / Map / Set の等価性は順序に依存しません。変更の Path は論理アドレス、左右の実際のパスは投影の Source から取得します。

### 差分集計

`comparison.Changes.Count(c => c.Path.StartsWith(prefix))` で、指定した部分木の根を含むイベント数が得られます。ルートは `InspectionPath.Root` です。追加・削除した部分木を展開してもイベントは各1件、並べ替えは対象コレクションの1件、比較ポリシーの変更は Modified の付随情報です。祖先と子の集計値を足すと重複します。

種類別には [パッケージで検証する集計例](../skills/structuralinspection/references/results.md#元の差分を種類別部分木別に数える) を参照してください。表示範囲を調べるには `view.Changes.Count(x => x.Visibility == ProjectionVisibility.PartiallyVisible)` のように投影後の元イベントを数えます。

## 2. 比較・投影・表示設定の分離

固定の契約はモデル上の属性（InspectionKey / InspectionIgnore / InspectionAtomic / InspectionStructural / InspectionId、ProjectionIgnore / ProjectionFlatten / ProjectionAsList、Display / DisplayFormat / PresentationFormatter / PresentationResource / PresentationResourceKey）を第一選択とします。モデルを編集できる場合は原則として属性ベースの Source Generator 経路を使用し、同じ契約を Builder に重複記述しません。以下の設定は、属性で表現できない条件、実行時の選択、画面別の上書き、変更できないモデルのために使用します。属性の適用条件と宣言的な実行例は [Agent Skill の機能別リファレンス](../skills/structuralinspection/SKILL.md) を参照してください。

| 設定型 | 対象 | 再利用 |
| --- | --- | --- |
| InspectionConfiguration | 比較対象、展開、等価性、Identity | Inspect / CompareStructure |
| ProjectionConfiguration | 除外、Flatten、順序、表示形状、表示キー取得元 | Project |
| PresentationConfiguration | 表示名、Formatter、属性由来書式の上書き | GetDisplayName / Value / Key / ChangeDisplay |

すべて CreateBuilder / Build で独立した不変設定を生成します。Builder は構築中のみ使用し、安定した純粋なコールバックを持つ設定を再利用します。

```csharp
var ib = InspectionConfiguration.CreateBuilder();
ib.For<Method>().Member(x => x.InternalId).Ignore();
ib.For<Peak>().Key(x => x.Id);
var inspection = ib.Build();

var pb = ProjectionConfiguration.CreateBuilder();
pb.For<Method>().Member(x => x.Peaks).AsList();
pb.For<Peak>().Member(x => x.Id).Include();
var projection = pb.Build();

var sb = PresentationConfiguration.CreateBuilder();
sb.For<double>().Formatter((v, c) => v.ToString("F3", c));
sb.For<Peak>().Member(x => x.Area).DisplayName("面積");
var presentation = sb.Build();

var comparison = oldMethod.CompareStructure(newMethod, inspection);
var view = comparison.Project(projection);
var context = PresentationContext.ForCulture(
    System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));

foreach (var row in view.After!.Children)
    Console.WriteLine(row.GetDisplayName(context, presentation));
```

InspectionIgnore または InspectionConfiguration.Ignore により取得されなかったデータは、後段で再表示できません。ProjectionIgnore は比較対象を維持するので、後段で Include できます。表示順や表示ラベルは比較用 ID を変更しません。

InspectionConfiguration はメンバー規則 > 宣言型規則 > メンバー属性 > 型属性 > 既定値。Identity はコレクションメンバーの Elements<T> > 要素型の設定 > InspectionKey > 位置。Key は直接のメンバー指定、KeyBy は任意の安定した計算済みキーを指定します。キーの非null・一意性、Comparer の整合性が必要です。

## 3. 投影と比較表示

```csharp
var changed = comparison.Project(projection); // 変更のみ
var full = comparison.Project(projection, changesOnly: false);
var single = comparison.After.Project(projection);
var asymmetric = comparison.Project(beforeOptions: null, afterOptions: projection);
```

単一投影は ProjectedNode?、比較投影は ProjectedComparison を返します。ルート除外の場合は該当側が null になります。変更のみの表示でも追加・削除された部分木全体を保持します。

ProjectedNode.Children は IEnumerable<ProjectedNode> です。内部の格納・評価方式や再列挙時の行インスタンスを契約にしません。Origin（Node / Path / Index）は元の片側情報、Index は投影位置、Source は元の左右情報（Before / After / BeforePath / AfterPath / BeforeIndex / AfterIndex / DirectChange / RelatedChange / IsBoundary）です。同じ投影結果内では照合した左右の Source を共有します。

- ProjectionFlatten: Object の子を親 Object へ昇格。ComposeName=true で表示名を連結、Separator で区切り指定。null は出力せず、空 Object は保持。
- ProjectionAsList / AsList(): キー付きシーケンスの表示キーを投影位置へ変更。
- AsEntries(): Map を合成 MapEntry / MapKey と値の行へ展開する。合成行に新たな Change は付与しない。
- Order(int?) は表示順を設定し、null は既定順への解除。属性の静的順序は Display.Order。
- DisplayKey(DisplayKeyKind.Member, memberId) は元の直接 Scalar メンバーの比較用 ID を指定する。非表示メンバーも元スナップショットに存在すれば利用可能。Identity / SourceIndex / ProjectedIndex も指定可能。

ProjectionConfiguration は元 Path > 宣言メンバー > 宣言型 > 属性 > 既定値を軸別に解決します。同一軸の矛盾する設定は拒否します。UseDefaults(false) で属性由来の投影設定を無効化します。

ProjectedComparison.Changes には元の全 Change と Visibility（Visible / PartiallyVisible / Hidden）を保持します。非表示と欠損を混同しないでください。再投影しても元 Change は変更されません。

### 投影行の走査と左右比較

`node.EnumerateRows()` は起点を深度0とした深さ優先先行順の (Node, Depth) を返す。単一投影の除外されたルートはnullなので呼び出し前に確認する。

```csharp
foreach (var row in full.EnumerateRows(ComparisonRowOrder.Before))
    Console.WriteLine($"{row.BeforeDepth} / {row.AfterDepth}");
```

`ProjectedComparison.EnumerateRows()` の既定はAfter優先。優先側順序を保存し、非優先側のみの行は非優先側の次の対応行の直前（なければ末尾）に配置する。行のBefore/Afterと各Depthは独立してnullable。合成MapEntry/MapKeyと元Nodeは別々に照合する。片側の行なしは元データ欠損とは限らない。元情報はSourceで確認する。比較行は平坦な一覧であって共通ツリーではない。書式化・再比較なし。先頭から左右の行が対応する間は順に返す。対応がずれたときに残りの行を照合するための索引を構築する。

## 4. 表示とローカライズ

PresentationContext は Culture（数値・日時など）と UICulture（リソース）を分離します。PresentationContext.Current は呼び出し時のカルチャを取得し、ForCulture は両方に同じカルチャを指定します。

```csharp
foreach (var row in full.After!.Children)
{
    Console.WriteLine(row.GetDisplayName(context, presentation));
    Console.WriteLine(row.GetDisplayValue(context, presentation));
    Console.WriteLine(row.GetDisplayKey(context, presentation));
    if (row.GetChangeDisplay(context, presentation) is { HasDisplayCollision: true })
        Console.WriteLine("異なる比較結果が同じ表示文字列になりました。");
}
```

PresentationFormatter / IPresentationFormatter<T>、PresentationResource / PresentationResourceKey、Display / DisplayFormat の宣言的設定を使用できます。PresentationFormatTarget は Value / Element / Key。既定数値表示は精度を保持します。動的設定の Formatter が null を返した場合は既定の書式へフォールバックします。UseDefaults(false) と軸別 UseDefaultLabel / UseDefaultFormatter / UseDefaultKeyFormatter で宣言的設定を無効化できます。

型・メンバースコープの Formatter は宣言型に固定され、型スコープの Formatter は同じ宣言型の値とキーに適用されます。元Pathの At(path) だけは Formatter<T> / KeyFormatter<T> と UseDefaultKeyFormatter を提供します。コレクションメンバーの Elements<T>() / Keys<T>() は元のコレクション直下のみ。型は実際の宣言型で一致させ、誤りは該当ノードの評価時に検出します（空・未使用の設定は検証されません）。At(path) は元パスの指定です。左右別設定・実パスが必要な場合は CompareStructure / Project を利用します。Change.GetChangeDisplay(context) 単体は既定書式のみを使用します。

### Flattenの区切りの多言語化

固定区切りは従来の `Flatten(composeName: true, separator: "/")` / `ProjectionFlattenAttribute.Separator`。カルチャ依存の名前合成は `FlattenWithName(culture => resources.GetString("Join", culture))`、宣言型では `[ProjectionFlatten(ComposeName = true, SeparatorResourceKey = "Join", SeparatorResourceType = typeof(MyResources))]` を利用します。属性のリソース型省略時は既存PresentationResourceの既定型を使用します。UICultureは表示時に解決され、同じ投影結果を複数言語で再利用できます。null結果のフォールバックは動的指定ではピリオド、属性ではSeparator。空文字は有効です。

### Markdown と HTML への出力

`comparison.RenderMarkdown()` は変更のある部分を左右の列に表示します。全項目や左右別の規則を使いたい場合は先に投影し、同じ結果を複数の形式で使えます。

```csharp
var view = comparison.Project(changesOnly: false);
var context = PresentationContext.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));
var report = new RenderConfiguration
{
    Layout = new RenderLayout.Grouped { Depth = 1 },
    ValueLayout = new ComparisonValueLayout.Inline(),
    ChangedSubtrees = new SubtreeExpansion.DepthLimited(2)
};
string markdown = view.RenderMarkdown(context, report);
string html = view.RenderHtml(context, report);
view.WriteMarkdown(Console.Out, context, report);
```

単一の `InspectionNode` と `ProjectedNode` では既定で階層リストを出力します。`RenderLayout.Flat` で一覧表、`Tree` で階層表示、`Grouped` でグループ別の表を選べます。HTML はページに組み込む断片です。文字列の改行は LF、`WriteMarkdown` と `WriteHtml` は渡した TextWriter の改行を使い、呼び出し元が Flush・Dispose を行います。

`Presentation` は共通の項目名・値書式、`BeforePresentation` と `AfterPresentation` は側ごとの置き換えです。列名や注記を変更するには `Labels = c => RenderLabelSet.FromCulture(c) with { Item = "測定項目" }`、パス区切りには `PathFormat = _ => new() { Separator = " > " }` を指定します。件数や数値は Culture、表示文言は UICulture を使います。[Renderer の詳細](v3.1-rendering-contract.md)

## 5. Field Catalog と論理比較

モデル全体を比較する場合はカタログを用意する必要はありません。比較対象を利用者が選ぶ場合や、実行時に計算項目を定義する場合はカタログを使います。[三つの構造定義の使い分け](logical-structure.md) も参照してください。

### 再帰する型のどこまでを比較するか

部品が子部品の一覧を持つとき、目的によって入口が変わります。

| 目的 | 選ぶ操作 | 結果 |
|---|---|---|
| 組み立て全体の変更を検出する | モデルの `CompareStructure` | 有限の木を比較。同じ部品を二つの親が参照していても、それぞれの経路で変更を検出 |
| 画面で子部品の重さを選ぶ | 自動カタログで直下をたどり、選んだ項目を `Prepare` | 孫の重さは対象外 |
| 直下の部品の構成と値を比べる | 下の例の `Define` と `Prepare` | 子の ID で照合。孫だけの変更は対象外 |
| 孫の差分を記録し、画面では子まで見せる | 全体を比較してから投影や表示の深さを設定 | 元の変更は残る |

部品表が何段あるかは、入力を読むまで分かりません。部品の型が再び子部品に現れるとき、**項目の定義には終端がなくても、実際の部品表は有限**です。生成と Reflection のどちらでも、`catalog.IsRecursive` で定義の再帰を判定できます。入力データに循環があるかは判定しません。

[部品表の実行例](../examples/FieldTree/Program.cs)では、最上位の `Weight` と `Children` が深さ 1、子部品 1 件を表すグループが深さ 2、その重さが深さ 3 です。

```csharp
var parts = Part.CreateFieldCatalog();
var preview = parts.GetDescendants(maxDepth: 3);
var children = parts.GetChildren().Single(f => f.Kind == FieldKind.Repeated);
var child = parts.GetChildren(children.Reference).Single();
var weight = parts.GetChildren(child.Reference).Single(f => f.Kind == FieldKind.Scalar);
var weights = parts.Prepare(new FieldSelection(weight.Reference, ElementSelector.All(children.Reference)));
```

`maxDepth` は候補を表示する範囲です。比較する項目は `Prepare` で選びます。孫を選ぶには、子のグループからさらに `GetChildren` でたどり、外側から二つの要素指定を渡します。再帰する経路は生成される静的プロパティだけではたどれません。各階層で同じ明示 ID を繰り返すと重複するので、自動 ID を使います。

一方、最初から直下の部品だけを対象にして、独自の項目 ID とキーを使いたい場合は、次のように定義できます。

```csharp
var catalog = FieldCatalog<Node>.Define(new("parts"), fields =>
    fields.Repeat(new("children"), node => node.Children, child => child.Id,
        row => row.Field(new("value"), child => child.Value)));
var children = new FieldReference(catalog.Id, new("children"));
var value = new FieldReference(catalog.Id, new("value"));
var view = catalog.Prepare(new FieldSelection(value, ElementSelector.All(children)));
var changes = view.CompareStructure(before, after).Changes;
```

モデルの直接展開では、同一経路で祖先に戻る循環や、構造の深さが 256 段を超える入力は扱えません。コレクションも 1 段です。違反した経路を評価すると `InvalidOperationException` が発生します。`HasChanges` は最初の差分で止まるので入力全体の検証には使えません。[生成と Reflection の実行例](../tests/StructuralInspection.Tests/RecursiveStructureTests.cs) を参照してください。

### 定義のツリーから値をたどる

「ピークの面積」はカタログに一度だけ定義します。ピークが 2 件ある測定では、その定義に対応する値が 2 か所に現れます。

**1. 入力を開く前に、選択画面に項目を表示します。** 以下の断片は[型付きの選択例](#ツリーから比較する項目を選ぶ)の `Document` を使います。

```text
Document（仮想ルート）
└─ Peaks                 Repeated  ピークの繰り返し
   └─ ピーク 1 件の定義   Group     要素の中身
      ├─ Area            Scalar    面積
      └─ Id              Scalar    ピーク ID
```

`catalog.GetChildren()` で最上位の項目を表示します。利用者が項目を開いたら、その項目の `Reference` を渡して直下の項目だけを取得します。この例では最上位に `Peaks` が一つあり、その直下にはピーク 1 件を表す `Group` があります。

```csharp
var catalog = Document.CreateFieldCatalog();
var peaks = catalog.GetChildren().Single();                 // Peaks
var element = catalog.GetChildren(peaks.Reference).Single(); // 要素の Group
var members = catalog.GetChildren(element.Reference);       // Area と Id
```

選択画面で `Area` を開くと、親はピーク 1 件の定義です。親の定義は `GetParent`、そこから最上位までの経路は `GetAncestors` で取得します。選んだ項目自身を含まないため、パンくずを表示するには祖先を逆順に並べ、その末尾に選んだ項目を足します。

```csharp
var selected = members.Single(f => f.Reference == Document.Fields.Peaks.Area.Reference);
var parent = catalog.GetParent(selected.Reference); // ピーク 1 件の定義
var trail = catalog.GetAncestors(selected.Reference).Reverse().Append(selected);
Console.WriteLine(string.Join(" / ", trail.Select(f => f.GetDisplayName(PresentationContext.Current))));
```

`catalog.GetDescendants(peaks.Reference)` は `Peaks` の下だけを、要素のグループ、面積、ID の順に返します。`Peaks` 自身は含みません。開始位置を省いた `catalog.GetDescendants()` は最上位から親先行の深さ優先順で遅延列挙します。仮想ルートの `Document` 自体は含まず、最上位の親は `null`、祖先は空です。単一値の子と子孫は空です。4 操作ともカタログにない参照を渡すと呼び出し時に `ArgumentException` が発生します。

数値のリストでは要素自体が `Scalar`、辞書ではキーと値が繰り返しの直下に並びます。明示 ID は親の名前を含まないこともあるので、親の参照だけが必要なら `field.Parent` を使います。

**2. 読みたい項目を指定してから、入力を展開します。**

画面で `Area` を選んだとします。次の例の 1 行目では、画面での選択を再現するために型付きの参照を使います。実際の画面では選択した行の `FieldDefinition` をそのまま `area` として使えます。

選んだ葉の参照と、どのピークを対象にするかを `FieldSelection` に渡します。全件を選ぶ場合は `ElementSelector.All` に繰り返しの `Peaks` を指定します。要素の `Group` に対する指定は不要です。

```csharp
var area = members.Single(f => f.Reference == Document.Fields.Peaks.Area.Reference);
var target = new FieldSelection(area.Reference, ElementSelector.All(peaks.Reference));
var allAreas = catalog.Prepare(target); // 入力を開く前に定義と照合

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var tree = allAreas.Inspect(before);
```

```text
Document
└─ Peaks
   ├─ キー 1
   │  └─ Area = 120
   └─ キー 2
      └─ Area = 200
```

`Area` は同じ `FieldReference` を持つ一つの定義です。この例の実際の値はキーを含む別々の `InspectionPath` で区別します。`Id` は照合に使いますが、選択した葉は `Area` だけです。

**3. 同じツリーを表で表示できます。** ここでは 1 ピークを 1 行と決め、キーと面積を並べます。

| ピーク ID（キー） | 面積 |
|---|---:|
| 1 | 120 |
| 2 | 200 |

この表はアプリでの表示例です。[実行例](../examples/FieldTree/Program.cs) は `tree.EnumerateScalars()` で面積と親のキーを取り出します。

`tree.Project()` で投影結果が得られたとき、`ProjectedNode` の `EnumerateRows()` は投影したツリーの各項目を 1 行ずつ返します。1 ピークが複数行になることもあります。繰り返しが入れ子なら、測定ごとに表を分けるか、測定とピークの組を 1 行にするかも表示側で決めます。

**4. 同じ選択で次の測定と比較します。** 値だけが必要なら `allAreas.Read(before)`、変更を確認するなら `CompareStructure` を使います。

```csharp
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var comparison = allAreas.CompareStructure(before, after);
foreach (var change in comparison.Changes)
    Console.WriteLine(change.GetType().Name);
```

ID 1 の面積の変更、ID 2 の削除、ID 3 の追加が各 1 件です。`dotnet run --project examples/FieldTree` で定義のツリー、面積の表、差分の種類を順に確認できます。

#### 型付きの指定と実行時の定義の使い分け

| 目的 | 使うもの | 決まる時点 |
|---|---|---|
| 開発時に面積を指定して、値型やキーの型をコンパイラーに確認させる | `Document.Fields.Peaks.ByKey(7).Area` | `TypedFields = true` を指定してビルドしたときに、モデルに沿ったプロパティを生成 |
| 実行時の選択画面に利用可能な項目を表示する | `catalog.GetChildren()` と `catalog.GetChildren(parent.Reference)` | 除外設定や追加 View を適用したカタログを構築したときに確定 |
| 有限の定義をすべて書き出す | `catalog.GetDescendants()` | 列挙したときに全経路をたどる |
| 再帰する定義を含め、指定した深さまで書き出す | `catalog.GetDescendants(maxDepth: 3)` | 列挙したときに最上位から 3 段だけたどる |

`Document.CreateFieldCatalog()` は `FieldCatalog<Document>` を返します。生成した `Document.Fields` は型付きの指定を作る入口で、実行時のカタログ設定には依存しません。グループにアクセスするだけで配下のグループをすべて初期化することはありません。生成した指定でも、実効設定で除外した項目を `Prepare` に渡すと拒否されます。

属性だけを使う場合、生成した型の既定のカタログ定義と索引は初回に構築し、次回から共有します。`CreateFieldCatalog()` が返すカタログ自体は呼び出しごとに別です。差分や投影行を逆引きするときは、選択を準備したカタログを手元に残してください。入力の値や計算結果をカタログが記憶することはありません。明示的な設定を渡す場合や、追加項目を合成する場合は、完成したカタログをアプリで使い回せます。

同じ項目設定をアプリ全体で使うなら、利用側で一つのインスタンスを保持できます。次はクラスのフィールドとして定義する例です。

```csharp
private static readonly FieldCatalog<Document> Catalog = Document.CreateFieldCatalog();
private static readonly PreparedFieldSelection<Document> Areas =
    Catalog.Prepare(Document.Fields.Peaks.All().Area);
```

`Areas.CompareStructure(before, after)` の変更を `Catalog.TryGetField(change, out var field)` に渡せます。リクエストごとの入力や条件を変える場合、共有する定義や Getter にその値を閉じ込めず、入力に含めてください。

#### 大きなカタログで項目を探す

同じ型の項目が左と右にある場合、定義の内部表現を共有しても左右の `FieldReference` は別です。項目の同一性は `Reference` で判定してください。大きなカタログでは定義を必要なときに作るため、同じ項目でも毎回同じオブジェクトを返す保証はありません。

`catalog.GetDescendants(peaks.Reference, maxDepth: 1)` は直下だけを返し、`catalog.GetChildren(peaks.Reference)` と同じ範囲になります。開始位置を省くと最上位が深さ 1 です。`maxDepth: 0` は空、負数は `ArgumentOutOfRangeException` です。

`IsRecursive` はカタログ全体の判定です。開始位置から再帰に到達する場合、深さを省略するか `null` を渡すと呼び出し時に `InvalidOperationException` が発生します。[部品表と測定が並ぶ例](../examples/FieldTree/Program.cs)では、部品表が再帰していても測定の項目だけなら `report.GetDescendants(measurements)` で全件を取得できます。

定義数が `int.MaxValue` を超えても構築できます。全件のカウントや配列化は大規模な定義に向きません。既知の ID は `TryGetField` で検索し、保存済みの選択は `Restore` で直接復元します。定義は入力の深さの上限を超えてもたどれますが、実行できない深さの選択は `Prepare` と `Restore` で拒否されます。

<a id="コードで比較する列を指定する"></a>

### ツリーから比較する項目を選ぶ

コードで列を決める場合は、型付きの `var peaks = Document.Fields.Peaks;` を使えます。繰り返しを通るたびに、どの要素を対象にするかを指定します。上の画面で選んだ「全ピークの面積」は `peaks.All().Area` と書けます。

| 式 | 用途 | 上の入力で `Read` した値 |
|---|---|---|
| `peaks.Area` | 面積の定義。条件・書式・比較規則の指定に使う | 要素が未指定のため `Prepare` に渡すとコンパイルエラー |
| `peaks.All().Area` | 全ピークの面積 | 120、200 |
| `peaks.ByKey(1).Area` | ID 1 のピークの面積 | 120 |
| `peaks.Where(peaks.Area, x => x > 150).Area` | 面積が 150 を超えるピークの面積 | 200 |

次のコードは独立した `Program.cs` です。ルートを `partial` にし、`TypedFields = true` を指定すると、C# のメンバー名で選べます。

<!-- Program.cs -->
```csharp
using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);

var catalog = Document.CreateFieldCatalog();
var peaks = Document.Fields.Peaks;
var selected = catalog.Prepare(peaks.ByKey(1).Area);
var comparison = selected.CompareStructure(before, after);
Console.WriteLine(comparison.Changes.Single().GetType().Name); // Modified
Console.WriteLine(comparison.RenderMarkdown());

[GenerateInspection, GenerateFieldCatalog("document", TypedFields = true)]
public sealed partial record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

ID 1 の面積の変更 120 → 135 だけが残ります。`catalog.Prepare(peaks.All().Area)` に変えると ID 2 の削除と ID 3 の追加も対象です。キーを宣言していないリストの先頭なら `peaks.ByIndex(0).Area` を選びます。

- 要素を決める前の `peaks.Area` は `FieldColumn` です。`peaks.Area.Format((value, c) => value.ToString("F2", c.Culture))` で書式を作り、`catalog.CreatePresentation(...)` に渡せます。`peaks.Area.WithComparer(catalog, comparer)` は面積の比較規則を指定したカタログを返します。
- `Document.Fields` はモデルの宣言に沿って生成されます。`catalog.GetChildren()` は設定を適用した最上位の項目を返します。`Prepare` は選択をこの定義と照合し、選択した項目・要素の指定・値の型を確認します。準備した選択は `Read`・`Inspect`・`CompareStructure` で再利用できます。
- 型付きでたどれるのはオブジェクトと、オブジェクトを要素とする `IReadOnlyList<T>` などのリストです。辞書、実行時に追加した項目、Reflection 経路などでは識別子を使います。既存の `Fields` やリスト要素の `Reference` などと生成名が衝突するときは、メンバー名を変更するか `TypedFields` を省略します。
- 同じ型が左右に現れる場合、一覧を含まない通常のグループは[型定義を共有](node-sharing.md)します。経路と ID は左右で区別できます。一覧を含む場合は条件の取り違えを防ぐため経路ごとに型を生成します。生成するグループと一覧の型の展開が 4,096 回、またはモデルの深さが 128 を超える場合は、診断 `SI001` を返します。画面で選ぶ場合は `TypedFields` を省略し、`GetChildren` で取得した項目の `Reference` を使えます。型付きで選ぶ場合は、カタログを分けるか、必要な項目だけを持つ View を用意してください。

### 同じ名前の項目が別の親にある場合

例えば `Method` に同じ型の `Pump` と `Detector` があり、どちらにも `Name` があるとします。通常のグループでは親のプロパティをたどるだけで項目が決まります。

```csharp
var method = Method.CreateFieldCatalog();
var names = method.Prepare(Method.Fields.Pump.Name, Method.Fields.Detector.Name);
```

繰り返しを通らない葉は `ScalarField<TValue>` で、`Prepare` に渡すと `FieldSelection` に変換されます。自動 ID はそれぞれ `auto:m:Pump/m:Name` と `auto:m:Detector/m:Name` です。明示 ID は同じカタログ内で重複しないようにします。

### 実行時に決めた項目を選ぶ

先ほどの ID 1 の面積を、画面で選んだ識別子から指定することもできます。`FieldSelection` が選ぶ対象は単一値の定義です。親グループは `Inspect` や `CompareStructure` でその葉に至る経路として残ります。

```csharp
var byId = new FieldSelection(
    peaks.Area.Reference,
    ElementSelector.ByKey(peaks.Reference, 1));
var same = catalog.Prepare(byId);
```

この `byId` と `peaks.ByKey(1).Area` はどちらも ID 1 の面積を指定します。生成されたプロパティをたどると、参照に加えて期待する値の型を `Prepare` に伝えます。要素の選び方だけを画面で決める場合も、`FieldSelection.From(peaks.Area, [selector])` に画面で組み立てた `ElementSelector` を渡すと、値の型を検証できます。

入力に ID 1 があるかは、実際にその入力の値を調べる段階で分かります。例えば `same.Read(before).Single()` は `FieldValue.Present` として 120 を返し、ID 1 が存在しなければ `FieldValue.Missing` を返します。

### 繰り返しが入れ子の場合

測定の一覧 `Documents` の中に `Peaks` があるとします。外側の測定は位置、内側のピークは ID で選べます。`Series` に `TypedFields = true` を指定した場合は次のように書けます。

```csharp
var documents = Series.Fields.Documents;
FieldSelection one = documents.ByIndex(1).Peaks.ByKey(1).Area; // 2 番目の測定の ID 1
FieldSelection each = documents.All().Peaks.ByKey(1).Area;     // 各測定の ID 1
FieldSelection all = documents.All().Peaks.All().Area;         // 全測定の全ピーク
```

外側の `All()` は測定だけに適用されます。内側のピークもすべて選ぶ場合は、`Peaks` の後でも `All()` を呼びます。

識別子から `one` と同じ対象を選ぶには、外側から順に要素を指定します。[実行例の Series](../examples/FieldTree/Program.cs) では、`documents`、`peaks`、`area` に明示 ID を付けています。

```csharp
var series = Series.CreateFieldCatalog();
FieldReference Field(string id) => new(series.Id, new FieldId(id));
var secondMeasurement = series.Prepare(new FieldSelection(
    Field("area"),
    ElementSelector.ByIndex(Field("documents"), 1),
    ElementSelector.ByKey(Field("peaks"), 1)));
```

`ElementSelector` は、経路上の **どの繰り返しにどの要素指定を適用するか** を表します。外側の `1` は 0 始まりの位置、内側の `1` はキーです。通常のグループは親子関係で経路が決まるため指定は不要です。外側だけ `ElementSelector.All(Field("documents"))` に変えると、各測定で ID 1 の面積を探せます。

### カタログ識別子

`var area = new FieldReference(new CatalogId("method"), new FieldId("area"));` は所属と項目を組み合わせます。大文字小文字と Unicode 表現を保持して比較します。構築時は各 ID の null、空、空白だけの値を拒否します。カタログ上の存在確認は別の操作です。

以下はこの節で使う独立した例です。`[GenerateFieldCatalog]` を指定する型は `partial` にします。入力を作る前に項目の定義を取得できます。

<!-- Program.cs -->
```csharp
using StructuralInspection;

var catalog = Method.CreateFieldCatalog();
var area = new FieldReference(catalog.Id, new FieldId("area"));
if (catalog.TryGetField(area, out var field))
    Console.WriteLine(field.GetDisplayName(PresentationContext.Current));

[GenerateFieldCatalog("method")]
public sealed partial record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: FieldId("area")] double Area);
```

`catalog.GetDescendants()` で親から順にたどれます。この例では繰り返し `auto:m:Peaks`、要素グループ `auto:m:Peaks/e`、単一値 `area` の順になります。親の参照は `Parent`、親の定義は `GetParent` で取得します。存在しない ID や別カタログの参照には `TryGetField` が false を返します。

`FieldId` を省略した場合は `auto:m:Peaks/e/m:Area` になります。改名時に比較用 ID も保つには `InspectionId` を指定します。親の移動時は旧 ID を `FieldId` に明記して個別に固定できます。子の自動 ID は元の比較用 ID 列から生成されるため、移動する子も個別に確認してください。同じ明示 ID を含む型を複数箇所で再利用すると重複エラーになります。

明示的な Reflection では `ReflectionInspection.CreateFieldCatalog<Method>(new CatalogId("method"))` を使います。どちらの入口も任意の `InspectionConfiguration` を受け取り、実効設定の対象だけを列挙します。[再帰する定義](#再帰する型のどこまでを比較するか)に到達する範囲を列挙するときは、深さを指定します。値によって構造が変わる Flags の展開も静的なカタログでは扱えません。フラグ全体を一つの値として比較する場合はメンバーに `[InspectionAtomic]` を指定します。

### 項目の選択と値取得

上の例でピークを元の位置で選ぶには、次の処理を `Method` の宣言より前に置きます。

```csharp
var peaks = new FieldReference(catalog.Id, new FieldId("auto:m:Peaks"));
if (catalog.TryGetField(peaks, out var list) && list.Repetition is { } repeat)
    Console.WriteLine($"{repeat.Kind} / {repeat.ElementType.Name} / {repeat.KeyType?.Name}");
var selection = catalog.Prepare(new FieldSelection(area, ElementSelector.ByIndex(peaks, 0)));
var before = new Method([new Peak(10)]);
var after = new Method([new Peak(20)]);
var values = selection.Read(after);
if (values.Single() is FieldValue.Present present)
    Console.WriteLine(present.Scalar.Value);
var changed = selection.CompareStructure(before, after);
Console.WriteLine(changed.RenderMarkdown());
```

選択画面では、入力データを開く前に `FieldDefinition.Repetition` を調べられます。通常項目では null です。上の例では `Kind` が `Sequence`、`ElementType` が `Peak`、`KeyType` が null なので、位置で指定できます。設定でキーを指定すると、その型が反映されます。

| Kind | ElementType | KeyType | 個別指定 |
|---|---|---|---|
| Sequence | 要素型 | null | ByIndex |
| KeyedSequence | 要素型 | キーの宣言型 | ByKey |
| Map | 値の型 | 辞書のキー型 | ByKey |
| Set | 要素型 | 要素型 | ByKey |

`Prepare` は同じカタログの単一値を 1 件以上受け取ります。項目、繰り返しの範囲と順序、キー型、重複を確認し、不正な指定は例外で返します。入力を読む前に確認できるため、同じ `PreparedFieldSelection<TSource>` を複数の入力に使えます。

- `All(scope)` は全要素を選びます。空のコレクションでは結果も空です。`ByIndex(scope, index)` はキーのない列の 0 始まりの位置を指定します。
- `ByKey(scope, key)` はキー付きの列、辞書、集合で宣言された型のキーを指定します。照合には入力側の比較規則を使います。異なる指定が同じ項目の同じ値ノードを指した場合は、遅延評価中に重複を検出します。
- 入れ子では各 `ElementSelector` を外側から順に渡します。辞書ではキー定義が `/k`、値の定義が `/e` です。キーの定義だけを選ぶと、値を比較せずキーの増減を取得できます。

準備した選択は目的に応じて使い分けます。

| 操作 | 使いどころ |
|---|---|
| `selection.Read(after)` | 個別の値や欠損理由を取り出す |
| `selection.Inspect(after)` | 選んだ項目を単一のツリーに展開し、投影・出力する |
| `selection.CompareStructure(before, after)` | 変更を検出し、同じ結果の `Before` / `After` と差分を再利用する |

| 例 | Read の結果 |
|---|---|
| 対象項目まで到達 | `FieldValue.Present`。値自体が null の場合を含みます |
| 指定した位置やキーが存在しない | `FieldValue.Missing`。Path はコレクションまでです |
| コレクションや途中のオブジェクトが null | `FieldValue.NullAncestor`。Path は null の箇所までです |

どの結果も元の `Selection` と到達した `Path` を持ちます。未知の項目は `Prepare` 時のエラーです。`Read` の戻り値を再列挙すると、入力の Getter とキー索引を共有します。`Read`、`Inspect`、`CompareStructure` を別々に呼ぶと、それぞれ新しく評価します。論理比較は指定した値だけを比較し、照合に必要なキーを読み取ります。表示の絞り込みには比較後の `Project` を使います。

ID が分かっている場合は `ByKey` を使います。[Reflection の実行例](../skills/structuralinspection/references/reflection.md#ピークの-id-を指定して面積を比較する)では、並び替えの前後で同じ ID のピークを選びます。面積だけの比較では変更 1 件、モデル全体の比較では並び替えを含めて 2 件です。

### 表示文字列や元の値で要素を絞り込む

画面に表示した値を検索するときは `WhereDisplayValue` に画面と同じ `PresentationContext` を渡します。表示を上書きしている場合は同じ `PresentationConfiguration` も渡します。判定する項目と、結果として取り出す項目は別々に指定できます。

<!-- Program.cs -->
```csharp
using System.Globalization;
using StructuralInspection;

var catalog = Report.CreateFieldCatalog();
var rows = Report.Fields.Rows;
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
var display = PresentationConfiguration.CreateBuilder();
display.For<Row>().Member(x => x.Name).Formatter((code, _) =>
    code == "P" ? "ポンプ" : "バルブ");
var filter = rows.WhereDisplayValue(rows.Name, context,
    text => text.Contains("ポンプ", StringComparison.Ordinal), display.Build());
var selected = catalog.Prepare(filter.Amount);
var before = new Report([new Row(1, "P", 100m)]);
var after = new Report([new Row(1, "V", 120m)]);
var change = selected.CompareStructure(before, after).Changes.Single(); // Modified
var codeFilter = rows.Where(rows.Name, code => code == "P");

[GenerateFieldCatalog("report", TypedFields = true)]
public sealed partial record Report(IReadOnlyList<Row> Rows);
public sealed record Row([property: InspectionKey] int Id, string Name, decimal Amount);
```

上の例では `selected.Read(after)` は空です。比較では変更前の名前が一致するため、同じ ID の金額を両側で比較し、100 から 120 への変更を検出します。両側で一致しなかった行の金額は読みません。比較の一致判定には元の値と比較規則を使います。

`Where<TValue>` の関数に渡るのは指定した項目の宣言型の値です。例の `code` は string です。`WhereDisplayValue` の関数に渡るのは翻訳・書式化した項目の表示値です。項目の見出しや HTML のタグは含みません。任意の文字列を自動翻訳する機能はありません。同じ判定を複数の項目に使うときは、`filter` を使い回します。遅延評価のため、判定には結果が安定した関数を使います。関数は保存できません。

### 選択した金額の差分を集計して出力する

上の例で `var change = ...` の行を次の処理に置き換えます。行の照合には元の ID を使います。変更後の名前は「バルブ」ですが、変更前に「ポンプ」と一致するため、金額の変更 100 → 120 を 1 件として数えます。

```csharp
var comparison = selected.CompareStructure(before, after);
int modified = comparison.Changes.OfType<Change.Modified>().Count();
var view = comparison.Project();
int hidden = view.Changes.Count(c => c.Visibility == ProjectionVisibility.Hidden);
string markdown = view.RenderMarkdown(context);
string html = view.RenderHtml(context);
```

非表示にした項目の変更は集計に残ります。集計からも外す項目は `Prepare` の選択から外します。同じ比較結果を使えば、集計後に 2 形式で出力しても入力の Getter と検索条件を再実行しません。[リビジョンを集計に含めて表示から隠す実行例](../skills/structuralinspection/references/results.md#元の差分を種類別部分木別に数える)も参照してください。

### 辞書のキーを比較する

大文字小文字を区別しない通常の `Dictionary<string, int>` が `{ A: 10, B: 20 }` から `{ a: 15, C: 30 }` に変わる例です。キーのみの選択では B の削除と C の追加の 2 件です。値も選択すると、対応する A と a の値の変更を合わせて 3 件です。C の追加は 1 件で、`AsEntries` ではキー C と値 30 を別の行に表示できます。キーの表記が同じかどうかは辞書の照合規則に従います。

`OrderedDictionary<TKey, TValue>` は順序も比較します。宣言が `IReadOnlyDictionary<TKey, TValue>` で項目定義が `Map` でも、実データがこの順序付き辞書なら、展開結果は `KeyedSequence` です。すべてのキーだけを選んで順序を入れ替えると `Reordered` が発生します。表示には既定の投影か `AsList` を使ってください。`AsEntries` は展開結果が `Map` の場合に限ります。

### 計算項目の View

独立した計算項目だけを使うときは `MapSource` で元の入力から View への変換を指定します。既存の項目と一緒に使うときは `Extend` で追加します。次の例では注文と税額の両方がローカル ID に `amount` を使います。

<!-- Program.cs -->
```csharp
using StructuralInspection;

var orders = Order.CreateFieldCatalog();
var taxes = TaxView.CreateFieldCatalog();
var amount = new FieldSelection(new(orders.Id, new("amount")));
var tax = new FieldSelection(new(taxes.Id, new("amount")));
var input = new Order(120);

var independent = taxes.MapSource<Order>(order => new TaxView(order));
var calculated = independent.Prepare(tax).Read(input).Single();
var combined = orders.Extend(taxes, order => new TaxView(order));
foreach (var result in combined.Prepare(amount, tax).Read(input))
    if (result is FieldValue.Present value)
        Console.WriteLine(value.Scalar.Value); // 120, 12

[GenerateFieldCatalog("orders")]
public sealed partial record Order([property: FieldId("amount")] int Amount);

[GenerateFieldCatalog("taxes")]
public sealed partial class TaxView(Order order)
{
    [FieldId("amount")]
    public int Amount => order.Amount / 10;
}
```

変換は対象の入力を評価する時点まで実行しません。同じ読み取り結果の中では変換結果も例外も共有します。元のカタログ、既存の項目の Path、各項目の完全修飾参照は変わりません。追加側の Path にはカタログを識別する親が付きます。この親は定義一覧の項目には含まれません。

`orders.Extend(taxes, map)` は注文全体に計算項目を追加します。各明細に追加するには、先頭の引数に明細一覧の参照を渡します。同じカタログ ID の再追加や既存メンバーと衝突する配置を拒否します。

### 保存した項目をモデル変更後も使う

[旧設定からの復元例](../tests/StructuralInspection.Tests/SavedReportTests.cs) ではアプリの列名を変えた後も、繰り返しと葉の両方に従来の ID を指定しています。過去の設定を自動 ID で保存した場合は、以前の `auto:...` 全体を `[FieldId]` に指定できます。親の固定だけでは子の自動 ID は固定されません。

1. 選択データの版、完全修飾 ID、繰り返しの順序、指定方法とキーの符号化方式・版・値を保持します。版 1 は文字列、Guid、符号付き・符号なしの 8 / 16 / 32 / 64 ビット整数に対応します。
2. ID を変更した場合はアプリで明示した対応表を使います。変更した項目の参照と各範囲の参照を更新し、全選択をまとめて `Restore` に渡します。名前の類似や一覧の表示順で置き換えません。
3. 失敗したときは `FieldSelectionRestoreException.Errors` の位置と参照を表示し、全件修正してから実行します。表示文言を機械判定に使いません。復元後の行の有無は入力によって決まります。
4. 項目の意味や単位、計算式の変更は ID だけでは検出できません。アプリの設定にスキーマの版を持ち、意味を確認してから移行します。JSON のメンバー名やデータベースの列はアプリで管理します。

### ピーク別の補正後面積を帳票にする

[実行できるサンプル](../examples/PeakReport/Program.cs) で、項目選択から設定の読み込み、帳票出力までを確認できます。

1. `methods.Extend(peaks.Reference, calculated, (Peak p) => new PeakResult(p))` で各ピークに計算項目を追加します。対象は列、辞書の値、集合のオブジェクト要素です。参照だけでは要素型を推論できないため、ラムダに `Peak` を明記します。合成時に要素の宣言型との一致を確認します。
2. 元の面積は `peaks.ByKey(7).Area` で選びます。追加した View の補正後面積には `new FieldSelection(corrected.Reference, ElementSelector.ByKey(peaks.Reference, 7))` として同じピーク ID を指定します。計算項目は追加側のカタログ ID、繰り返しは元のカタログ ID を使います。
3. `prepared.Export()` の戻り値をアプリ側で保存します。サンプルでは JSON を使用します。保存先やファイル形式はアプリが決めます。
4. `catalog.Restore(snapshot)` はデータを開く前に全件を確認します。失敗時は `FieldSelectionRestoreException.Errors` に各選択の最初の不備を保存順で返します。位置は 0 始まりです。未知版など設定全体の問題では位置が null になります。旧設定を保持して修正し、有効な項目だけの帳票を黙って出力しないでください。
5. 復元した選択で Read / CompareStructure を実行します。ピーク ID 7 の面積は 100 のまま、補正係数が 1.0 から 1.2 になり、補正後面積 100 → 120 の変更 1 件が出ます。別の試料に ID 7 がなければ Read は Missing を返します。

文字列キーの保存には正しい UTF-16 が必要です。対にならないサロゲートがあると、JSON 変換で置き換えられて別の行を選ぶおそれがあるため、`Export` は拒否します。既に置換された文字から元のキーは復元できません。標準キー、保存対象と制約は [保存用データ](field-catalog-contract.md#保存用データと検証) を参照してください。

### 数値と測定不能を同じ列に表示する

[計測帳票の実行例](../examples/MeasurementReport/Program.cs) では、`ReportValue<decimal?>` を宣言するだけで基本型が決まります。`Value(1.234m)`、`Text("N.D.")`、`Unavailable("N/A")`、`Error("E01", "詳細")` は別の状態です。この4状態は固定です。独自の状態は独自の型と `WithVariant` で定義します。既定では代替文字列をそのまま表示し、測定不能とエラーにはコードを表示します。エラー詳細も比較対象です。画面で必要なときだけ明示的に表示します。値自体の null、Value(null)、行がない場合、途中の親が null の場合も区別します。

独自の構造体 `Money` を単一値に指定した場合も、`Money?` 型の項目には `Money?` の書式と比較器をカタログの `FieldFormat.For<Money?>` と `WithComparer<Money?>` で設定します。値が入っていても `Scalar.DeclaredType` は `typeof(Money?)` です。取得済みの `Money` と `Money?` を直接比べると、同額でも宣言型の違いが変更になります。

既存の独自型は `[InspectionAtomic]` で一つの値とし、抽出関数を指定します。たとえば次のように既存の型を維持できます。

```csharp
var catalog = Run.CreateFieldCatalog().WithVariant<Reading?, decimal?>(area,
    reading => reading is Reading.Number n ? (true, n.Amount) : (false, null));

[InspectionAtomic]
public abstract record Reading
{
    public sealed record Number(decimal? Amount) : Reading;
    public sealed record Status(string Code) : Reading;
}
```

作成したカタログで `ValueType` は元の型、`BasicType` は書式を選ぶ型です。通常の列では両者が一致します。`IsNumeric` は整数、浮動小数点、decimal、BigInteger、Complex とその Nullable を含み、列挙型を除きます。対応する桁数や丸め方はアプリで決めます。

- 計測値がある場合は `(true, value)`、その他の状態は `(false, default)` を返します。格納値が null なら抽出を省きます。数値の null と、格納値の null は区別できます。Getter の例外は状態に変換しません。
- 論理比較に独自の等価性が必要な場合は、格納型全体に `WithComparer`、または基本値とその他の状態に `WithVariantComparer` を選びます。後者は区分の違いを変更として扱います。同じ項目への重複指定はできません。照合キーとドメイン比較は元の規則を使います。
- 合成後のカタログで `CreatePresentation` に `FieldFormat.For<T>` や `FieldFormat.Variant<TStorage, TBasic>` をまとめて渡します。入力前に参照と型を確認します。辞書キーには既存のキー表示規則を使います。項目書式を既存の表示規則より優先し、数値には Culture、状態の翻訳には UICulture を使えます。任意の文字列の翻訳や丸めは自動では行いません。
- 同じカタログの取得結果の `GetDisplayValue`、`WhereDisplayValue`、`RenderConfiguration.Presentation` にその設定を渡します。表示時には元のパスで書式を引くため、別のカタログには流用しません。抽出と表示は必要な都度行うため、副作用のない関数を使ってください。保存するのは選択で、関数や単位の意味はアプリで管理します。

### 実行時に列そのものが決まる場合

[動的な分析帳票](../examples/DynamicReport/Program.cs) は生成済みのカタログに装置ごとの計算列を追加する。
元の列を必要としない場合は、以下のようにすべての列を定義できる。

<!-- Program.cs -->
```csharp
using StructuralInspection;

var before = new Run([new Peak(7, 100m)]);
var after = new Run([new Peak(7, 120m)]);
Func<Peak, int> key = peak => peak.Id;
var catalog = FieldCatalog<Run>.Define(new("run"), fields =>
    fields.Repeat(new("peaks"), x => x.Peaks, key, row =>
    {
        row.Field(new("peak-id"), key);
        row.Field(new("area"), x => x.Area,
            culture => culture.TwoLetterISOLanguageName == "ja" ? "面積" : "Area");
    }));
var peaks = new FieldReference(catalog.Id, new("peaks"));
var area = new FieldReference(catalog.Id, new("area"));
var view = catalog.Prepare(new FieldSelection(area, ElementSelector.ByKey(peaks, 7)));
var tree = view.Inspect(after);
var comparison = view.CompareStructure(before, after);
Console.WriteLine(tree.RenderMarkdown());
Console.WriteLine(comparison.RenderMarkdown());

public sealed record Run(IReadOnlyList<Peak> Peaks);
public sealed record Peak(int Id, decimal Area);
```

- Define の登録は一度で終わる。構築後は登録を追加できない。Getter、条件、表示関数は使うときまで実行されない。可変な設定を閉じ込めず、変化する条件は入力に含める。
- Field は取得した値全体を一つの Scalar として扱う。子項目に分ける場合は Group、配列を行ごとに比較する場合は Repeat を使う。複数の計算列を同じ入力の下でまとめるには、Group の取得関数に `x => x` を渡す。キーなしの Repeat は位置を使う。キーは一意で null を許さない。同じキーを列にも使うときは同じ関数を渡す。
- ID はカタログ全体で一意にする。動的なメンバーにはその ID をパスのセグメントにも使う。生成型のメンバー名が異なると、保存済みの FieldReference が同じでもパスは異なる。表示名やパスを保存用 ID に変換しない。
- Read は選択順にデータの欠損を確認する用途、Inspect は存在する行を単一の構造として扱う用途。条件付きの行が左右どちらかで一致したら両方を比較するには CompareStructure を直接使う。左右の Inspect を別々に作ると各入力だけで絞り込まれる。

### 帳票の変更行から項目設定を開く

[送液量の計算例](report-review.md) では、差分ログの `Change` と画面の `ProjectedNode` から、同じ計算列を特定します。比較に使ったカタログの**同一インスタンス**で `TryGetField(change, out var field)` または `TryGetField(row, out var field)` を呼びます。成功したら `field.Reference` を使って設定を開けます。値の再取得は不要です。

同じ ID で再構築した別のカタログや、単一の項目に対応しない行では `false` が返ります。表示名や並び順から ID を推測しないでください。任意の計算式から依存元を推定する機能はありません。

## 6. 対応境界

### デバッガ上の確認

InspectionNode、InspectionPath、InspectionArray、Change、Comparison、ProjectedNode、ProjectedComparison、ComparisonRow等のデバッガ表示では、既存の比較用ID・パス・種別・件数・安全なScalar値のプレビューを表示する。任意の型は型名を表示し、必要に応じValueを展開して確認する。長い文字列・深いパスは省略する。通常のToString、比較、Projection、Presentationは変更しない。暗黙のデバッグ表示でユーザーFormatterや任意オブジェクトのToStringを呼ばない。Visual Studio等での表示方法はデバッガに依存する。

### コレクション

ValueCollections 専用の MultiMap / PriorityQueue 入力サポートは本体の初期範囲外です。未知のシーケンス実装の比較は宣言型の既定等価性を使用し、独自比較が必要な場合は明示指定してください。Map / Set は対応する有効比較ポリシーが必要です。

[v4 の公開範囲と制約](v4-surface.md)、[公開型と利用例](public-api-use-cases.md)、[公開前の検証と移行案内](v4-release-review.md) を参照してください。

## 7. Agent Skill

NuGet に `skills/structuralinspection/SKILL.md` と機能別の `references/` を同梱します。restore 済みの実バージョンのフォルダーをエージェントへ明示指定してください。SKILL.md の目的別リンクから、必要な機能の詳細だけを参照します。生成経路と属性不要の Reflection 経路の選択、比較設定、結果・走査、投影、表示、多言語化、診断を独立したファイルで説明します。グローバルキャッシュは `dotnet nuget locals global-packages --list` で確認できます。利用者が承認した場合のみ Skill フォルダーを対応するエージェント用ディレクトリへ配置し、バージョン変更時に同期してください。自動発見や自動インストールを保証しません。restore/build による利用プロジェクトの改変はありません。
