# 開発版の初見利用検査

対象は #291 の開発版 4.0.0-alpha.1、3a7cc44f40b2a2449598b0d8ab03b31ff51bbd9b。安定版の評価は公開直前に再実施する。

- パッケージの SHA-256 は `a1fd0856ab836379a7fd824d61fab242bd168465a3fddd4b503a7e00dc3a6486`。パッケージ本体は保存対象外。
- [初稿](Program.cs)の SHA-256 は `79e6c0453bc48ca4bd3e761b36d3b80988d962c7144e36ae38610cf9d9c866bd`。
- [手順](../../README.md) に従って、履歴を共有しない Codex の新規エージェント 1 件に版と抽出先を提示した。厳密なモデル識別子は未確認。参照したのは課題、同梱 SKILL.md、references の entrypoints.md、results.md、projection.md、source-generator.md の保存の説明。
- 保存媒体を介さず Export の結果を Restore に渡した。副作用のない計算結果を維持するため、テスト用の呼び出し回数だけを入力の参照別に数えた。API の修正指示なし。
- 初稿をレビュー後、そのまま新規キャッシュ・ローカル候補のみの NuGet 構成でビルドした。Nullable と ImplicitUsings を有効にし、警告をエラーとして扱った。.NET 10 / 11 とも初回ビルドで警告とエラーは 0 件。両方で送液量 40 → 42 の変更 1 件、変更と投影行の両方から volume の逆引き、左右各 1 回の計算、Noise だけの変更 0 件を検査し成功した。
