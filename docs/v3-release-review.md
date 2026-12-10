# StructuralInspection v3 リリース候補の監査

対象: main 167c209（#131統合）を基準とする3.0.0安定版準備。#131の必須CI・決定的Skill評価は成功。2026-12-10、ユーザーがv3安定版リリースを承認。安定版バージョン自体の最終CIと管理者による非公開配布は別ゲートとする。

## 監査結果

| 対象 | 結果と証跡 |
| --- | --- |
| 承認済み機能・R01–R12/S01–S17 | [品質検証マトリクス](test-quality.md)。#93/#94/#95/#101/#102/#103/#104/#109完了。#47/#96は初期範囲外。 |
| .NET 10/11・Linux/Windows | [main CI 48412920821](https://github.com/P-tan/StructuralInspection/actions/runs/48412920821) 全必須job成功。前の[CI 48343966763](https://github.com/P-tan/StructuralInspection/actions/runs/48343966763)で370テスト/TFM、移行回帰314/TFM。 |
| 品質・形式検証 | 上記CIと品質マトリクス。ランタイム行94.6%/分岐90.4%、Generator行94.8%/分岐80.4%（#123 CI）。Dafny 4+11検証成功、整数モデルとC#有限照合。FsCheck・重点Stryker、直接Diff代表変異のnegative control。全C#形式証明・全変異検証ではない。 |
| 公開API | [候補一覧](v3-public-api-candidate.txt) 535行、両TFM一致の実パッケージ検証。生成用公開型も互換性契約に含む。 |
| 性能 | [性能監査](v3-performance-audit.md)。代表規模の概ね線形な保持量、疎差分投影の小さい追加量、直接Diffの短絡維持。全投影のメモリ、キー付き比較の定数倍は残留リスク。最新候補と実v2基準の直接再測定なし。 |
| NuGet | .NET 10/11ランタイム、Analyzer、XML、Skillを同梱。本体ValueCollections依存なし。実パッケージ独立Consumer・Linux x64 Native AOT成功、Windows AOT未検証。 |
| XML | GenerateDocumentationFile、警告エラー、パッケージの代表member IDを検証済み。[CI 48353882870](https://github.com/P-tan/StructuralInspection/actions/runs/48353882870) で両TFM各298 member ID、compiler出力とのバイト一致、両TFM ID集合一致、生成6 overloadの文書検証成功。暗黙生成メンバー個別の網羅性や文言の完全性を保証しない。 |
| Agent Skill | 属性を第一選択とし、全公開属性・動的設定・多言語化・診断のガイド。[CI 48421531745](https://github.com/P-tan/StructuralInspection/actions/runs/48421531745) で機能別の段階的開示、実nupkgの7例と追加Reflection課題を両TFMでコンパイル/実行。カスタムcacheからの発見・隔離環境への明示コピーを検証。特定エージェントの自動発見、外部installツール、private feedは未検証。 |
| 独立AI評価 | [CI 48331695184](https://github.com/P-tan/StructuralInspection/actions/runs/48331695184) CLI既定モデル：あり8/8・AOT成功、なし0/8。各1回、実モデル/費用未確定。#117/#121で手動評価基盤統合、基本8/8・高度9/9の正の対照とAOT成功。[高度課題auto試験](../eng/skill-evaluation/review/advanced-auto-pilot.md) はあり機能8/8・属性0/1・AOT8/8、なし未実装。Luna指定不可、auto＋30 creditsソフトリミットで動作。実モデル/課金額・自律参照選択は未検証。固定書式の属性優先を明確化する文書修正後の独立評価は未実施。 |
| 互換性・履歴 | v3を保証開始majorとし、安定版の同major基準がまだないため現在のパッケージを検証。v2移行ガイドとv2.0.1リリースは不要（承認済み）。旧タグを変更しない。 |
| 配布 | [非公開リリース手順](release.md)。公開Release/公開Artifactにnupkgを配置しない。eng/release-policy.jsonのapprovedStableMajorを3へ更新（ユーザー承認済み）。非公開配布・基準保管・取得権限の実測確認は未実施。 |

## リリース判断に残る事項

- 最終PR #123の必須CI・XML検査とmain統合後CIは成功。今回の監査結果更新PRも通常CIで確認する。
- 性能上の残留リスクを明示して承認を得る。以前の実v2基準に対して無変更キー付きN4096/16384で約2.2倍/1.7倍の時間増があり、最新候補のv2直接比較は非公開基準の供給がないため未実施。ユーザー承認に従い、局所改善 #124 を計測したが採用条件を満たさず不採用。詳細最適化は #125 に移管し、初期リリースは現行実装を維持する。重大な負荷を想定する利用者向けに計測条件を明示する。
- 初回安定版v3のバージョンと承認ポリシー・変更履歴を同期したリリースPRの通常品質ゲートを通す。管理者の信頼環境でpack、チェックサムを保存し、非公開の配布先とアクセス権を検証する。正規アカウントrestore/無権限取得拒否・既存公開資産の撤去状態は未確認。第三者の取得済みコピーは回収できない。安定版初回のnupkgを将来の同major互換性基準として非公開保管する。

安定版承認は記録済み。最終CI・統合・正式タグ発行、管理者による非公開パッケージ配布と基準保管の完了は別途確認する。タグの既存バージョン上書きは行わない。
