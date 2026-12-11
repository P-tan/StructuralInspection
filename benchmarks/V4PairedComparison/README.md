# v3.0.0 / v4 同一runner性能監査

基準は公開済みv3.0.0タグのコミット df30e847e83b625880810cf7da89ccc991d2a375。タグを更新せず、固定ソースから現行と同じSDKで独立Consumerを構築する。実パッケージそのものの比較ではない。製品・GeneratorのProjectReferenceを利用し、配布やnupkgのアップロードは行わない。

`bash benchmarks/V4PairedComparison/run.sh`（Linux / .NET 10・11 SDK、Git履歴あり）。

- N=4096/16384、Scalar位置照合・キー付き行、変更なし・先頭・末尾・全変更、生成/Reflection。
- v3直接Diff.Any()/全列挙とv4 Compare.HasChanges/Changes、v3/v4のCompare全列挙・同一結果再列挙・全体Projection・Inspect全走査を分ける。比較件数を事前検証する。
- 5ラウンド中央値、校正済み反復、独立プロセスABBA/BAAB。実行時間とスレッド割当を保存する。保持ヒープは別監査。共有runnerノイズは残る。
- 旧Eager基準との比較と混同しない。短絡評価と全差分取得は用途が異なる。性能閾値は測定結果と実用ケースから決定し、現時点では計測完走と正当性を確認する。

## v4内部最適化の前後比較

PRではbase commitをV4 API基準として同一ランナーの前後比較を実施する。手動実行ではbaseline_commit未指定時に固定v3.0.0、指定時にそのv4コミットを基準とする。ローカルではBASELINE_COMMIT=<SHA> BASELINE_GENERATION=V4 を指定可能。出力のv4-baselineは旧v4でありv3ではない。元のv3/v4測定記録を上書きしない。
