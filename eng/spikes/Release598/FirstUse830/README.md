# 4.0.0-alpha.1 の独立評価

[製品ソース 830d391](https://github.com/P-tan/StructuralInspection/commit/830d3913e2ad13db112bfc127b85d25947da5d5a) のクリーンな作業ツリーで Release ビルド、pack と `eng/validate.py --package` を実行した。SDK 11.0.101、テスト用の ValueCollections はクラウド内のフィードから復元。生成したパッケージの SHA-256 は `75694d8449d1b9100c7fb6869e036becce4e2051fa2c5de4c6a4cc8382883356`。配布なし。

`eng/skill_trial.py` で抽出した課題と同梱 Skill を新規セッションに提示した。モデルの厳密なビルド番号は不明。課題、SKILL.md、references の results、entrypoints、projection、source-generator の保存手順を参照。保存媒体を要求しない課題のため、JSON への変換を省き、FieldSelectionSnapshot を直接復元した。

[初稿](Program.cs) の SHA-256 は `891abd4ca9cffb5421e7c6ec9b16c62f978fd83bd5c4265c38307545928228e2`。内容の確認後、初稿を変更せず、資格情報なし、空のパッケージキャッシュ、上記のローカルパッケージだけを使い [First.csproj](First.csproj) をビルドした。警告・エラーは 0。net10.0 と net11.0 の両方で次の条件を実行時に検証した。

- 固定 ID は volume、表示名は送液量。選択を保存し、復元後に比較した。
- 送液量は 40 から 42 へ変化し、差分が 1 件。差分と投影行の両方から同じ項目を特定できた。
- 参照で入力を識別し、計算は左右各 1 回と確認した。Noise だけの変更は 0 件。

この結果は開発版の 1 試行。公開直前に安定版のパッケージで再検証する。
