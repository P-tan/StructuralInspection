# Agent Skill の独立利用評価（試験運用）

## 運用

通常CIで有料のAI呼び出しを行わない。評価Harness変更PRでは正解実装の決定的検証のみ。mainに統合後、Actions > Skill evaluation (manual AI, deterministic scoring) > Run workflow で明示実行する。

| mode | AI呼び出し数 | 用途 |
| --- | ---: | --- |
| reference | 0 | 採点器・パッケージ・Native AOTの正の対照（既定） |
| pilot | 2 | Skillなし/あり各1回、認証・生成・採点の初回確認 |
| release | 6 | Skillなし/あり各3回、リリース候補の小規模比較 |

既定の評価モデルは低コストの `gpt-6-luna`（ユーザー指定、現GITHUB_TOKENでは利用不可、追加有料評価は停止中）。利用可能な同一モデルを明示指定する（診断用にCLIの既定値も選択可能）。2026-12-10の[公式価格](https://docs.github.com/en/copilot/reference/copilot-billing/models-and-pricing)ではGPT-6 Lunaの通常入力$0.10/100万token、出力$0.50/100万token。MAI Code 2 Flashは期間限定でより安いが、CLI利用可否は未確認。高額モデルへ自動フォールバックしない。既定値の実モデルが確認できなければ固定モデル比較とは見なさない。CLI版・課題と実nupkg内のSkillのハッシュを記録。課金単位や実際の利用量はCopilotの使用量画面で確認する。モデルの利用可能性と認証を先に確認し、失敗時に自動再試行・PAT追加・別モデルへの自動切替はしない。

## 評価設計

`task` で `basic`（属性中心、機能7項目）または `advanced`（複合キー・比較ポリシー・リソース/enum・要素とキーの書式・Path上書き、機能8項目）を選択する。各課題に属性チェックを1項目追加し、両課題の正の対照を決定的CIで検証する。advancedのリソースと公開リソースクラスは合成fixtureとして固定し、その契約のみ両群に提示する。各実行では選択した課題のみ生成し、AI呼び出し数を増やさない。

task.txt の合成データと固定facadeを用い、推奨方式を指定せずコードを一回だけ生成。候補に型名と利用目的は提示するが、属性名・実装・採点コードは提示しない。対照群は課題のみ、実験群は課題＋実nupkgから抽出したSKILL.mdと課題に必要な機能別リファレンスのみを同じプロンプトへ追加。basicは共通API・Source Generator・比較設定・結果・投影・表示、advancedは加えて多言語化。対象課題はNative AOTを要求するためReflectionの詳細は添付しない。両群ともパッケージの実コード・XML IntelliSense・Web・開発履歴・採点器は参照できない。これは選択済みSkill資料の説明内容の効果を比較する一回生成試験であり、エージェントによる参照先の選択・段階的読み込み・自動Skill発見・パッケージDLLの対話的調査の評価ではない。将来は共通の公開APIメタデータを両群に与える別条件も比較可能。

生成した初稿をそのまま保存し、別ジョブで正の対照Reference.csが全チェックを通過した後にScore.csで採点する。初回コンパイル、機能7項目、宣言的属性1項目、Linux x64 Native AOTのpublish/runを区別。属性チェックは指定属性の存在を調べるもので、不要BuilderやAPI呼び出しの完全な意味解析ではない。basicには多言語リソースや複合キーを含めない。advancedでは別課題としてこれらを検証する。独立性・信頼性の改善後に追加課題とRoslyn意味解析を検討する。

失敗・欠損は予定した試行数の分母から除外しない。集計は小規模試験であり統計的優位性の証明ではない。生成秒数はCLI wall time、トークン消費や課金額ではない。

## 安全性と制約

- 生成ジョブはリポジトリをcheckoutせず、GitHub標準tokenのCopilot requests権限に限定し、MCP・shell・ファイル操作なし。新規CLIホーム、非対話、session同期なし。
- 採点ジョブにはCopilot tokenを渡さない。固定の信頼済みcsprojで先に依存をrestoreし、モデル生成コードのbuildと実行はDocker内のno-network、read-only root、cap-drop、no-new-privileges、資源・時間制限下。入力と採点器はread-only。モデル出力のcsproj/scriptは採用しない。完全な悪意あるコードに対する防御や不正な採点出力の証明ではない。
- nupkgをArtifactへアップロードしない。既に公開されているSkill文書、合成課題、合成コード、評価結果のみ短期Artifact。実機データ・秘密情報は投入しない。
- CLI版とSDK環境を記録し、認証実験の成功版に固定してから比較を開始する。正の対照は全8項目とAOTがCI 48328573439で成功。初回pilot 48329012617は指定gpt-5.3-codexが利用不可のため両群生成前に失敗。認証は成功済み。正の対照が合格した後にのみAIを呼び出す。通常の決定的品質ゲート・安定版リリース承認は維持。
