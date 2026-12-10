# 高度課題の独立AI評価：autoモデル、1試行ずつ

実行: 2026-12-10、[PR #130](https://github.com/P-tan/StructuralInspection/pull/130)、[CI 48463638100](https://github.com/P-tan/StructuralInspection/actions/runs/48463638100)、head cbe84acc、main e414664 の製品・Skill。CLI 1.0.123、GITHUB_TOKENのみ、`--model auto --max-ai-credits=30`、各群1回、再試行なし。課題・採点コードは advanced/。正の対照は基本8/8、高度9/9、Native AOT成功。候補を別ジョブで隔離してコンパイル・実行した。

| 項目 | Skillなし | Skillあり |
| --- | --- | --- |
| 初稿生成 | コメントのみ（実装を見送った） | C#実装 |
| 初回コンパイル | 失敗（必須型が未定義、38エラー） | 成功、警告0・エラー0 |
| 機能8項目 | 未評価（build不可） | 8/8 |
| 宣言的属性1項目 | 未評価（build不可） | 0/1 |
| 全9項目 | 0/9（build不可を0点扱い） | 8/9 |
| Native AOT | 未評価 | publish/run成功、8/8 |
| CLI wall time | 10秒 | 21秒 |

アーティファクト: scores 16361553784、skill 16362139463、control 16361493785、material 16363445010、positive control 16363121529（短期保管）。採点ログの機能チェックは composite_identity / map_identity / projection_reuse / localized_names / localized_enum / culture_and_precision / independent_formatters / path_override がすべてPASS。declarative_contractのみFAIL。status.txt の functional=FAIL は宣言的属性を含むmanagedチェック全体の失敗を指す。A/B集計の機能列は8機能のみで判定している。

## 発見した改善点

候補は GenerateInspection、PresentationResource（Reading / Mode）、PresentationResourceKey（Label）、DisplayFormat（Area）を宣言し、複合キー・大小文字無視・AsEntriesには必要なOptionsを使った。機能上は正しいが、固定の辞書キー・値Formatterも `Keys<string>().Formatter(...)` / `Elements<int>().Formatter(...)` で実装し、Path上書き時に両方を再登録していた。採点条件のRun.Valuesの2個のPresentationFormatter属性を満たさない。

対策: presentation.mdの冒頭で固定の要素・キー書式を別々のTargetの属性に宣言すること、動的Path上書きでは対象軸のみをBuilderに設定することを明示。実行時に書式そのものを変更する場合の既存動的例との選択基準を明確化する。属性優先は本来の設計契約であって、機能結果の正しさとは区別する。採点条件は変更しない。

## 結論と制約

現行Skillの説明を使って高度な機能を実装できる実例を得た。対照群にはAPI文書・XMLメタデータを与えていないので、通常のIDE支援より優れることや統計的優位性は主張しない。autoの両群実モデル同一性、モデル選択単価、token数、実消費credits・課金額は未確認。30 credits/sessionはソフトリミットで厳密な上限ではない。段階的開示の自律的な参照選択は試験対象外（課題に必要な資料を事前選択）。改善後の独立再試験は未実施。追加推論は手動評価の明示実行に限定する。
