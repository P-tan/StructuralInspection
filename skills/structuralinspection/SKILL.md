---
name: structuralinspection
description: Use when implementing or reviewing .NET StructuralInspection code for typed inspection, keyed diffs, Field Catalog selections, calculated columns, projections, localized Markdown or HTML. 設定の変更判定・監査ログ・プロパティ一覧・比較画面・計算項目の選択と帳票出力に使う。
---

# StructuralInspection

.NET 10 / 11。利用側のパッケージ版を確認し、同じ版のリファレンスを使う。入力は不変・非循環。Getter、Comparer、キーは安定し副作用がないこと。変更監視、パッチ適用、永続ストレージ、UI 描画は対象外。通常の等値判定で要件を満たす場合は導入不要。

## 比較対象を先に決める

該当する行のリンクから読み始める。型名・引数順・戻り値は実行例で確認する。

| 要求 | 選ぶ経路 |
|---|---|
| モデル全体を検査・比較 | [Source Generator](references/source-generator.md) を優先。ルートに `[GenerateInspection]`、利用側に `using StructuralInspection;`。単一は `input.Inspect()`、比較は `before.CompareStructure(after)`。Native AOT / trimming は生成経路で検証 |
| 型を変更できず生成用ルートも宣言できない | [明示的な Reflection](references/reflection.md) の `ReflectionInspection.CompareStructure<T>(before, after, options)`。暗黙の切り替えなし。AOT / trimming は保証外 |
| 固定の計算結果だけを比較 | 計算プロパティを持つ View をモデルと同様に比較。選択不要ならカタログ不要 |
| 入力を読む前に選択候補を列挙 | [生成](references/source-generator.md#項目定義だけを取得する場合) は partial 型に `[GenerateFieldCatalog("method")]` → `Method.CreateFieldCatalog()`。または `ReflectionInspection.CreateFieldCatalog<Method>(new CatalogId("method"), options)`。GetParent / GetAncestors / GetChildren / GetDescendants。指定した枝から再帰に到達する場合は GetDescendants に maxDepth 必須 |
| ツリーから対象の項目を指定 | [型付きの項目選択](references/source-generator.md#型付きの項目選択) は `[GenerateFieldCatalog("method", TypedFields = true)]`。例は `var peaks = Method.Fields.Peaks;` と `catalog.Prepare(peaks.ByKey(7).Area)`。全件は `peaks.All().Area`。各繰り返しで要素を明示 |
| 既存の項目を選択・再利用 | [選択と復元](references/source-generator.md#繰り返しから選ぶ)。Prepare 後、欠損も扱う個別値は Read、単一ツリーは Inspect、選択範囲の差分は CompareStructure |
| 選択できる計算項目を追加 | [計算項目](references/source-generator.md#計算項目)。独立 View は MapSource、ルートには `Extend(view, map)`、各要素には `Extend(scope, view, map)` |
| 実行時に列を定義、選択を保存、差分・投影行から列へ戻る | [動的な列と逆引き](references/results.md#動的な列と逆引き)。FieldCatalog<T>.Define / Field / Group / Repeat、Export / Restore、TryGetField |
| 取得済みのツリー・比較結果を使う | 再取得せず [結果・走査](references/results.md) へ。変更の有無は HasChanges で短絡、詳細は Changes を列挙。同じ Comparison を再利用 |

[入力制約・共通 API](references/entrypoints.md) を確認する。集計条件は入力と組にし、共通の中間結果はアプリの View で共有する。集計対象の変化も検出するなら対象 ID を別項目として比較する。

## 要求された処理だけを追加する

固定のルールは属性を優先する。positional record では `[property: ...]`。複合キー、任意の Comparer、モデルを変更できない場合、用途別・実行時の上書きには該当する設定の Builder を使う。

| 目的 | 読む箇所・注意点 |
|---|---|
| 比較対象・等価性・単一または複合キー | [比較設定](references/inspection.md)。InspectionIgnore は比較対象外 |
| 行を絞る | [条件検索](references/source-generator.md#条件検索)。翻訳・書式適用後は WhereDisplayValue、元値は Where |
| 差分分類・部分木の集計 | [元の差分](references/results.md#元の差分を種類別部分木別に数える)。表示行数と区別 |
| 表示だけ隠す、Flatten、並び、辞書・連番表示 | [投影](references/projection.md)。ProjectionIgnore でも比較は維持。比較の Project は既定で変更のみ。全体は `changesOnly: false` |
| 表示名・キー・値の書式、丸め、Markdown / HTML | [表示と出力](references/presentation.md)。元値と比較用パスを維持し、表示変更だけで再比較しない |
| 多言語名・enum ラベル・リソース | [多言語化](references/localization.md) |
| 数値・測定不能・エラーなどの混在 | [WithVariant / FieldFormat](references/presentation.md#計測値と代替状態) |

## 実装を検証する

- 利用側でビルドし、変更あり・なしの両方で元のイベントを確認する。表示変更だけなら再投影前後で同じ差分になることを検査する。
- 失敗時は [診断とテスト](references/diagnostics.md) と該当する実行例を読み、未確認の API を補わない。実行できなかった検証を明記する。
- Skill の配置が必要な場合は利用者の承認を得て、復元済みの `structuralinspection/<version>/skills/structuralinspection/` 全体を同期する。キャッシュは `dotnet nuget locals global-packages --list` で確認する。
