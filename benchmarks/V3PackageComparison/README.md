> 配布方針変更（2026-12-09）：本Harnessは公開CIから切り離した。非公開保管の基準nupkgを第2引数に指定し、信頼できるローカル環境で `bash benchmarks/V3PackageComparison/run.sh VERSION /private/StructuralInspection.2.0.0.nupkg` を実行する。基準SHA-256は固定して検証する。以下は過去の測定記録。

# v2.0.0 / v3 実パッケージ性能比較

公開済み v2.0.0 の nupkg (SHA-256: f43932527ab13d9bb4c709b9a36967d11bc77926438f36976a217d4f55e336a3) と現在の CI pack を比較する。両者の実際の同梱 Generator を使用し、独立した consumer・プロセスで測定する。旧 Eager 実装との比較および v1/v2 監査は別のまま維持する。

`bash benchmarks/V3PackageComparison/run.sh 3.0.0-alpha.1` (Linux、.NET 10 SDK、認証済み gh、ValueCollections feed read 権限、事前の Release pack が必要)。

同じ runner、4096 / 16384 要素、位置/キー、変更なし/先頭/末尾/全件、生成既定/明示型付き既定 Equality/Reflection/複合キー、深度64、Any/Enumerate/Full/Inspect。両世代の件数を計測前に照合する。各操作は warmup 30 回と校正済み5ラウンドの中央値。実パッケージの生成ソースサイズ、consumer DLL サイズ、ビルド時間、割り当ても記録する。サイズ間で世代の実行順を反転し、独立 Inspect は ABBA。時間閾値による合否判定は設けず、正当性と測定の完走を必須にする。

比較用モデルには Presentation/Projection 公開 API を含めない。部分・全・反復表示や保持メモリの監査は別途 #105 で追加する。共有 runner のノイズやプロセス間差は残る。v2 の 2 成分 Key と v3 KeyBy の設定方法は異なるが同じタプルキーを計算する。結果は CI Artifact / summary に保存し、重大な退行の有無を判断する。
