# v3 比較表示の性能計測

内部 Compare / Projection / Presentation の暫定ハーネス。既存のテスト専用 friend assembly を利用するため、公開 API を増やさない。

4,096 / 16,384 件、先頭一件または全件変更。Compare、全体/変更のみの Projection、全体 Projection 生成から最初の Scalar へのアクセス、作成済み Projection の走査・再書式化を区別する。時間とスレッドローカル割り当ての5ラウンド中央値。元ノード・差分件数を照合し、計測完走を確認する。時間閾値による合否判定なし。保持メモリと公開 API 確定後の実パッケージ表示性能は別途監査する。

`dotnet run --project benchmarks/V3ProjectionBenchmarks/V3ProjectionBenchmarks.csproj -c Release -warnaserror`
