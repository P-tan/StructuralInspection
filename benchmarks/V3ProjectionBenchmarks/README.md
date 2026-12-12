# v3 比較表示の性能計測

公開 CompareStructure / Projection / Presentation APIを利用する測定ハーネス。4,096 / 16,384件、先頭一件または全件変更。CompareStructure、全体/変更のみの Projection、全体 Projection 生成から最初の Scalar へのアクセス、作成済み Projection の走査・再書式化を区別する。時間とスレッドローカル割り当ての5ラウンド中央値。元ノード・差分件数を照合する。

保持メモリは別の測定ループで、元入力・元スナップショット・比較結果を生存させた状態で独立した結果を生成し、前後の強制GC後の管理ヒープ差分を3回測定した中央値とする。スナップショットペア、元スナップショットを保持したCompareStructure、元比較結果を保持した全体/変更のみProjectionの増分を分離する。非管理領域・ピークメモリは含まない。GCの揺らぎや共有キャッシュを含む概算であり、値が小さい場合は測定誤差の影響を受ける。割り当て総量とは別指標。時間・メモリの一律閾値による合否判定は行わない。

`dotnet run --project benchmarks/V3ProjectionBenchmarks/V3ProjectionBenchmarks.csproj -c Release -warnaserror`

幅16/64のScalarメンバーを持つObject、深さ4/16の非循環の宣言型チェーン（Leaf含むPath深さ5/17）について、末尾1件変更で直接Diff・Inspect・CompareStructure・全体/差分Projection・再書式化を計測する。実際の差分と投影行数を照合する。CIで生成ソースのファイル別サイズと合計を記録する（ILサイズ・実行コードサイズではない）。
