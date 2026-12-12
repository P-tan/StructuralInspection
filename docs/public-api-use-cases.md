# 公開 API と利用場面

新しい API を考えるときは、まず利用者が最初に持つデータと最後に必要な結果を決め、呼び出し全体を書く。同じ操作が別の利用場面でも組み合わせられることを確認する。本体の署名は [実パッケージの公開面](v3-public-api-candidate.txt) で確認する。利用側の型に生成されるメソッドは別途 [独立した利用コード](../eng/spikes/V3PackageConsumer) で検証する。

## 比較対象と表示の選び方

[同じ入力の実行例](../examples/ViewComparison/Program.cs) を実パッケージで確認する。入力の面積と係数を変更しても積は同じという例で、比較対象の選び方が結果を変える。

- **入力そのものの履歴を残したい**ときは、入力型の Inspect / CompareStructure で対象メンバーを比較する。例では面積と係数の 2 件。
- **帳票で見る結果が決まっている**ときは、必要なプロパティだけを持つ View に変換し、同じ Inspect / CompareStructure を使う。例では補正後面積だけ。積は 100 のままなので 0 件。
- **帳票の列を入力ごとに選びたい**ときは、View のカタログに MapSource で入力をつなぎ、Prepare。選択した論理項目。View だけを使う場合は入力型にカタログを作る必要がない。
- **入力の列と計算列を同時に選びたい**ときは、入力全体なら `catalog.Extend(view, map)`、各要素なら `catalog.Extend(scope, view, map)` で拡張してから Prepare。元の面積と補正後面積なら 1 件。係数は計算で参照しても比較項目にはならない。
- **同じ差分を画面と帳票で見せ分けたい**ときは、比較結果を Project し、必要に応じて表示設定と Renderer を使う。元の変更は維持する。非表示の項目も元の差分に含まれる。

### 責務と再利用の境界

- アプリが View の計算式、業務上の意味、単位、桁数、テンプレート、保存先を決める。標準の ReportValue は値の状態を表す任意の型で、既存の独自型にも通常の数値にも変換義務はない。
- カタログは入力を開く前に列の定義を提示する。FieldReference はツリー内の定義、InspectionPath は実際の出現位置を表す。選択の保存データは入力データを含まない。復元時の構造検査では計算式の意味や単位の変更は検出しない。
- 選択結果の Read は項目ごとに値・欠損・途中の null を区別する。同じ選択の Inspect は単一の入力を元の階層で返し、存在しない行は作らない。固定 View のツリーには View 自体の Inspect が使える。
- 選択後の CompareStructure は選択範囲を決めてから共通の比較処理に渡す。同じ Comparison であれば Before / After、差分、投影を再利用できる。独立に呼んだ Read と CompareStructure、元のモデルと別の View の Getter 実行は共有されない。View が計算で読む入力の範囲はアプリが決める。
- WhereDisplayValue は表示された値で選択するため、言語・書式によって対象行が変わる。対象を言語によらず固定するには Where や ByKey を使う。どちらも行の照合規則と値の等価性は変えない。

## 利用者が書くコードから始める

[実行例の全文](../skills/structuralinspection/references/results.md#元の差分を種類別部分木別に数える) は、並び替えを含む明細とリビジョンを比較し、帳票には選んだ行だけを表示する。次の各行で処理を止めても結果を利用できる。

```csharp
var selected = catalog.Prepare(new FieldSelection(value, ElementSelector.ByKey(scope, 2)),
    new FieldSelection(revision));
var comparison = selected.CompareStructure(before, after);
int count = comparison.Changes.Count();
var view = comparison.Project(projection);
int hidden = view.Changes.Count(c => c.Visibility == ProjectionVisibility.Hidden);
var markdown = view.RenderMarkdown(context);
var html = view.RenderHtml(context);
```

- **保存確認**では、全項目が対象なら `before.CompareStructure(after).HasChanges` で済む。列の指定や投影は要らない。
- **監査**では、元の `Changes` から種類とパスで数える。どの列を表示するかは集計結果に影響しない。
- **選択画面**では、入力を開く前に `catalog.GetChildren()` で最上位を表示し、項目を開くたびに `catalog.GetChildren(field.Reference)` で直下を表示する。選んだ葉と繰り返しの要素指定を `Prepare` に渡す。入力を開いたら、同じ選択で値を取得するには `Read`、2 件の入力を比較するには `CompareStructure` を使う。
- **帳票**では、全体比較と選択比較から同じ `Comparison` を受け取れる。複数の形式で出す場合は同じ投影を使い、画面では投影行を直接使う。名前の部分一致や金額の計算式、ファイル保存はアプリで決める。

Simple は、入力・出力・失敗条件が明確で、単独でも他の処理と一緒でも使える操作を指す。Easy は頻繁に使う組み合わせを短く書く入口。例えば `comparison.RenderHtml()` は既定の投影で直接出力する。特定の帳票だけに必要な検索条件、集計、計算式までを一つのメソッドにまとめない。

## 用途の対応表

左列は利用者の目的。中央はその目的を支える型と入れ子型。右列には公開メンバーの使い分けと確認先を示す。ジェネリック引数は省略する。型の追加と削除は自動照合し、同じ型へのメンバー追加やオーバーロードは署名差分と利用コードを合わせてレビューする。

| 利用場面 | 公開型 | 操作と確認先 |
|---|---|---|
| 変更できるモデルから読み取りと比較を生成 | `GenerateInspectionAttribute` | [生成例](../skills/structuralinspection/references/source-generator.md) の Inspect と CompareStructure。属性は外側のモデルだけでも使える |
| 既存モデルを編集せず同じ結果を得る | `ReflectionInspection` | [明示 Reflection](../skills/structuralinspection/references/reflection.md) で Inspect、CompareStructure、CreateFieldCatalog の宣言型と設定を選ぶ |
| 変更判定だけで保存を促す。必要なら差分と両側を再利用 | `InspectionComparison` `Comparison` | [比較](usage.md#1-モデルと比較)。取得済みノードの CompareStructure、短絡する HasChanges、列挙する Changes、Before / After を使い分ける |
| 監査ログを元イベントで集計 | `Change` `Change.Added` `Change.Removed` `Change.Modified` `Change.Reordered` `CollectionPolicyChange` | [差分集計](usage.md#差分集計)。追加・削除の位置、変更前後のノードと比較規則の変化、並び替えの前後の順序を区別する |
| 単一の入力をプロパティ一覧にする | `InspectionNode` `InspectionNode.Group` `InspectionNode.Scalar` `GroupKind` | [元モデル](usage.md#元モデルの読み取り)。群の種類・子・キー型を調べ、葉で宣言型と値を読む |
| 不変の子列と順序を位置指定または順に読む | `InspectionArray` `InspectionArray.Enumerator` | [結果](../skills/structuralinspection/references/results.md)。Count、添字、foreach を使う。列の値等価性には全要素の評価が必要になり得る |
| 画面で選んだ位置を再検索、部分木へ移動 | `InspectionTraversal` `InspectionPath` | [走査](../skills/structuralinspection/references/results.md)。直下と再帰列挙、TryGetNode、Root からの作成・連結、親・末尾・逆順・前方一致・相対化 |
| 翻訳後もキーと元位置を区別して行を追跡 | `PathSegment` `PathSegment.Root` `PathSegment.Member` `PathSegment.Index` `PathSegment.Key` | [パス](../skills/structuralinspection/references/results.md)。ルート、メンバー ID、位置、型付きキーの値を判別する |
| モデルで比較範囲と照合方法を宣言 | `InspectionAtomicAttribute` `InspectionStructuralAttribute` `InspectionIgnoreAttribute` `InspectionIdAttribute` `InspectionKeyAttribute` | [比較設定](../skills/structuralinspection/references/inspection.md)。値単位と構造展開、対象外、メンバーの改名と行のキーを別々に指定 |
| 同じモデルに用途別の比較規則を適用 | `InspectionConfiguration` `InspectionConfigurationBuilder` `InspectionTypeScope` `InspectionMemberScope` `InspectionElementScope` | [動的な比較設定](../skills/structuralinspection/references/inspection.md)。既定のまま、型全体、特定のメンバーと要素に対する対象範囲・等価性・位置や複合キーを選ぶ |
| 項目を値から独立して識別し、移動後も参照 | `GenerateFieldCatalogAttribute` `FieldIdAttribute` `CatalogId` `FieldId` `FieldReference` | [宣言例](usage.md#カタログ識別子)。partial 型の CreateFieldCatalog を生成。ローカル ID を明示固定でき、別カタログと組み合わせる場合は完全修飾する |
| 数値・代替文字・測定不能・エラーを同じ列に記録 | `ReportValue` `ReportValue.Value` `ReportValue.Text` `ReportValue.Unavailable` `ReportValue.Error` | [計測帳票のモデル](../examples/MeasurementReport/Program.cs) と [状態の区別](../tests/StructuralInspection.Tests/ReportValueTests.cs)。数値とその表示文字列、エラーと理由コードを混同しない |
| 測定結果を検索し、回復した行を出力 | `FieldFormat` | [計測帳票](../examples/MeasurementReport/Program.cs)。[独自型](../tests/StructuralInspection.Tests/FieldFormatTests.cs) は WithVariant で基本型を定義し、必要なときだけ WithVariantComparer で等価性を指定。CreatePresentation に通常列の For と状態を持つ列の Variant を組み合わせ、取得・検索・出力で共用する |
| 装置の設定に応じて計算列や入れ子の行を定義 | `FieldBuilder` | [動的な分析帳票](../examples/DynamicReport/Program.cs)。Define の中で Field / Group / Repeat を組み合わせる |
| 項目のツリーを選択画面に表示し、必要なら計算項目を合成 | `FieldCatalog` `FieldDefinition` `FieldKind` `FieldRepetition` | [定義のツリー](usage.md#定義のツリーから値をたどる) を GetChildren でたどり、表示名・値型と繰り返し種別を取得。GetParent で上へ戻り、GetAncestors で現在位置を示す。[再帰する部品表](usage.md#再帰する型のどこまでを比較するか) は IsRecursive で判定し、GetDescendants(maxDepth: 3) で指定した深さまで表示する。ID や [変更と投影行](report-review.md) から TryGetField で検索し、[独立・拡張・行ごとの View](usage.md#計算項目の-view) を選べる |
| モデルの項目名で葉を指定し、繰り返しや値の型の取り違えを防ぐ | `ScalarField` `FieldColumn` | [型付きの項目選択](usage.md#ツリーから比較する項目を選ぶ)。`Method.Fields.Pump.Name` は直接 Prepare に渡す。`peaks.Area` は条件・書式・比較規則に使い、取得には `peaks.All().Area` や `peaks.ByKey(1).Area` を選ぶ |
| 葉と経路上の要素を選んで値を取得・展開・比較 | `FieldSelection` `ElementSelector` `PreparedFieldSelection` | [入れ子の指定](usage.md#繰り返しが入れ子の場合)と[条件検索](usage.md#表示文字列や元の値で要素を絞り込む)。要素だけが実行時に決まるなら `FieldSelection.From(peaks.Area, [selector])` で値の宣言型を保つ。Prepare の結果を Read、Inspect、CompareStructure に再利用 |
| 選択画面から保存用データを渡し、別の入力で復元 | `FieldSelectionSnapshot` `SavedFieldSelection` | [分析レポート](../examples/PeakReport/Program.cs)。Export と Restore で版、選択順、完全修飾参照と繰り返しの順序を引き継ぐ。保存媒体はアプリが選ぶ |
| DB の列に要素指定を分けて保存し、読み込み時に元の型に戻す | `SavedElementSelector` `SavedRepeatKind` `CatalogKeyToken` | [保存用データ](field-catalog-contract.md#保存用データと検証)。全件と位置、キーを区別し、キー方式と版と値を維持。入力側の等価性を変更しない |
| 読めない設定の箇所をまとめて画面に戻す | `FieldSelectionRestoreException` `FieldSelectionError` | [設定の修正](usage.md#ピーク別の補正後面積を帳票にする)。無効な項目の位置、参照、原因を表示する。未解決のまま出力しない |
| 欠損を帳票に示し、値が null の場合と区別 | `FieldValue` `FieldValue.Present` `FieldValue.Missing` `FieldValue.NullAncestor` | [取得結果](usage.md#項目の選択と値取得)。選択と到達パスを保持し、取得成功時だけ Scalar と辞書キーの役割を調べる |
| モデルごとに既定の表示構造を指定 | `ProjectionIgnoreAttribute` `ProjectionFlattenAttribute` `ProjectionAsListAttribute` | [投影](../skills/structuralinspection/references/projection.md)。非表示、子の繰り上げ、リスト表示を比較から独立させる |
| 左右の画面で表示構造や並びを変える | `ProjectionConfiguration` `ProjectionConfigurationBuilder` `ProjectionTypeScope` `ProjectionScope` `DisplayKeyKind` | [投影設定](usage.md#3-投影と比較表示)。型・元パス・メンバーで既定値や順序を上書きし、元の形に戻す。辞書をキーと値の行に展開可能 |
| 表示行から元の値と差分へ戻る | `ProjectionTransform` `ProjectedNode` `ProjectedComparison` `ProjectionOrigin` `ProjectionSource` `ProjectionRole` `ProjectionShape` | [投影](../skills/structuralinspection/references/projection.md)。単一と比較を Project。行の由来、形、役割、元位置を確認し、同じ差分を共有 |
| 左右を対応づけて走査し、隠れた差分も数える | `ProjectionTraversal` `ComparisonRow` `ComparisonRowOrder` `ProjectionVisibility` | [比較行](usage.md#投影行の走査と左右比較)。走査順、左右の行と深さ、両側・片側・非表示の区別を使う |
| 翻訳と数値書式を使い分け、表示が同じでも変更を示す | `PresentationContext` `ProjectionPresentation` `ScalarChangeDisplay` | [表示](../skills/structuralinspection/references/presentation.md)。Culture と UICulture を指定し、名前・値・キー・変更前後と表示衝突を得る |
| 表示ルールを宣言し、リソースを切り替える | `PresentationResourceAttribute` `PresentationResourceKeyAttribute` `PresentationFormatTarget` `PresentationFormatterAttribute` `IPresentationFormatter` | [多言語化](../skills/structuralinspection/references/localization.md)。既定パターンと個別キー、値・要素・キー別の型付き書式を指定 |
| 同じ元値を複数の画面や単位で表示 | `PresentationConfiguration` `PresentationConfigurationBuilder` `PresentationScope` `PresentationTypeScope` `PresentationMemberScope` `PresentationCollectionScope` | [動的書式](usage.md#4-表示とローカライズ)。元パス、型、メンバー、要素とキーの名前・書式を必要な範囲で設定し、既定指定の利用を選ぶ |
| 帳票を文字列で得る、または出力先に書き込む | `MarkdownRendering` `HtmlRendering` | [両形式](usage.md#markdown-と-html-への出力)。単一・比較の簡易出力、投影後の Render と TextWriter 向け Write を使い分ける |
| 媒体ごとに構造、比較値の配置、追加・削除の展開量を指定 | `RenderConfiguration` `RenderLayout` `RenderLayout.Flat` `RenderLayout.Tree` `RenderLayout.Grouped` `ComparisonValueLayout` `ComparisonValueLayout.Inline` `ComparisonValueLayout.SideBySide` `SubtreeExpansion` `SubtreeExpansion.Collapsed` `SubtreeExpansion.DepthLimited` `SubtreeExpansion.Expanded` | [設定例](usage.md#markdown-と-html-への出力)。一覧、階層、グループと左右の配置、展開の深さを独立に組み合わせる |
| 帳票の列名・注記とパスの表記を合わせる | `RenderLabelSet` `PathFormatConfiguration` | [表示設定](usage.md#markdown-と-html-への出力)。カルチャ別のラベルと件数表現を必要な箇所だけ置き換え、パスの区切りと囲みを選ぶ |
| 別アセンブリで生成されたコードが実効スキーマを構築 | `Generated.GeneratedMember` `Generated.GeneratedSchema` `Generated.GeneratedSchemaFactory` `InspectionRuntime` | [生成器](../src/StructuralInspection.Generator/InspectionGenerator.cs) が型・要素・メンバー記述、実行入口、Flags と値の表示処理を参照する。生成したコードを実パッケージでコンパイルする。利用者の手書き用ビルダーにはしない |

## 署名を変更するときの確認

- 追加するメンバーごとに、呼び出しの前後を含む例と、ほかの組み合わせでも使う理由を示す。不要になる公開面も検討する。型が表にあるだけでは新しいメンバーの必要性は示せない。
- getter・setter は対応するプロパティと一緒に扱う。レコードの等価性・ハッシュ・複製・文字列表現、列挙子、列挙値は言語とデータ型の契約として確認する。公開する生成専用ヘルパーには生成コードからの参照が必要。
- [実パッケージ](../eng/spikes/V3PackageConsumer) と同梱 Skill の実行例で確認する。利用場面がない場合は削除・内部化を検討し、既存の公開契約や意味論が変わる場合は先に相談する。
