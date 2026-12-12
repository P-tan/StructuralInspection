# v4 公開前の競合比較

ピーク ID で照合する分析データを使い、同じ変更を検出できる場合の時間と割当量、照合規則が異なる場合の出力を調べた。検証対象は [StructuralInspection の製品コード c11da75](https://github.com/P-tan/StructuralInspection/commit/c11da75) と下記 4 パッケージ。競合への参照は[比較用プロジェクト](../benchmarks/CompetitorComparison/CompetitorComparison.csproj)に限定した。

## 選定の目安

- 変更の検出に加えて**行の並べ替え**を追跡し、**比較済みの結果を使って別の言語で再表示**したり、**保存した選択に従って計算列まで比較**したりする用途には StructuralInspection が適する。[装置ごとの列の追加](../examples/DynamicReport/Program.cs)と[差分から設定へ戻る例](../examples/ReportReview/Program.cs)で一連の操作を確認できる。
- 順序を無視したキー付き変更の取得だけなら、SmartObjectDiffKit と ObjectDiff.Net も候補になる。特に変更が多い場合には、下の全件取得の時間と割当量が選定材料になる。
- CompareNETObjects には数値精度や比較打ち切り件数の指定がある。異なる型同士の比較や、表示値の解決を含む階層的な差分には aqua-graphcompare が候補になる。
- 多次元配列の形状だけを変えた試験では、差分を報告した製品はなかった。StructuralInspection でも[座標や shape の定義](https://github.com/P-tan/StructuralInspection/issues/47)は未解決。

## 機能の実測

[実行コード](../benchmarks/CompetitorComparison/Program.cs)の各入力に対するネイティブな変更の件数。SI は生成経路と明示的 Reflection で同数。例外や 0 件も記録した。件数だけでは変更の意味や情報量の一致は判定できない。

| 入力 | SI v4 | CompareNETObjects | SmartObjectDiffKit | ObjectDiff.Net | aqua-graphcompare |
|---|---:|---:|---:|---:|---:|
| 先頭行の ID 73、面積 10 → 20 | 1 | 1 | 1 | 1 | 1 |
| 変更前だけ同じ ID が 2 行 | 例外 | 5 | 1 | 例外 | 3 |
| ID 列 1,2,3 → 3,1,2 | 1 | 0 | 0 | 0 | 0 |
| 1,2,3 → 3,1,4 と ID 3 の値変更 | 4 | 3 | 3 | 3 | 7 |
| 空配列 → 1 行 | 1 | 4 | 1 | 1 | 3 |
| 子プロパティの値 1 → 2 | 1 | 1 | 1 | 1 | 1 |
| 親 null → 子を持つ親 | 1 | 1 | 1 | 1 | 1 |
| 辞書に値 null のキーを追加 | 1 | 1 | 1 | 1 | 1 |
| 同じ辞書キーの値 null → 0 | 1 | 1 | 1 | 1 | 3 |
| 1×2 の int 配列の 1 要素を変更 | 非対応 | 2 | 1 | 1 | 0 |
| 要素列を保ち 1×2 → 2×1 | 非対応 | 0 | 0 | 0 | 0 |

- 位置 0 の変更は、どの実装でもキー 73 と Area を識別できた。重複 ID は SI で ArgumentException、ObjectDiff.Net で ObjectDiffException。重複を許容する入力では、出力にどの行が残るか事前確認が必要になる。
- 複合変更に対する SI の内訳は ID 2 の削除、ID 3 の値変更、ID 4 の追加、共通キーの並べ替え。aqua は削除・追加の各行を 3 メンバーに展開した。SmartObjectDiffKit の削除パスは ID 2 に対し `Peaks[1]`。CompareNETObjects の空配列からの追加には Count、Length、LongLength が含まれた。
- 多次元配列は SI の Reflection で NotSupportedException。競合の 0 件は今回の入力とキー照合用の設定での結果。たとえば CompareNETObjects では IgnoreCollectionOrder を有効にした。他の設定や全モデルで同様になるかは未確認。

## 公開契約と利用上の違い

以下は SI の[利用ガイド](usage.md)、テストと、各パッケージの同梱 README・XML による確認。「未確認」には追加コードや別の設定で実現できる可能性がある。

| 観点 | SI v4 | [CompareNETObjects 4.84.0](https://www.nuget.org/packages/CompareNETObjects/4.84.0) | [SmartObjectDiffKit 1.0.1](https://www.nuget.org/packages/SmartObjectDiffKit/1.0.1) | [ObjectDiff.Net 0.3.0](https://www.nuget.org/packages/ObjectDiff.Net/0.3.0) | [aqua-graphcompare 1.4.0](https://www.nuget.org/packages/aqua-graphcompare/1.4.0) |
|---|---|---|---|---|---|
| キー指定 | InspectionKey / KeyBy、[複合キー](../tests/StructuralInspection.Tests/ComputedKeyTests.cs) | CollectionMatchingSpec にプロパティ名の配列 | DiffKey | MatchCollectionElementsByKey で型ごとに指定 | ObjectKey |
| 比較の調整 | 型・メンバー・論理項目の比較規則 | CustomComparers、DoublePrecision、DecimalPrecision | DiffIgnore、IgnoreCollectionOrder | UseComparer、IgnoreMember、MaxDepth、キー未指定の列で LCS | 比較プロパティ・マッパーの差し替え、異なる型の照合 |
| 結果の利用 | 単一ツリー、型付き変更、投影行、列定義への逆引き | Differences、MaxDifferences で打ち切り | Differences、DiffOrder | Changes、Path と Kind、旧値と新値 | 階層とフラットな Deltas、Breadcrumb |
| 表示と出力 | 明示的な Culture と UICulture、リソース、Markdown / HTML | CSV / HTML | DiffDisplayName の固定名、JSON / XML / Markdown / HTML / CSV など | 監査ログ用のパスと値 | 説明・オブジェクト・値の表示プロバイダー |
| 循環参照 | 非循環の入力が前提 | 未確認 | 循環検出を明記 | 同じ参照対の再帰を停止 | 未確認 |
| Native AOT | [生成経路の実パッケージで確認](v4-release-review.md) | 未確認 | 未確認 | 既定の Reflection では保証なし | 未確認 |

SI は[取得済みのツリーの翻訳](../tests/StructuralInspection.Tests/LocalizationTests.cs)、[複数言語での並行表示](../tests/StructuralInspection.Tests/V3FlattenLocalizationTests.cs)、[数値書式と UI 言語の分離](../tests/StructuralInspection.Tests/V4FieldPresentationTests.cs)を個別に検証している。競合で同じ結果を再比較せずに 3 言語で表示できるか、同等の投影・帳票を作るための追加実装量と所要時間は未測定。表示名や出力形式の対応だけでこの用途の優劣は判定できない。

## 同じ値変更を検出する場合の性能

各セルは **所要時間 ms / 割当量 MB**（10 進）。2 プロセスの中央値の小さい方から大きい方までを示し、丸めて同値のときは 1 値で示す。128、1,024、4,096 行の [全 160 条件とバッチの最小・最大値](../benchmarks/CompetitorComparison/v4-measurements.csv) には µs とバイト単位で収録した。

### 4,096 行の全差分取得

| 実装 | 無変更 | 410 件変更 | 全変更 |
|---|---:|---:|---:|
| SI 生成 | 1.39–2.56 / 0.65 | 1.54–1.60 / 1.05 | 2.86–3.37 / 3.20 |
| SI Reflection | 1.33–1.39 / 0.65 | 1.55 / 1.03 | 2.71–5.10 / 2.94 |
| CompareNETObjects | 23.28–23.32 / 17.21 | 22.36–35.40 / 17.29 | 22.80–25.00 / 18.02 |
| SmartObjectDiffKit | 1.75–2.45 / 2.21 | 1.96–1.98 / 2.27 | 2.11–2.14 / 2.80 |
| ObjectDiff.Net | 2.41–2.43 / 3.19 | 2.41–2.45 / 3.22 | 2.70–2.75 / 3.45 |

### 4,096 行の変更の有無

| 実装 | 無変更 | 先頭だけ変更 | 末尾だけ変更 |
|---|---:|---:|---:|
| SI 生成 | 1.71–1.99 / 0.65 | 0.21 / 0.33 | 1.32–1.37 / 0.65 |
| SI Reflection | 1.31–1.34 / 0.65 | 0.21 / 0.33 | 1.34–1.38 / 0.65 |
| CompareNETObjects | 22.35–22.47 / 17.21 | 4.05–4.20 / 5.51 | 22.61–23.05 / 17.20 |
| SmartObjectDiffKit | 1.73–1.97 / 2.21 | 1.72–1.90 / 2.21 | 1.75–1.77 / 2.21 |
| ObjectDiff.Net | 2.37–2.54 / 3.19 | 2.37–2.43 / 3.19 | 2.41–2.48 / 3.19 |

### 128 行の全差分取得

| 実装 | 無変更 | 全変更 |
|---|---:|---:|
| SI 生成 | 0.13–0.21 / 0.03 | 0.08 / 0.11 |
| SI Reflection | 0.05–0.17 / 0.03 | 0.08 / 0.10 |
| CompareNETObjects | 1.27–1.60 / 0.63 | 0.39–0.41 / 0.56 |
| SmartObjectDiffKit | 0.21–0.23 / 0.07 | 0.06–0.07 / 0.09 |
| ObjectDiff.Net | 0.14–0.26 / 0.09 | 0.06–0.07 / 0.10 |
| aqua-graphcompare | 78.26–82.56 / 56.73–56.75 | 74.01–78.33 / 56.75–56.76 |

### 読み取りと改善の優先度

- キー付き 4,096 行で変更がない場合と 410 件変更の場合、SI は今回測定した各競合より少ない割当で全件を取得できた。先頭だけ変更したときの存在判定は両経路で約 0.21 ms だった。キー索引の作成があるため先頭の 1 行だけを読むコストとは異なる。
- 全件変更では、SmartObjectDiffKit が SI の両経路より短い時間、少ない割当で取得した。ObjectDiff.Net の全件取得も SI の生成経路より短い時間だった。高密度の変更を初めて取り出す際の割当と実行時間は [#125](https://github.com/P-tan/StructuralInspection/issues/125) の改善対象に残す。
- 生成と Reflection の計測範囲には重なりがある。初期の 128 行試験や一部の 4,096 行試験にはプロセス間の変動もあり、単一測定やわずかな差から恒常的な順位は判断できない。

## 測定条件と再現手順

- Debian 13、Intel Xeon Platinum 8573C、x64、実行環境から見える CPU は 4、SDK 11.0.101、.NET 10.0.16、Release。共有環境でのローカル実測。信頼区間や製品の性能保証を示すものではない。
- 同じ順序・同じキーを持つ別々の入力を作成。各行は int 型の Id、Area、Channel で構成し、Id で照合した。ID は 10,000 からの連番で元位置とは異なる。Area の符号を変更し、変更なし、先頭のみ、末尾のみ、10 行ごと、全件の 5 条件で測定。計測前に変更件数、Area とキー、旧値と新値、重複、存在判定を照合した。CompareNETObjects ではアダプターが Modified のラベルを補う。aqua は Breadcrumb の元オブジェクトからキーを取得した。
- Full は SI で `Compare(...).Changes.ToArray()`、競合で各比較結果の取得。Any は SI で HasChanges、CompareNETObjects は MaxDifferences を 1 に設定、他は結果の等価フラグを参照した。Any の割当には共通計測コードでの bool のボックス化を含む。結果の具体的な型や情報量、内部での打ち切りの有無は異なる。
- 取得設定を再利用し、入力・設定の作成、出力の正規化・検証は計測外。順方向とライブラリの実行順を反転した別プロセスで各 5 バッチの中央値を採用した。割当は現スレッドのマネージド割当量。コールド起動、GC 後の保持量、投影・レンダリングを含む総時間は対象外。CSV の Forward と Reverse がこの 2 回に対応し、MedianUs・MinUs・MaxUs はバッチの代表値と範囲、AllocatedBytes は 1 操作あたりの割当量の中央値を示す。
- aqua は[過去の 1,024 行での割当](../benchmarks/CompetitorComparison/aqua-initial-results.md)が 1 操作あたり約 3.55 GB であり、今回の反復は 128 行に制限した。

```sh
cd benchmarks/CompetitorComparison
dotnet build -c Release -warnaserror
dotnet run -c Release --no-build -- --features-only
dotnet run -c Release --no-build
dotnet run -c Release --no-build -- --reverse
```

[GitHub Actions](../.github/workflows/competitor-comparison.yml) では v3.0.0 のソースも別の利用側プロジェクトで実行する。[同じコミットでの CI](https://github.com/P-tan/StructuralInspection/actions/runs/48923477176) は完了し成功した。上表はローカルで測定した値。[v3 からの移行と測定範囲](v4-release-review.md)を参照。
