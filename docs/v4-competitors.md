# v4 公開前の競合比較

<!-- versions -->
**SI v4 = StructuralInspection 4.0.0-alpha.1** （[ソース cbd429d](https://github.com/P-tan/StructuralInspection/commit/cbd429dd8a437995c77ec9ce3dee4922de5c90f5)）。比較対象は [CompareNETObjects 4.84.0](https://www.nuget.org/packages/CompareNETObjects/4.84.0)、[SmartObjectDiffKit 1.0.1](https://www.nuget.org/packages/SmartObjectDiffKit/1.0.1)、[ObjectDiff.Net 0.3.0](https://www.nuget.org/packages/ObjectDiff.Net/0.3.0)、[aqua-graphcompare 1.4.0](https://www.nuget.org/packages/aqua-graphcompare/1.4.0)。
<!-- /versions -->

同じピーク ID を追跡し、面積の変更を比べた。**変更の有無を調べる**場合と、**全件の差分を取り出す**場合で結果が変わる。末尾に[再現手順](#測定条件と再現手順)を掲載した。

[機能の星取り表](#機能の星取り表) · [性能早見表](#性能早見表) · [機能の実測](#機能の実測) · [公開契約](#公開契約と利用上の違い) · [詳細な測定値](#同じ値変更を検出する場合の性能)

## 機能の星取り表

**★** 実行して確認　**○** 公開仕様・同梱資料で確認　**×** 今回の設定・入力では要件を満たさない　**？** 未確認

| 要件 | SI v4 | CompareNETObjects | SmartObjectDiffKit | ObjectDiff.Net | aqua-graphcompare |
|---|:---:|:---:|:---:|:---:|:---:|
| ID で行を照合して値の変更を検出 | ★ | ★ | ★ | ★ | ★ |
| 同じ行の並べ替えだけでも通知 | ★ | × | × | × | × |
| 重複 ID を例外で拒否 | ★ | × | × | ★ | × |
| 親が null からオブジェクトに変わったことを検出 | ★ | ★ | ★ | ★ | ★ |
| 辞書に値 null のキーを追加したことを検出 | ★ | ★ | ★ | ★ | ★ |
| 2 次元配列の要素変更を検出 | × | ★ | ★ | ★ | × |
| 配列の形状だけの変更を検出 | × | × | × | × | × |
| Markdown 出力 | ★ | ？ | ○ | ？ | ？ |
| HTML 出力 | ★ | ○ | ○ | ？ | ？ |
| 比較結果を再利用して別言語で表示 | ★ | ？ | ？ | ？ | ？ |
| 循環参照の検出・再帰の停止 | ★（例外） | ？ | ○ | ○ | ？ |
| Native AOT で実行 | ★ | ？ | ？ | ？ | ？ |

★ と ○ は確認方法の違いを表す。順序を無視する設定では、並べ替えを報告しない動作が望ましい場合もある。SI の Native AOT は生成経路の利用例、2 次元配列は Reflection 経路で確認した。循環の検出は、循環グラフの差分まで取得できることを保証しない。競合の表示機能などは未確認の項目があり、星の合計で順位は付けない。

## 性能早見表

**絶対値（SI v4 生成経路に対する倍率）**。同じ列で比較し、時間は小さいほど短く、割当量は小さいほどメモリの割り当てが少ない。例えば **0.50× は半分、2.00× は 2 倍**を表す。Reflection も生成経路を基準とする。

- 最初の 4 列は 4,096 行。先頭変更の列だけは差分の有無を調べ、他は全差分を取得した。最終列は全製品を測った 128 行。
- 正順・逆順の各 5 バッチの中央値を取り、2 つの中央値の算術平均を表示。倍率は丸める前の平均同士を割った値。実行ごとの幅は[詳細表](#同じ値変更を検出する場合の性能)に残した。
- **—** は未測定。aqua は過去の 1,024 行で 1 回あたり約 3.55 GB を割り当てたため、今回の測定は 128 行に限定した。

<!-- summary -->
### 所要時間（ms）

| 実装 | 変更なし | 410 件変更 | 全変更 | 先頭変更・有無 | 128 行・全変更 |
|---|---:|---:|---:|---:|---:|
| **SI v4 生成** | 1.378 (1.00×) | 1.676 (1.00×) | 2.560 (1.00×) | 0.222 (1.00×) | 0.074 (1.00×) |
| SI v4 Reflection | 1.363 (0.99×) | 1.475 (0.88×) | 2.512 (0.98×) | 0.220 (0.99×) | 0.074 (1.00×) |
| CompareNETObjects | 28.861 (20.94×) | 24.590 (14.67×) | 24.228 (9.46×) | 4.822 (21.69×) | 0.470 (6.32×) |
| SmartObjectDiffKit | 1.991 (1.44×) | 2.130 (1.27×) | 2.236 (0.87×) | 2.164 (9.74×) | 0.058 (0.78×) |
| ObjectDiff.Net | 2.675 (1.94×) | 2.580 (1.54×) | 2.722 (1.06×) | 2.612 (11.75×) | 0.060 (0.81×) |
| aqua-graphcompare | — | — | — | — | 86.858 (1169.84×) |

### 割当量（MB）

| 実装 | 変更なし | 410 件変更 | 全変更 | 先頭変更・有無 | 128 行・全変更 |
|---|---:|---:|---:|---:|---:|
| **SI v4 生成** | 0.520 (1.00×) | 0.798 (1.00×) | 2.238 (1.00×) | 0.327 (1.00×) | 0.077 (1.00×) |
| SI v4 Reflection | 0.520 (1.00×) | 0.798 (1.00×) | 2.238 (1.00×) | 0.327 (1.00×) | 0.077 (1.00×) |
| CompareNETObjects | 17.206 (33.11×) | 17.289 (21.68×) | 18.016 (8.05×) | 5.511 (16.86×) | 0.561 (7.29×) |
| SmartObjectDiffKit | 2.211 (4.26×) | 2.272 (2.85×) | 2.801 (1.25×) | 2.211 (6.77×) | 0.088 (1.14×) |
| ObjectDiff.Net | 3.192 (6.14×) | 3.220 (4.04×) | 3.454 (1.54×) | 3.192 (9.77×) | 0.098 (1.27×) |
| aqua-graphcompare | — | — | — | — | 56.754 (737.91×) |
<!-- /summary -->

[全 160 条件の絶対値・倍率 CSV](../benchmarks/CompetitorComparison/v4-relative.csv) では、1,024 行や末尾変更なども選べる。時間の単位は µs、割当量はバイト。倍率は時間が `TimeRatio`、割当量が `AllocationRatio`。

## 選定の目安

- 変更の検出に加えて**行の並べ替え**を追跡し、**比較済みの結果を使って別の言語で再表示**したり、**保存した選択に従って計算列まで比較**したりする用途には StructuralInspection が適する。[装置ごとの列の追加](../examples/DynamicReport/Program.cs)と[差分から設定へ戻る例](../examples/ReportReview/Program.cs)で一連の操作を確認できる。
- 順序を無視したキー付き変更の取得だけなら、SmartObjectDiffKit と ObjectDiff.Net も候補になる。特に変更が多い場合には、下の全件取得の時間と割当量が選定材料になる。
- CompareNETObjects には数値精度や比較打ち切り件数の指定がある。異なる型同士の比較や、表示値の解決を含む階層的な差分には aqua-graphcompare が候補になる。
- 多次元配列の形状だけを変えた試験では、差分を報告した製品はなかった。StructuralInspection でも[座標や shape の定義](https://github.com/P-tan/StructuralInspection/issues/47)は未解決。

## 機能の実測

[測定時の実行コード](https://github.com/P-tan/StructuralInspection/blob/cbd429dd8a437995c77ec9ce3dee4922de5c90f5/benchmarks/CompetitorComparison/Program.cs)で各実装が報告した変更件数。[機能検証の生出力](../benchmarks/CompetitorComparison/v4-feature-probes.txt) にはパスと値の例も収録した。SI は生成経路と明示的 Reflection で同数。例外や 0 件も記録した。件数だけでは変更の意味や情報量の一致は判定できない。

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
| 循環参照 | 非循環の入力が前提。[Reflection の全展開で循環を検出すると例外](../tests/StructuralInspection.Tests/ReflectionInspectionTests.cs) | 未確認 | 循環検出を明記 | 同じ参照対の再帰を停止 | 未確認 |
| Native AOT | [生成経路の実パッケージで確認](v4-release-review.md) | 未確認 | 未確認 | 既定の Reflection では保証なし | 未確認 |

SI は[取得済みのツリーの翻訳](../tests/StructuralInspection.Tests/LocalizationTests.cs)、[複数言語での並行表示](../tests/StructuralInspection.Tests/V3FlattenLocalizationTests.cs)、[数値書式と UI 言語の分離](../tests/StructuralInspection.Tests/V4FieldPresentationTests.cs)を個別に検証している。競合で同じ結果を再比較せずに 3 言語で表示できるか、同等の投影・帳票を作るための追加実装量と所要時間は未測定。表示名や出力形式の対応だけでこの用途の優劣は判定できない。

## 同じ値変更を検出する場合の性能

各セルは **所要時間 ms / 割当量 MB**（10 進）。2 プロセスの中央値の小さい方から大きい方までを示し、丸めて同値のときは 1 値で示す。128、1,024、4,096 行の [全 160 条件とバッチの最小・最大値](../benchmarks/CompetitorComparison/v4-measurements.csv) には µs とバイト単位で収録した。

<!-- detail -->
### 4,096 行の全差分取得

| 実装 | 無変更 | 410 件変更 | 全変更 |
|---|---:|---:|---:|
| SI v4 生成 | 1.24–1.52 / 0.52 | 1.52–1.83 / 0.80 | 2.33–2.79 / 2.24 |
| SI v4 Reflection | 1.29–1.44 / 0.52 | 1.41–1.54 / 0.80 | 2.36–2.66 / 2.24 |
| CompareNETObjects | 26.69–31.03 / 17.21 | 22.98–26.20 / 17.29 | 23.29–25.16 / 18.02 |
| SmartObjectDiffKit | 1.92–2.06 / 2.21 | 2.01–2.26 / 2.27 | 2.17–2.30 / 2.80 |
| ObjectDiff.Net | 2.58–2.77 / 3.19 | 2.54–2.62 / 3.22 | 2.55–2.89 / 3.45 |

### 4,096 行の変更の有無

| 実装 | 無変更 | 先頭だけ変更 | 末尾だけ変更 |
|---|---:|---:|---:|
| SI v4 生成 | 1.27–1.45 / 0.52 | 0.22–0.23 / 0.33 | 1.38–1.40 / 0.52 |
| SI v4 Reflection | 1.25–1.37 / 0.52 | 0.22 / 0.33 | 1.37–1.43 / 0.52 |
| CompareNETObjects | 25.01–25.64 / 17.21 | 4.64–5.00 / 5.51 | 23.41–24.83 / 17.20 |
| SmartObjectDiffKit | 2.00–2.09 / 2.21 | 2.07–2.25 / 2.21 | 1.78–2.07 / 2.21 |
| ObjectDiff.Net | 2.55–2.68 / 3.19 | 2.49–2.73 / 3.19 | 2.33–2.65 / 3.19 |

### 128 行の全差分取得

| 実装 | 無変更 | 全変更 |
|---|---:|---:|
| SI v4 生成 | 0.10–0.14 / 0.02 | 0.07–0.08 / 0.08 |
| SI v4 Reflection | 0.11–0.16 / 0.02 | 0.07–0.08 / 0.08 |
| CompareNETObjects | 1.21–1.74 / 0.63 | 0.46–0.48 / 0.56 |
| SmartObjectDiffKit | 0.19–0.34 / 0.07 | 0.05–0.06 / 0.09 |
| ObjectDiff.Net | 0.15–0.43 / 0.09 | 0.06 / 0.10 |
| aqua-graphcompare | 83.09–146.83 / 56.73–56.75 | 86.73–86.99 / 56.75–56.76 |
<!-- /detail -->

### 読み取りと改善の優先度

- キー付き 4,096 行の変更なし・410 件変更では、SI の両経路が今回測定した各競合より短い時間、少ない割当で全件を取得した。先頭だけ変更したときの存在判定は両経路で約 0.22 ms だった。キー索引を作るため、先頭の 1 行だけを読むコストとは異なる。
- 4,096 行すべてが変わると、SmartObjectDiffKit の全件取得は 2.236 ms、SI 生成は 2.560 ms だった。一方、割当量はそれぞれ 2.801 MB、2.238 MB だった。変更が多い場合は、初回の処理時間とメモリ消費のどちらを重視するかで選択が変わる。
- 生成と Reflection の計測範囲には重なりがある。4,096 行の 410 件変更では Reflection の平均時間が短かったが、他の変更密度や環境にも同じ順位が当てはまるとは限らない。

## 測定条件と再現手順

- Debian 13、Intel Xeon Platinum 8573C、x64、実行環境から見える CPU は 4、SDK 11.0.101、.NET 10.0.16、Release。共有環境でのローカル実測。信頼区間や製品の性能保証を示すものではない。
- 同じ順序・同じキーを持つ別々の入力を作成。各行は int 型の Id、Area、Channel で構成し、Id で照合した。ID は 10,000 からの連番で元位置とは異なる。Area の符号を変更し、変更なし、先頭のみ、末尾のみ、10 行ごと、全件の 5 条件で測定。計測前に変更件数、Area とキー、旧値と新値、重複、存在判定を照合した。CompareNETObjects ではアダプターが Modified のラベルを補う。aqua は Breadcrumb の元オブジェクトからキーを取得した。
- Full は SI で `CompareStructure(...).Changes.ToArray()`、競合で各比較結果の取得。Any は SI で HasChanges、CompareNETObjects は MaxDifferences を 1 に設定、他は結果の等価フラグを参照した。Any の割当には共通計測コードでの bool のボックス化を含む。結果の具体的な型や情報量、内部での打ち切りの有無は異なる。
- 取得設定を再利用し、入力・設定の作成、出力の正規化・検証は計測外。順方向とライブラリの実行順を反転した別プロセスで各 5 バッチの中央値を採用した。割当は現スレッドのマネージド割当量。コールド起動、GC 後の保持量、投影・レンダリングを含む総時間は対象外。CSV の Forward と Reverse がこの 2 回に対応し、MedianUs・MinUs・MaxUs はバッチの代表値と範囲、AllocatedBytes は 1 操作あたりの割当量の中央値を示す。
- aqua は[過去の 1,024 行での割当](../benchmarks/CompetitorComparison/aqua-initial-results.md)が 1 操作あたり約 3.55 GB であり、今回の反復は 128 行に制限した。

### 保存値から表を再生成する

[元 CSV](../benchmarks/CompetitorComparison/v4-measurements.csv) と[版・依存パッケージの記録](../benchmarks/CompetitorComparison/dependencies.json)を使用する。リポジトリのルートで次を実行する。Python 3 の標準ライブラリのみで動作する。

```sh
python3 benchmarks/CompetitorComparison/report.py --check
python3 benchmarks/CompetitorComparison/report.py
```

1 行目は記録と表が一致するかを検査する。2 行目は版の表示、性能早見表、詳細な数値表、倍率付き CSV を更新する。

### 計測をやり直す

同じ開発版番号でも実装が異なるため、測定時のソースと計測コードをコミット `cbd429dd8a437995c77ec9ce3dee4922de5c90f5` に固定する。本体 DLL の AssemblyVersion は 4.0.0.0、パッケージ版は 4.0.0-alpha.1。

[必要な環境と照合方法](../benchmarks/CompetitorComparison/README.md)を確認してから、現行のリポジトリのルートで実行する。測定対象を一時領域に展開するので、手元のブランチは切り替わらない。

```sh
bash benchmarks/CompetitorComparison/reproduce.sh /tmp/si-competitors-run
python3 benchmarks/CompetitorComparison/report.py --from-run /tmp/si-competitors-run
```

新規ディレクトリに 2 回の生出力、版情報、比較用の `summary.md` と `v4-relative.csv` が残る。保存済みの測定値は上書きしない。処理時間は CPU や同時負荷で変動する。

[GitHub Actions](../.github/workflows/competitor-comparison.yml) では v3.0.0 のソースも別の利用側プロジェクトで実行する。[同じコミットでの CI](https://github.com/P-tan/StructuralInspection/actions/runs/48960234529) は完了し成功した。上表はローカルで測定した値。[v3 からの移行と測定範囲](v4-release-review.md)を参照。
