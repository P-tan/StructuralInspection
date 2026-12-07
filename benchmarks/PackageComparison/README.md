# v1.0.0 / v2 パッケージ性能比較

旧Eager実装との比較とは別に、公開済みv1.0.0のnupkg（タグcommit 9a025fb0b71cbdc3ebdee65015ed226f934a1693、SHA-256 1f2943d643adedc8516e7dc7b43439966787f24244050721be62bdb46854bd49）を取得し、今回packしたv2と比較する。パッケージを改変せず、実際の同梱Generatorを使用する。

## 実行

リポジトリルートで現行バージョンをRelease packしてartifactsへ出力後、`bash benchmarks/PackageComparison/run.sh 2.0.0-alpha.1`を実行する（Linux、.NET 10、認証済みgh、ValueCollections Feedへのread権限が必要）。性能監査PRのCIでも実行し、package-benchmark Artifactとsummaryに記録する。

## 測定条件

- 4096要素の位置・単一キー照合、変更なし・先頭・末尾・全件変更、深度64の再帰構造。
- Any、全列挙、ImmutableArrayへの実体化、Inspect。件数を測定前に検証する。
- v2の既定Generator、設定付きGenerator、Reflection、2成分複合キーを区別。Optionsキャッシュのwarm経路と、新規Options構築・Plan解決を含む小規模Anyを測定する。後者はプロセス初回JITの測定ではない。
- 各操作は30回のwarmup、校正済み5ラウンドの中央値（µs、スレッドローカル割り当てbyte）。v1とv2は同一runnerの独立プロセスで順に実行する。プロセス間のJIT・負荷の変動は残る。
- クリーンReleaseビルド実時間、生成ソース総バイト数、Consumer DLLサイズも記録。ビルド時間は単回であり、v2 Consumerは追加の測定経路を含むため、純粋なGenerator時間・コードサイズを単独で示す値ではない。生成ソースは同じモデルに対する比較を意図する。

共有CI runnerでの探索的測定であり、絶対レイテンシや統計的有意性を保証しない。性能を正しさの時間閾値として扱わない。測定結果をレビューし、必要なら最適化を別途実施する。
