# v3.0.0 / v4 同一runner性能監査

基準は公開済みv3.0.0タグのコミット df30e847e83b625880810cf7da89ccc991d2a375。タグを更新せず、固定ソースから現行と同じSDKで独立Consumerを構築する。実パッケージそのものの比較ではない。製品・GeneratorのProjectReferenceを利用し、配布やnupkgのアップロードは行わない。

`bash benchmarks/V4PairedComparison/run.sh`（Linux / .NET 10・11 SDK、Git履歴あり）。

- N=4096/16384、Scalar位置照合・キー付き行、変更なし・先頭・末尾・全変更、生成/Reflection。
- v3直接Diff.Any()/全列挙とv4 CompareStructure.HasChanges/Changes、両バージョンの比較結果の全列挙・同一結果再列挙・全体Projection・Inspect全走査を分ける。比較件数を事前検証する。
- 5ラウンド中央値、校正済み反復、独立プロセスABBA/BAAB。実行時間とスレッド割当を保存する。保持ヒープは別監査。共有runnerノイズは残る。
- 旧Eager基準との比較と混同しない。短絡評価と全差分取得は用途が異なる。性能閾値は測定結果と実用ケースから決定し、現時点では計測完走と正当性を確認する。

## v4内部最適化の前後比較

PRではbase commitをV4 API基準として同一ランナーの前後比較を実施する。手動実行ではbaseline_commit未指定時に固定v3.0.0、指定時にそのv4コミットを基準とする。ローカルではBASELINE_COMMIT=<SHA> BASELINE_GENERATION=V4 を指定可能。出力のv4-baselineは旧v4でありv3ではない。元のv3/v4測定記録を上書きしない。基準コミットの API に応じ、基準側の一時的な利用コードで `CompareStructure` を `Compare` に、`ElementSelector` を `RepeatBinding` にそれぞれ置き換える。

## 公開前の回帰検出

`bash benchmarks/V4PairedComparison/run.sh --release` で、最適化前の v4（6a88f2b）と作業ツリーを比べる。再現にはクリーンな作業ツリーを使う。更新した基準で調べる場合は `BASELINE_COMMIT` にこの API を持つ v4 のコミットを指定する。GitHub Actions では対象 PR の base、手動実行時は指定した v4 の SHA を使う。手動で指定を省略すると、公開前の検出は 6a88f2b、従来の詳細測定は v3.0.0 を基準とする。

- .NET 10 の生成経路で、基準・候補・候補・基準の順に別プロセスで実行。各値はウォームアップと反復回数の調整後の 7 ラウンドの中央値。表の各セルは独立した 2 回の値。割当は現在のスレッドの 1 操作あたりのバイト数であり、GC 後の保持量は含まない。
- 4,096 行のキー付き比較を無変更・全変更・差分再列挙で測る。ByKey と Where は末尾 1 行、All は 4,096 行を選択し、毎回新たに比較して全差分を列挙する。report-128 は 128 行の計算列を動的に追加した選択を使い、全行を変更して比較、投影、Markdown と HTML 出力をまとめて測る。定義構築と Prepare は除く。
- 候補の速い方でも基準の遅い方を 20% かつ 5 µs 超過、または候補の少ない方でも基準の多い方を 5% かつ 1,024 B 超過すると警告する。共有環境の変動や微小差を抑えるための調査目安であり、合否基準ではない。欠測、重複、想定外の件数や出力は測定失敗として扱う。
- 警告が出たら他の負荷を避けて再実行し、両回の値・対象コミット・原因・採否を [#125](https://github.com/P-tan/StructuralInspection/issues/125) に記録する。警告がなくても実時間のばらつきが大きい場合は高速化を断定しない。
