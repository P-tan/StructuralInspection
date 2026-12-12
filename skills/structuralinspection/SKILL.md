---
name: structuralinspection
description: .NET のデータモデルを構造ツリーに展開し、変更前後の値・コレクション要素の差分を検出する StructuralInspection の利用ガイド。設定変更の確認・監査ログ・編集画面の変更判定・比較表示・項目選択・計算項目・汎用プロパティ一覧の実装やレビューに使用する。
---

# StructuralInspection

## 目的と利用タイミング

設定や計測メソッドなどの不変データモデルを宣言型に基づいて構造化し、追加・削除・変更・並べ替えと対象のパス・元値を取得する .NET 10 / 11 向けライブラリ。比較のルールと、利用者に見せる構造・名前・書式を独立に設定できる。

設定の編集前後の保存確認、変更レビュー・監査ログ、プロパティ一覧や左右の比較画面、帳票の構築に使う。既存の等値判定で必要な比較意味論を満たせる場合は導入不要。構造的な変更有無を知りたい場合は Compare(...).HasChanges を使う。可変オブジェクトの変更監視、差分の適用（パッチ）、シリアライズ、UI描画、監査ログの永続化自体は対象外。

## 何を一つの変更とするか

- 機器の設定や測定結果そのものを監査するなら、元のモデルを Inspect / Compare する。表示だけを変えるときは Project を使う。
- 固定の帳票で計算結果だけを比較するなら、必要なプロパティを持つ View をアプリで作り、その View を Inspect / Compare する。項目選択が不要ならカタログも不要。
- 差分ログやクリックした投影行から列設定へ戻る場合は、同じカタログの TryGetField に Change または ProjectedNode を渡す。個別値には Selection.Reference を使う。表示名やパスから永続 ID を組み立てない。
- 列の定義自体が実行時に決まる場合だけ FieldCatalog<T>.Define を使う。Field は単一の値、Group は子項目、Repeat は位置またはキーで照合する行を定義する。永続 ID に表示名や列番号を使わない。
- 集計条件は入力と組にする。平均・件数などはアプリ側の View で中間結果を共有し、同じ選択を再利用する。対象の変更も検出する場合は対象 ID を別の項目として比較する。
- 列を実行時に選ぶなら、View のカタログに MapSource で元の入力を渡す。元の列にも計算列を足すなら Extend、各行へ足すなら ExtendElement を使う。Prepare した選択の Read は欠損を含む値、Inspect は単一のツリー、Compare は選択範囲の変更を返す。元モデルの変更件数と区別する。

## 1. 実行経路を選ぶ（元モデルから取得・比較する場合）

NuGet の StructuralInspection を参照し、`using StructuralInspection;` を使う。入力は不変・非循環、Getter・Comparer・キーは安定し副作用がないこと。

- **第一選択：Source Generator。** モデルまたは外側のルート型に `[GenerateInspection]` を付け、`before.Compare(after).Changes` などの生成された拡張メソッドを使う。固定の設定は属性で宣言する。Native AOT / trimming が必要な場合も生成経路を選ぶ。
- **Reflection：属性不要の実行経路。** モデルを変更できない場合や生成対象を宣言しない場合は `ReflectionInspection.Compare<T>(before, after, options)` などを使う。比較・投影・表示の結果型と設定を生成経路と共通利用できる。Native AOT / trimming は保証外。

入力データを開く前に選択画面を作る場合は、partial 型に `[GenerateFieldCatalog("method")]` を指定し、`Method.CreateFieldCatalog()` で定義を取得する。元の型を変更できない場合は `ReflectionInspection.CreateFieldCatalog<Method>(new CatalogId("method"), options)` を使う。全体の比較も生成する場合は `[GenerateInspection]` を併用する。

取得済みの InspectionNode / Comparison を利用するだけなら生成・Reflection の再実行は不要。結果・走査や投影・表示の参照先へ直接進む。

選択した経路の実装例だけを読む：[Source Generator](references/source-generator.md) または [Reflection](references/reflection.md)。共通の入力型・API・制約は [実行経路](references/entrypoints.md)。

## 2. 必要な機能を選ぶ

| 目的 | API・機能 | 参照先 |
| --- | --- | --- |
| 数値と状態が混在する項目の比較と書式 | WithVariant / FieldFormat | [計測値の表示](references/presentation.md#計測値と代替状態) |
| 実行時の計算列を保存・復元し、差分や表示行から列設定へ戻る | Define / Export / Restore / TryGetField | [計算列と逆引き](references/results.md#元の差分を種類別部分木別に数える) |
| 項目選択画面と繰り返しのキー型 | Fields / TryGetField / Repetition | [生成](references/source-generator.md)・[Reflection](references/reflection.md) |
| 選んだ行の値や差分だけを取得 | Prepare / Read / Compare | [選択例](references/source-generator.md) |
| 翻訳された表示値の部分一致・元値の条件 | WhereDisplayValue / Where | [条件検索](references/source-generator.md#条件検索) |
| 独立した計算項目・既存の項目への追加 | MapSource / Extend | [計算項目](references/source-generator.md#計算項目) |
| 元の構造・値を取得 | Inspect | [実行経路](references/entrypoints.md) |
| 変更の有無・詳細 | Compare.HasChanges / Compare.Changes（遅延・短絡） | [実行経路](references/entrypoints.md) |
| 選択した項目の差分集計と帳票出力 | Comparison.Changes / Project / RenderMarkdown / RenderHtml | [集計と出力](references/results.md#元の差分を種類別部分木別に数える) |
| 左右と差分を保持・再利用 | Compare | [結果・走査](references/results.md) |
| 比較対象、等価性、単一・複合キー | 属性 / InspectionConfiguration | [比較設定](references/inspection.md) |
| 元のツリー走査・検索、差分分類・パス | InspectionNode / Change / InspectionPath / Traversal | [結果・走査](references/results.md) |
| 一覧・比較画面の構造、非表示、Flatten、並び、辞書・連番表示 | Project / 属性 / ProjectionConfiguration | [投影](references/projection.md) |
| 表示名、キー・値書式、丸めによる表示衝突 | GetDisplayName / GetDisplayValue / GetDisplayKey / GetChangeDisplay / PresentationConfiguration | [表示](references/presentation.md) |
| Markdown 表・階層リスト・HTML 断片 | RenderMarkdown / RenderHtml / RenderConfiguration | [表示](references/presentation.md) |
| 多言語名、enumラベル、リソース | PresentationResource / Display / PresentationContext | [多言語化](references/localization.md) |
| 診断、対応境界、検証 | SI診断、実パッケージでのテスト | [診断とテスト](references/diagnostics.md) |

## 3. 必要な設定だけを行う

固定の比較・投影・表示ルールは属性を第一選択とする。positional record のプロパティには `[property: ...]`。複合キー、カスタムComparer、変更できないモデルや用途別・実行時の上書きは対応する Options の Builder を使う。

- Inspection は元の比較対象・Identity・等価性を決める。InspectionIgnore は比較そのものから除外。
- Projection は比較を保持したまま出力構造を変更する。ProjectionIgnore は表示だけ除外。比較結果の Project は既定で変更のみ、全体は changesOnly: false。
- Presentation は元の値・パス・キーを変えず表示文字列を生成する。表示衝突も元の差分を変更しない。

比較設定が変わらなければ、取得済み Comparison を再投影・再書式化する。表示だけのために再比較しない。

## 4. 必要なリファレンスを読む

上表で選んだ機能のファイルだけを読み、詳細契約・実行例に従って実装する。関連機能が必要になった時点で該当リンクを辿る。全リファレンスを一律に読み込む必要はない。利用者の restore 済みパッケージとコンパイル・動作を確認する。

Skill は NuGet に同梱される。restore 済みバージョンの `structuralinspection/<version>/skills/structuralinspection/` を使用する（キャッシュは `dotnet nuget locals global-packages --list`）。エージェントへの配置は利用者の承認を得て references を含むフォルダー全体を配置し、バージョン変更時に同期する。
