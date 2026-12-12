# v4 公開前レビュー

[公開範囲と後続の検討事項](v4-surface.md) を参照。

対象は 4.0.0-alpha.1 の製品コード（[型付きの項目選択](usage.md#ツリーから比較する項目を選ぶ) を含む）。安定版の承認、タグ作成、パッケージの公開は含まない。[マイルストーン](https://github.com/P-tan/StructuralInspection/milestone/2) と [#135](https://github.com/P-tan/StructuralInspection/issues/135) で最終コミットと CI の結果を管理する。

## 責務の判定

ライブラリが提供する基本操作は、型の構造を展開する Inspect と、同じ構造規則で変更を検出する CompareStructure。比較するものを決めるのはアプリである。

- 入力そのものと、アプリが定義した固定の View は、どちらも通常のモデルとして扱える。View を使うためにカタログや Renderer を用意する必要はない。
- 実行時に利用者が項目を選ぶ場合、カタログから元の入力を View に変換する MapSource、ルートまたは繰り返し要素に項目を追加する Extend が使える。選択後の [CompareStructure](../src/StructuralInspection/PreparedFieldSelection.cs) は対象の構造を作り、元モデルと同じ結果型 Comparison を返す。
- 表示順・表示名・省略・数値書式は Project と表示設定、媒体への変換は Renderer が担う。WhereDisplayValue は画面に見える値による**選択**を明示する操作である。表示する言語を変えるだけで比較の等価性は変わらない。
- ReportValue は標準の帳票値を使いたい場合の選択肢である。状態に応じた抽出はカタログで扱い、比較エンジンは一つの Scalar として扱う。業務固有の状態は独自型のまま利用できる。計算式・単位・翻訳辞書・帳票テンプレート・保存先は利用側に残す。

[用途別の全公開型](public-api-use-cases.md) と [計測帳票](../examples/MeasurementReport/Program.cs) を参照。目的への対応は公開の必要条件であり、型の数の妥当性や全利用者の使いやすさを保証するものではない。

### 公開面を広げずに残す制約

- 選択の Read は欠損を含む列ごとの値、Inspect は単一の入力のツリー、CompareStructure は選択に対応する構造と差分を返す。呼び出しごとに別の評価が始まる。比較と表示で共有したい場合は一度作った Comparison を再利用する。
- 元のパス上のメンバーは PathSegment.Member、カタログで選ぶ項目は FieldReference を使う。Member.Id は比較用文字列で、InspectionId 属性と DisplayKey の設定に対応する。さらに MemberId を設ける場合は既存のパス処理にも変更が及ぶ。今回は元のパスの同一性と文字列の契約を維持する。
- 永続選択の契約は版付きデータとその変換・検証まで。未知の版、失効した参照、キーの型や符号化方式の不一致は検出する。意味や単位の世代間検査、任意の条件関数の保存には対応しない。[移行例](usage.md#保存した項目をモデル変更後も使う) を参照。

### v4 で固定する範囲と拡張時の注意

| 利用場面 | v4 の判断 | 後続で守ること |
|---|---|---|
| 既存の型に順序比較がある | [CompareStructure の解決規則](usage.md#順序比較と構造比較の使い分け) を実パッケージで確認。別名は増やさない | 同じ引数で競合する拡張メソッドを追加しない |
| 辞書のキーを監視する | キーだけの選択では値の比較規則の変更を無視する。値に指定した比較規則は論理比較にだけ適用する | キー照合と表示の規則を独立に保つ。キーと値が同じ値でも役割は異なる |
| 既存グループに計算列を配置する | 現状は独立 View にまとめる | [#273](https://github.com/P-tan/StructuralInspection/issues/273) で既存の親参照や保存済み ID が変わらないことを確認する |
| 項目の単位や比較規則を変える | 保存済み選択の復元と期待値をアプリの CI で検証する | [#274](https://github.com/P-tan/StructuralInspection/issues/274) の世代間検査には意味の宣言が必要。保存形式の版と分ける |
| 多次元配列を展開する | [#47](https://github.com/P-tan/StructuralInspection/issues/47) は範囲外 | 既存の位置指定を座標に読み替えない。次元や下限を含むパスと既存の分岐への影響を再審査する |

### 以前の v4 開発版からの移行

[型付きの選択](usage.md#ツリーから比較する項目を選ぶ) では、繰り返しを通るたびに対象を明示する。旧 `FieldRow`、`Select`、`Binding` の別名は残さない。

| 旧開発版 | 更新後 |
|---|---|
| `catalog.Fields`、`catalog.EnumerateFields()` | `catalog.GetDescendants()`。型付きの `Model.Fields` は維持 |
| `catalog.EnumerateFields(3)` | `catalog.GetDescendants(maxDepth: 3)`。第 1 引数は開始位置に変わった。指定した枝から再帰に到達する場合は深さが必須 |
| `catalog.Fields.Count`、添字による探索 | ツリーの直下は `GetChildren`、既知の項目は `TryGetField`。列挙位置を永続化せず `FieldReference` を保存 |
| `catalog.ExtendElement(scope, view, map)` | `catalog.Extend(scope, view, map)`。元の 2 引数の `Extend(view, map)` はそのまま使う |
| `catalog.Prepare(name.Select())` | `catalog.Prepare(name)` |
| `peaks.Area.Select(peaks.All())` | `peaks.All().Area` |
| `peaks.Area.Select(peaks.ByKey(7))` | `peaks.ByKey(7).Area` |
| `new FieldSelection(corrected, peaks.ByKey(7).Binding)` | `new FieldSelection(corrected, ElementSelector.ByKey(peaks.Reference, 7))` |
| `RepeatBinding`、`SavedRepeatBinding`、`Bindings` | `ElementSelector`、`SavedElementSelector`、`ElementSelectors` |

要素への追加を `Extend` に改名した開発版へ移る場合は、利用側を再ビルドする。Reflection でメソッドを取得する場合は引数の数などで区別する。改名による選択の保存形式の変更はない。

v3 安定版に項目選択の保存 API はない。旧開発版の既定 JSON を試用していた場合は、アプリ側で各選択の `Bindings` を `ElementSelectors` に移してから復元する。版番号だけではこの名前の違いを検出できない。アプリ設定全体の JSON 互換性は保証範囲外。

以前の開発版で `catalog.Prepare(...)` や `catalog.Restore(...)` の結果に対して呼んでいた `selected.Compare(before, after)` は、`selected.CompareStructure(before, after)` に変更する。比較メソッドの改名自体による選択の意味の変更はない。

開発版からの更新では、`ReportValue<T>` のコピーコンストラクターを経由した外部派生型は使用できなくなる。独自状態は自前の型と `WithVariant` に移し、再ビルドする。保存する識別子と文字列キーには正しい UTF-16 を使う。置換済みの旧データは元の値と照合する。

## v3.0.0 からの移行

v4 系の本体 DLL は AssemblyVersion を `4.0.0.0` に固定する。v3 および変更前のローカル開発版からは[依存プロジェクトも含めて再ビルド](nuget.md#以前の-v4-開発版からの更新)する。パッケージの版は別に管理する。

| v3 の利用箇所 | v4 への移行 |
|---|---|
| 生成モデルや取得済みルートの `before.Compare(after)` | `before.CompareStructure(after)`。旧名の別名はない。順序比較の `Compare` や `CompareTo` はそのまま使う |
| `ReflectionInspection.Compare<T>(before, after, options)` | `ReflectionInspection.CompareStructure<T>(before, after, options)` |
| Diff の先頭確認と列挙 | 一度 CompareStructure を呼び、HasChanges と Changes を使う。差分を表示するときも同じ比較を Project する |
| Comparison.Changes のインデックス参照や Count プロパティ | IEnumerable&lt;Change&gt; として列挙する。位置で何度も使う場合だけ ToArray で固定する |
| Inspect / Compare の呼び出し時点に全取得を期待 | 結果の利用中は入力と規則を不変に保つ。未評価部分の Getter や Comparer の例外は評価時に観測する。全差分が必要なら最後まで列挙する |
| Inspection、Projection、Presentation の Options 系 | 集約設定は Configuration、構築は ConfigurationBuilder、局所設定は Scope。旧名の別名はない |
| 静的クラス SnapshotComparison / ProjectionOperations | `InspectionComparison.CompareStructure(beforeRoot, afterRoot)` で取得済みルートを比較する。投影の静的クラスは ProjectionTransform |
| GeneratedShapes や生成済みソースへの依存 | GeneratedSchemaFactory と現行の生成署名に合わせ、ランタイムと同じ版の Generator で利用側を再ビルドする |

### 実パッケージの照合

[公開済み v3.0.0](https://github.com/P-tan/StructuralInspection/releases/tag/v3.0.0) の nupkg は添付 SHA-256 と一致した。

```text
8a3cdc9fded62585fc1dc0cb1a02230abe786c382fe6e8a00641aefddc01ba1b
```

同じ [API 抽出処理](../eng/spikes/V3ApiAudit) を使い、版ごとに独立したパッケージキャッシュで .NET 10 と 11 の両方を検査した。v3 の全 535 行はタグ上の一覧と一致した。v4 は [実パッケージの一覧](v3-public-api-candidate.txt) と一致した。ファイル名は監査の導入時から維持している。

| 対象 | 公開型 | 署名・型などの記録行 |
|---|---:|---:|
| 3.0.0 | 67 | 535 |
| 4.0.0-alpha.1 | 118 | 1,041 |
| v3 のみにある記録 | 17 | 108 |
| v4 のみにある記録 | 68 | 614 |

集合差には改名の前後、record の自動生成メンバー、生成コードから使うランタイムヘルパーも含む。行数は破壊的変更の件数ではない。AnalyzerReleases の診断一覧は v3.0.0 と同一。生成された呼び出しは [独立 consumer](../eng/spikes/V3PackageConsumer) と実行例で検証する。安定版 v4 の基準パッケージはまだ存在しない。今回の ApiCompat の成功は、v3 とのバイナリ互換を意味しない。

## 検証範囲

- [型付きの項目選択](../tests/StructuralInspection.Tests/GeneratedTypedFieldTests.cs) で、従来の指定と保存データの版 1 が一致すること、生成と Reflection で復元できることを確認する。[外部アセンブリからのコンパイル検査](../tests/StructuralInspection.Tests/TypedFieldCompilationTests.cs) では、値・キー・対象の一覧の取り違えと、要素の指定漏れを検出する。

- [ポンプの帳票](../examples/ReportReview/Program.cs) と [逆引きのテスト](../tests/StructuralInspection.Tests/FieldOriginTests.cs) で、元のカタログだけが対応項目を解決できること、計算回数、辞書のキーと値の区別を確認する。同じ ID から再構築したカタログでも、別の結果を直接逆引きできない。

- [#269 の CI](https://github.com/P-tan/StructuralInspection/actions/runs/48917472284) で動的定義と単一ツリーの取得を含む実パッケージを確認。[3 経路の照合](../tests/StructuralInspection.Tests/FieldSelectionParityTests.cs) では同じ選択を生成、Reflection、動的定義に復元する。2 キーの有無と順序、列の null、値の null と 2 種類の整数を組み合わせた 26 入力で、単一ツリーの表示を照合。左右の全入力対と 3 種類の選択条件（全件、キー 1、キー 2）を組み合わせた 2,028 通りで、変更の種類・元パス・Markdown を照合する。

- [製品コードの CI](https://github.com/P-tan/StructuralInspection/actions/runs/48906555613) と [保存設定・非対称投影の CI](https://github.com/P-tan/StructuralInspection/actions/runs/48906747383) が成功。生成経路の独立 consumer は Linux x64 で両 TFM の Native AOT 実行を含む。Reflection 全般の AOT 対応は保証しない。
- [比較対象を変えるサンプル](../examples/ViewComparison/Program.cs) と [行ごとの計算値を復元して出力する consumer](../eng/spikes/V3PackageConsumer/PeakReading.cs) は [#257 の CI](https://github.com/P-tan/StructuralInspection/actions/runs/48907240317) に成功。標準の帳票値、キー付き行の変換と書式設定を Native AOT 対象の生成経路でも実行する。
- [固定の保存設定](../tests/StructuralInspection.Tests/SavedReportTests.cs) で改名、明示移行、一括エラー、欠損と null、再帰型と Flags の境界を検証。[出力テスト](../tests/StructuralInspection.Tests/V4HtmlReportTests.cs) では片側だけ辞書を展開し、変更の重複、見出し、エスケープ、省略時の書式呼び出しを確認。スクリーンリーダーでの操作性までは測っていない。
- 決定的なテストと [Dafny](../eng/formal) を継続。形式検証は順序とキー付き投影のモデルに限る。[Skill 評価 1](https://github.com/P-tan/StructuralInspection/actions/runs/48906591206) と [評価 2](https://github.com/P-tan/StructuralInspection/actions/runs/48906591336) は参照実装をビルド・採点し成功。外部 AI 間の比較は実施していない。
- #272 の実パッケージと同梱 Skill だけを渡した初見エージェント 1 件では、Field の表示名を第 2 引数と推測し初回に CS0411 が発生。診断を基に直して .NET 10 / 11 で送液量 10 → 12 の差分、Markdown、逆引き、左右各 1 回の計算を確認し、JSON 復元も追加できた。引数順と表示名の関数、選択の保存と逆引きを [Skill の実行例](../skills/structuralinspection/references/results.md) に追記。[#275](https://github.com/P-tan/StructuralInspection/pull/275) の改訂後は別の初見エージェントが初回で実行できた。各 1 試行のため成功率は推定しない。[公開直前の独立評価](release.md#公開直前の-agent-skill-検証必須) は候補の版と SHA を固定した後に別途行う。

[重点変異テスト](https://github.com/P-tan/StructuralInspection/actions/runs/48904644426) も実行した。最初のローカル測定で実行可能な変異 82 件中 50 件を検出。未検出 32 件中 28 件が疎な行の照合に集中したため、[左右 256 組の独立走査と共有ノードの検査](../tests/StructuralInspection.Tests/MutationGapTests.cs) を追加した。集計対象は指定した範囲だけで、コンパイル不能な変異や対象外の変異は分母に含めない。[再測定](test-quality.md#v4-の重点監査)では 69 件を検出し、4 件が未検出、9 件がタイムアウト。

### 性能の判断材料

最新の[機能と速度の比較表](v4-competitors.md)では、競合ごとに同一入力の結果と測定できなかった条件を明記した。以下の v4 内の回帰検出、固定タグの v3 との比較、過去の保持量測定はそれぞれ別の試験である。

#### v4 の最適化前後

[最適化前 6a88f2b](https://github.com/P-tan/StructuralInspection/commit/6a88f2b) と [候補 4302dae](https://github.com/P-tan/StructuralInspection/commit/4302dae) を同じ Linux x64 環境で比較した。候補は #277 の製品コードと本体 DLL の版変更を含む。SDK 11.0.101、.NET 10.0.16、Release、生成経路。[測定手順と警告条件](../benchmarks/V4PairedComparison/README.md#公開前の回帰検出)に従い、基準、候補、候補、基準の順で独立に実行した。時間は各プロセスで 7 ラウンドの中央値を取り、2 回の範囲を表示。割当は現在のスレッドの 1 操作あたりのバイト数で、保持量とは異なる。

| 処理 | 基準 ms | 候補 ms | 基準 B | 候補 B |
|---|---:|---:|---:|---:|
| キー付き 4,096 行、無変更 | 2.01–3.11 | 1.67–2.57 | 587,936 | 510,592 |
| 同、全変更 | 6.53–8.88 | 4.33–4.58 | 3,111,792 | 3,034,448 |
| 同、全変更を再列挙 | 0.055–0.057 | 0.008–0.056 | 32 | 32 |
| ByKey で末尾 1 行 | 0.72–0.73 | 0.47–0.70 | 423,336 | 341,896 |
| Where で同じ 1 行 | 10.00–16.05 | 6.83–14.75 | 9,387,288 | 6,945,864 |
| All で全 4,096 行 | 22.75–28.90 | 11.39–21.51 | 37,426,136 | 22,034,360 |
| 動的な計算列 128 行を比較・投影して Markdown と HTML に出力 | 8.20–8.34 | 7.59–7.75 | 5,686,616–5,686,744 | 4,699,592 |

キー検査で得た元値と項目の選択経路を再利用した。All の割当は約 41% 減ったが、全行に選択を適用すると依然約 22 MB を割り当てる。判明しているキーの検索には ByKey が適する。今回の 7 条件では警告なし。実時間はばらつきが大きく、特に再列挙の改善幅を断定できない。列の定義や Prepare の費用は含めていない。

#### 行ごとの View と選択比較の保持量（#320）

片側 64 組 × 512 行、両階層キー照合、32 件の値変更。入力と準備済み選択を保持し、全差分の列挙後、投影前の GC 後の増分を測定した。Linux x64、.NET 10.0.16、Release、生成経路、比較ごとに別プロセスで予熱後 1 回。MB は 10⁶ B。[測定コード・基準・再現手順](https://github.com/P-tan/StructuralInspection/tree/7c83a46/eng/spikes/Review320) の heap を製品変更の前後で実行した。保持量は概算で、ピークや累積割当とは異なる。

| 全行から選択する項目 | 変更前 767dc31 | #320 対応後 |
|---|---:|---:|
| 元の項目、追加 View なし | 3.27 MB | 3.24 MB |
| 元の項目、追加 View あり | 58.08 MB | 3.33 MB |
| 追加 View の計算項目 | 92.54 MB | 67.37 MB |

元の直下の値だけを全行から選ぶ場合、未選択の View があっても型付きの列を再利用できる。独自の Field 比較器など、変換後のノードで比較する必要がある場合は通常の経路を使う。追加した計算項目を全行比較すると、変更が少なくても左右の評価済みツリーを保持する。必要なキーが既知なら ByKey で絞り込める。

#### 過去の v3 比較と保持量測定

[GitHub Actions での比較](https://github.com/P-tan/StructuralInspection/actions/runs/48906591337) は成功。以下はローカルでの別測定。両版を同じクラウド環境に置き、[v3 と v4 の比較](../benchmarks/V4PairedComparison) を実行した。v3 は固定タグのソース、v4 は b408743。SDK 11.0.101、.NET 10.0.16、x64。以下は 4,096 行の生成経路、キー付き照合、各版 2 回の中央値の範囲。他の検証も動いていたため時間は参考値に留める。

| 最初の全列挙 | 変更なしの割当 | 全変更の割当 | 変更なしの時間 | 全変更の時間 |
|---|---:|---:|---:|---:|
| v3 Diff | 1.43 MB | 2.68 MB | 1.31–1.33 ms | 2.85–3.54 ms |
| v3 Compare | 12.12 MB | 12.38 MB | 8.12–36.83 ms | 29.38–33.20 ms |
| v4 Compare（計測当時の名称） | 0.59 MB | 3.12 MB | 4.21–4.81 ms | 2.56–2.65 ms |

v4 は比較結果を再利用でき、v3 Compare より割当が減った。v3 の直接 Diff と比べると無変更の所要時間と全変更の割当には課題がある。単一測定から一律の高速化は主張しない。

[保持量と選択の測定](../benchmarks/DiffBenchmarks) は 9611634 で実行。8,192 要素の入力を共通に保持し、全差分列挙後の GC ベースの増分を 3 回の中央値で概算した。10 進 MB 表示で、両経路とも位置照合の単純値列は無変更約 0.013 MB、全変更約 3.09 MB。キー付きの行は無変更約 1.08 MB、全変更約 4.49 MB。測定対象に全投影の保持量は含めていない。

最適化前の 9611634 では、4,096 行の選択比較で生成経路の割当は ByKey で 1 行を選ぶと約 0.42 MB、Where で同じ行を選ぶと約 9.39 MB、All で全行を選ぶと約 37.43 MB。既知のキーには ByKey を使う。全行選択時の割当と全投影の保持量は [#125](https://github.com/P-tan/StructuralInspection/issues/125) で追跡する。[競合比較の実行](https://github.com/P-tan/StructuralInspection/actions/runs/48906591065) は成功。取得できなかった詳細出力に基づく順位付けは行わない。

## 承認後の作業

安定版の承認時にバージョン、変更履歴、安定版 major の承認記録を揃え、対象コミットで品質ゲートを再実行する。タグと GitHub Release は明示承認後のみ作成する。nupkg の添付は別承認を要する。[リリース手順](release.md) に従い、既存のタグと資産は維持する。
