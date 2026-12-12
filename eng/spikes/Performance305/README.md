# 投影と論理比較の測定

## #305 変更行の投影

[基準 830d391](https://github.com/P-tan/StructuralInspection/commit/830d391) と [実装 34bc22d](https://github.com/P-tan/StructuralInspection/commit/34bc22d) の [全 48 条件の結果](projection.md)。[再現手順](https://github.com/P-tan/StructuralInspection/blob/34bc22d/benchmarks/V4PairedComparison/README.md) の `bash benchmarks/V4PairedComparison/run.sh --projection` を使用。Linux x64、SDK 11.0.101、.NET 10.0.16、共有環境でローカル実行。時刻や負荷で時間は変動する。割当量は比較作成から表示行の全列挙までの 1 操作あたりの値。保持メモリは計測していない。

4,096 件中 1 件に変更があったとき、生成経路の 4 行だけの表示は 11,695,272 B から 449,064 B、全体の表示は 32,436,344 B から 23,812,952 B に減った。全変更時に変更行だけを表示する条件でも 29,388,744 B から 19,536,320 B に減った。全件表示のコストは残る。無変更での変更のみ投影は従来から枝刈りが効き、割当量はほぼ変わらない。
