# 投影と論理比較の測定

## #305 変更行の投影

[基準 830d391](https://github.com/P-tan/StructuralInspection/commit/830d391) と [実装 34bc22d](https://github.com/P-tan/StructuralInspection/commit/34bc22d) の [全 48 条件の結果](projection.md)。[再現手順](https://github.com/P-tan/StructuralInspection/blob/34bc22d/benchmarks/V4PairedComparison/README.md) の `bash benchmarks/V4PairedComparison/run.sh --projection` を使用。Linux x64、SDK 11.0.101、.NET 10.0.16、共有環境でローカル実行。時刻や負荷で時間は変動する。割当量は比較作成から表示行の全列挙までの 1 操作あたりの値。保持メモリは計測していない。

4,096 件中 1 件に変更があったとき、生成経路の 4 行だけの表示は 11,695,272 B から 449,064 B、全体の表示は 32,436,344 B から 23,812,952 B に減った。全変更時に変更行だけを表示する条件でも 29,388,744 B から 19,536,320 B に減った。全件表示のコストは残る。無変更での変更のみ投影は従来から枝刈りが効き、割当量はほぼ変わらない。

## #307 全行の論理比較

[34bc22d と 2763c7c の比較](All/README.md) に、型付き列を利用した場合の実測と、帳票の時間警告の調査を記録した。

## #306 と #308 の統合結果

[変更前 830d391](https://github.com/P-tan/StructuralInspection/commit/830d391) と [統合後 d5d7a58](https://github.com/P-tan/StructuralInspection/commit/d5d7a58) を同一環境でローカル測定した。変更前・変更後の欄は実行順を変えた 2 プロセスの中央値の範囲。MB は 10 進。投影は生成経路で測った値。行数はキー付きの 4,096 件で、帳票のみ 128 件。

| 操作 | 変更前 ms | 変更後 ms | 変更前 MB | 変更後 MB |
|---|---:|---:|---:|---:|
| 1 件変更、変更のみ 4 行表示 | 8.21〜8.58 | 1.11〜1.37 | 11.70 | 0.45 |
| 1 件変更、全 12,290 行表示 | 57.67〜58.21 | 24.68〜25.39 | 32.44 | 23.81 |
| All で 1 列選択、全件変更 | 10.60〜18.11 | 1.96〜2.28 | 16.36〜16.63 | 2.09 |
| 計算列の帳票を Markdown と HTML に出力 | 8.13〜8.90 | 11.03〜12.13 | 4.34 | 3.91〜3.92 |

[投影全件](final-projection.md) と [通常の性能監査](final-paired.md)。無変更時は変動に対して時間差が小さい。帳票の時間警告は統合後も通常監査で再現した。[追加試験](final-report.txt) で 4 回ずつ測った中央値は単独 13.73 → 10.54 ms、単独で 128 回追加予熱 3.05 → 3.16 ms、単独で段階的コンパイル無効 10.60 → 5.72 ms、全条件の後で帳票を 128 回追加予熱 3.18 → 2.38 ms。条件で方向が変わるため、帳票について安定した高速化は主張しない。実運用で同じ順序で呼ぶ場合は再確認する。

統合後のリポジトリのルートで以下を実行する。

```sh
export BASELINE_COMMIT=830d3913e2ad13db112bfc127b85d25947da5d5a
bash benchmarks/V4PairedComparison/run.sh --projection
bash benchmarks/V4PairedComparison/run.sh --release
```

[追加試験の手順](All/README.md#追加試験の再現) は検証ブランチで上記の BASELINE_COMMIT に加え、`export CANDIDATE_COMMIT=d5d7a586904be749d18095d0323ac3f8adf465eb` を指定する。製品の CI や警告の閾値は変更していない。
