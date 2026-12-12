# 598f3a2 の公開前評価

[候補](https://github.com/P-tan/StructuralInspection/commit/598f3a2618ac300f948e59bfe66e7585debaf319) は 4.0.0-alpha.1。これは検証記録専用ブランチ。製品へマージしない。Linux x64、.NET SDK 11.0.101、.NET 10.0.16 / 11.0.1、4 CPU の共有環境で測定。時間は実行ごとに変動する。

## 選択と比較

- [paired.md](paired.md) は候補で実行した `bash benchmarks/V4PairedComparison/run.sh --release` の結果。固定基準 5ef88a8。7 条件すべてで既存の警告閾値を超えなかった。全変更とキャッシュ済み差分では時間の改善を断言できない。計算列を含む 128 行の帳票は割当が約 5.69 MB から 4.34 MB に減った。[手順と閾値](../../../benchmarks/V4PairedComparison/README.md)。
- [投影の測定コード](Projection/Program.cs) と [正順](projection.md)・[逆順](reverse.md)。別々の 4,096 行でキーは同順、変更は 0 件、先頭の面積のみ、全行。毎回新しい比較で投影行を列挙し、差分数を照合。5 回の予熱後、5 操作ずつ 9 バッチの中央値。µs と実行スレッドの割当 B は各 1 操作あたり。変更 1 件の投影は 4 行でも約 11.70 MB。全体投影の約 32.44 MB より小さいが、疎な変更の投影は最適化余地あり。GC 後の保持量ではない。
- [型付き生成量](../ChainCost/results.txt) は `bash eng/spikes/ChainCost/run.sh` で再現。先頭の SHA ごとに一覧数、キー以外の列数、一覧の深さ、生成ソースの UTF-8 バイト数、モデル DLL のバイト数、公開型・プロパティ数を記録した。1 一覧 10 列では DLL が 10.5 → 11.5 KiB。2 階層 10 一覧 10 列では 23.5 → 56.5 KiB。後者は旧版で内側の項目に型付きアクセスできないため、機能が増えた場合の負担を示す。
- [競合比較の CI](https://github.com/P-tan/StructuralInspection/actions/runs/48960234529)。ローカルの絶対値と倍率、依存関係の固定、再測定手順は [#303](https://github.com/P-tan/StructuralInspection/pull/303) に集約した。

## 同梱 Skill の独立試験

クリーンな候補で Release ビルド後に pack。`python3 eng/skill_trial.py <新規フォルダー>` で取り出した課題と Skill だけを、開発履歴を渡さない新規エージェントに提示。モデルの厳密なビルド番号は不明。課題、SKILL.md、references の results、entrypoints、projection、presentation の表示名部分を参照。保存媒体の実装は不要なので Export の結果を直接 Restore に渡し、検査用カウンターを入力ごとに設置した。

- ローカル nupkg の SHA-256 は `b073bb29c80be5d89d57eca8a2cb1f9d5e22e9af1b2a9921bc66ab2f23b9f6a1`。配布なし。
- [初稿](FirstUse/Program.cs) の SHA-256 は `ace1b4e5794529039ce88e364acc601e7e71c70cab544aae4f00434c4a23d250`。初稿を変更せず別ディレクトリでビルド。両 TFM で警告とエラーが 0 件。volume と送液量、保存復元、40 → 42 の 1 件、変更と投影行からの逆引き、計算は左右各 1 回、Noise のみ 0 件を確認した。安定版公開直前には実際の最終候補で再確認する。

## 隔離した再実行

候補のローカルパッケージだけをソースにした NuGet 設定と空のパッケージキャッシュを使い、FirstUse と Projection のプロジェクトを個別に restore、Release build する。FirstUse は両 TFM で実行。Projection は .NET 10 で `DOTNET_TieredCompilation=0` を設定し、引数なしと `--reverse` の別プロセスで実行する。候補のパッケージを公開する必要はない。

## main 統合後の再確認

[4dbeab1](https://github.com/P-tan/StructuralInspection/commit/4dbeab190af4d571bd3ae97f9930732235c3e7e7) は 598f3a2 から競合の比較資料だけを更新した。4.0.0-alpha.1 をクリーンな作業ツリーから再ビルド。テスト用の ValueCollections はクラウドのローカルフィードから復元した。警告をエラーにして Release ビルドし、pack と `python3 eng/validate.py --package` が成功した。パッケージの SHA-256 は `8eb0dcc4dff7f600cf3fe84367ad116dc349b0b32aab2f20474e64178a1ea142`。

別の初見セッションに課題と同梱 Skill だけを渡した。モデルの厳密なビルド番号は不明。参照先は SKILL.md と references の results、entrypoints、projection、source-generator。保存媒体を使わず FieldSelectionSnapshot を直接復元し、Getter の呼び出し回数は試験のためだけに記録した。

[無修正の初稿](MainFirstUse/Program.cs) の SHA-256 は `7a445cbb5d08020ca7691c69ae3f8580756eb197454c5c9d733c03f5897c601c`。上記の隔離手順で MainFirstUse を実行した。両 TFM で警告 0、エラー 0。固定 ID と表示名、保存復元、差分と投影行からの逆引き、比較結果と計算回数の検査がすべて成功した。

```text
送液量（volume）40 → 42。変更 1 件、左右各 1 回計算。Noise のみの変更は 0 件。
```
