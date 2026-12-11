# 機能選択・段階的開示のシナリオレビュー

対象: main 5456e7d（#127の再構成後）。現行の会話で開発に関与したChatGPTが、Skillの目的・リンク・機能別の利用契約を参照して評価した。独立ブラインド評価ではない。以下はレビュー判定であり、AIの実ファイル読み込み選択のログや成功率ではない。

| シナリオ | 選択する機能 | 必要な詳細 |
|---|---|---|
| 既存の等値判定で十分・単純な値比較 | 導入不要 | なし |
| モデルを編集可能、保存前の構造的な変更有無 | 生成、Compare.HasChanges | source-generator |
| モデルに属性を付けられず、JIT環境で差分取得 | Reflection、Compare.Changes | reflection |
| 同じ要素型の複数コレクションに異なる照合キー | メンバースコープの Elements.KeyBy / Positional | inspection |
| 取得済み元ツリーから値・相対Pathを抽出 | EnumerateScalars / TryGetNode | results |
| 比較結果から表示のみ除外、Flatten、左右別の表示 | Project / ProjectionOptions | projection |
| 元値を維持した桁丸め、表示衝突通知、Path別再書式 | GetChangeDisplay / PresentationOptions | presentation |
| 数値カルチャと表示言語を独立指定、enum翻訳 | PresentationContext / PresentationResource | localization |
| 可変オブジェクト監視、パッチ適用、永続化そのもの | 対象外 | なし |
| 生成時のSI診断 | 診断に従い該当設定を修正 | diagnostics と対象機能 |

レビューで見つかった改善点:
- 既存の等値判定で十分な場合の導入不要と、構造的な変更の有無を Compare.HasChanges で調べたい場合の違いを明確化。
- 取得済み InspectionNode / Comparison に対する処理は実行経路の再選択や再比較が不要と明示。
- 細かな使い方は機能別に独立しており、全ファイルを読む必要はない。例に含まれる他機能を利用する場合のみリンク先を参照する。

## 実装評価

ReflectionScenario.cs は既存の配布サンプルとは別の合成課題に対し、Skillの記述を参照して作成したコード。属性なしモデル、コレクションスコープ限定の複合キー、別の同型要素コレクションの位置比較、大小文字無視、比較除外と表示のみ非表示、型付きパス検索、投影後の表示位置、表示衝突、Path単位の書式上書き、比較結果再利用を組み合わせる。eng/validate.pyで実NuGetを使用する独立Consumerとしてnet10.0/net11.0で警告エラー扱いのコンパイルと実行を検証する。結果は当該PRのCIログで確認する。ReflectionはNative AOT保証外なのでこの課題ではAOTを要求しない。

## 独立AI試験の制約

旧SkillのCLI既定モデルでの1回ずつの比較（#119、8/8対0/8）は、新Skillの段階的開示を評価したものではない。現GITHUB_TOKENではLuna選択不可・モデル一覧空で費用を確定できないため、追加の課金不明な推論は開始しない。別コンテキストでのモデルによる参照ファイルの自律選択、初稿生成の成功率、使用トークンの削減率は未測定。選択済み資料を投入する既存のmanual評価Harnessも、自律的な参照選択そのものは測定しない。
