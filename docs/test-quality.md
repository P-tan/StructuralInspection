# 品質検証マトリクス

## 再発防止と水平展開

修正時は最小の失敗例を残し、原因を別の入力でも判定できる規則に言い換える。たとえば「この部品表が開ける」を「開始点から再帰へ到達できる場合だけ、子孫列挙に深さを要求する」にする。検査を追加するときは、同じ規則が働く別の経路を次の順で探す。

| 判定できること | 検査を置く場所と具体例 |
|---|---|
| 呼べてはいけない組み合わせ | 型・制約で防ぎ、必要な場合は生成診断を出す。[正常例とコンパイル失敗例](../tests/StructuralInspection.Tests/TypedFieldCompilationTests.cs)で該当する誤用だけを拒否することを確かめる。 |
| 公開名・型・null 許容性のずれ | 実パッケージの API 一覧と利用側ビルドを確認する。README と利用ガイドは[実際の生成器で警告をエラーにしてコンパイル](../tests/StructuralInspection.Tests/GuideCompilationTests.cs)。ガイドの独立した C# ブロックの直前に `<!-- Program.cs -->` を置く。出力の意味は実行例で検査する。 |
| 入力に依存する順序・関係 | [探索の共通検査](../tests/StructuralInspection.Tests/CatalogTraversalLawTests.cs)では入力から独立に期待列を組み立て、生成・Reflection・動的定義、共有する型の別の枝、合成先とその兄弟、辞書のキーと値を調べる。実装が返した順序や ID の分解を正解に使わない。 |
| 評価の共有・未評価 | [遅延ページ](../tests/StructuralInspection.Tests/V4DeferredPageTests.cs)と[列の共有](../tests/StructuralInspection.Tests/V4AllColumnsTests.cs)で取得回数・例外・再列挙を確認する。時間と割当量は[性能検査](../benchmarks/V4ApiCosts)で別に測る。 |
| 数学的な比較規則 | 既存の[順序と投影の証明](../eng/formal)と製品の小規模全列挙を対に保つ。Dafny のモデルと C# の実装をつなぐ照合も更新する。 |

小さい入力は全列挙し、大きい入力は境界と固定 seed を使う。誤りを一つ戻して対象の検査が理由どおり失敗するか確かめる。変異がコンパイルできない場合は実行時の検出に数えない。未検出なら等価性の根拠か不足したケースを Issue に残す。手順の発見しやすさは同梱 Skill だけを渡した初見評価で補う。

ツリー探索と説明例の変更時は、以下を実行してから通常の CI で全体を確認する。

```sh
dotnet test tests/StructuralInspection.Tests -c Release -warnaserror --filter 'FullyQualifiedName~CatalogTraversalLawTests|FullyQualifiedName~RecursiveFieldCatalogTests|FullyQualifiedName~GuideCompilationTests'
```

### キーと元位置で同じ規則を検査する

[位置照合の追試](https://github.com/P-tan/StructuralInspection/tree/7c83a46/eng/spikes/Review320/mutation)では、過去に時間切れになった変異 9 件で進行しない例を再現できた。左右の選択数を L、R とすれば、1 回の照合で少なくとも 1 行を消費するので反復は最大 L + R 回になる。製品の [MatchPositions](../src/StructuralInspection/V3/InspectionComparison.cs) はこの上限で未消費行があれば失敗する。出力がないまま繰り返す誤りも対象になる。

[取得済みの列](../tests/StructuralInspection.Tests/MutationGapTests.cs)に加え、[遅延取得の列](../tests/StructuralInspection.Tests/DafnyOracleTests.cs)でも左右 4 位置の全 256 組を検査する。左右にあるかどうかは、キーでも元位置でも同じ集合の規則で決まる。formal ジョブでは位置 0〜2 と 1〜3 をそれぞれ 0〜2 に対応づけ、各 3 位置の削除・一致・追加を既存の Dafny の出力と照合する。順序と値は C# 側の独立した期待値で調べる。Dafny が C# のループの停止性を証明するわけではない。

## v4 の重点監査

対象は構造の比較、キーの相対順序、差分列挙、投影での順序の可視性。[GitHub Actions](https://github.com/P-tan/StructuralInspection/actions/runs/48904644426) と同じ Stryker.NET 5.2.0、.NET 10、[テスト選択設定](../eng/quality_cost_audit.py) を使ったローカル測定。製品コードは 855899f に固定した。

| 条件 | 実行可能 | テスト失敗で検出 | 未検出 | タイムアウト |
|---|---:|---:|---:|---:|
| 既存の対象テスト | 82 | 50 | 32 | 0 |
| #257 の 2 テストを追加 | 82 | 69 | 4 | 9 |

- 未検出だった 32 件のうち 28 件が、疎な行の照合に集中していた。左右 4 位置の選択の組を全 256 通り調べ、期待結果を元の位置から順に生成する [独立したテスト](../tests/StructuralInspection.Tests/MutationGapTests.cs) を加えた。タイムアウトの 9 件は検出数に含めない。両実行ともコンパイル不能 801 件と対象外などの 3,277 件を除外した。結果は対象範囲の評価であり、全コードの検出率を示さない。
- 再測定で残った 4 件のうち 2 件は、同一の部分木を比較時に読み飛ばす条件に関係する。共有した単一値は別の箇所でも参照一致を確認するため、Comparer が呼ばれないことだけでは検出できない。そこで共有した遅延グループを左右の別々の親に配置し、兄弟だけが変わるテストを追加。比較中の子の評価は 0 回、後から明示的に読むと 1 回になる。条件の反転と早期終了の削除をそれぞれ単独で適用すると、.NET 10 でどちらも比較中に 1 回読んでテストが失敗した。この追加後の Stryker 全体の再集計は行っていない。
- 残る 2 件は KeyedIndex と ProjectionEngine の位置比較で、厳密な大小関係を等号付きに変える。元の位置は一意であり、同じ位置が二度現れない条件では結果が変わらない。無効な重複入力を許すように製品を変更しない。

#291 でテストからだけ呼ばれていた `HasRelativeReorder` を削除し、有限照合と変異テストを製品の `KeyedIndex.AlignSlots` に合わせた。上表はこの変更前の測定である。

## 過去の検証範囲

v3の品質検証と過去のv2監査履歴。既存のテストを維持し、形式仕様・例示テスト・性質テストを補完的に運用する。テスト件数だけで十分性を判定しない。

| 契約 | 例示・境界・異常系 | 性質・独立参照モデル | 形式検証 |
|---|---|---|---|
| 型付きScalar/Elementの等価性・ハッシュ | V2TypedPolicyTests、PolicyInvariantTests、ScalarFastPathTests | V2TypedPolicyTests、QualityProperties | 将来候補 |
| 位置比較・空Diff | LazyDiffTests、DeferredCollectionDispatchTests | FiniteDomainTests、SnapshotDiffTests、QualityProperties | 将来候補 |
| キー照合・相対順序・追加削除 | CollectionPolicyTests、ReflectionConfiguredKeyTests、GeneratedCollectionOptionsTests | V2ConformanceAuditTests（6241組）、LargeSnapshotTests、QualityProperties | Reordered.dfy（残存旧位置列） |
| 型・設定・Projection/Decomposition/Identityの独立性 | InspectionOptionsTests、OptionalSchemaTests、DecompositionOptionsTests、ReleaseAuditRegressionTests | QualityProperties（4設定） | 将来候補 |
| ネストしたNullable・タプル・コレクション | ReflectionSchemaTests、OperandSnapshotTests、ReleaseAuditRegressionTests | QualityProperties | 将来候補 |
| 遅延、短絡、例外、Dispose | LazyDiffTests、ReflectionCollectionTests、GeneratedGuardTests、QualityFailureTests | 独立列挙の交互実行 | 状態モデルは将来候補 |
| 循環・DAG・Plan寿命・並行性 | GeneratedGuardTests、OperandSnapshotTests、V2AccessorLifetimeSpikeTests | 既存固定入力の並行実行 | 将来候補 |
| Presentation非干渉・カルチャ・衝突 | PresentationContractTests、PresentationScopeTests、ConfiguredKeyPresentationTests、LocalizationTests | V3PresentationTestsの書式衝突・再利用 | 将来候補 |
| Generator診断・決定性 | UnsupportedSchemaTests、GeneratorDiagnosticTests、GeneratorDeterminismTests | 生成コードのコンパイル | 対象外 |
| 配布物・AOT・OS | Linux/Windowsのbuild/test/packと独立Consumer、Linux Native AOT | CIで継続実行 | 対象外 |

## v3の受入要件トレーサビリティ

2026-12-09、CI 48343966763で370テスト/TFM、移行回帰314テスト/TFM、Linux/Windows、独立Consumer、Linux Native AOT、形式検証、API候補一致・XML/Skill検証が成功。以下は実装テストの対応付けであり、全入力の正当性を証明するものではない。

| 要件 | 主な実装テスト | 確認内容 |
|---|---|---|
| R01 / R02 | V3ComparisonTests、V3ProjectionSourceTests、V3ProjectionOperationsTests | 元差分保持・直接Diff一致、全体/変更のみ、左右非対称 |
| R03 / R05 / R10 | V3ProjectionEngineTests、V3ProjectionSourceTests、V3FoundationTests | 追加削除、空Group、null/欠損、境界、Hidden/Partial |
| R04 / R07 | V3DisplayKeyTests、V3ProjectionCollectionTests、V3ComparisonTests | 元の実キー・位置、残存相対順、表示キー独立、合成Map行 |
| R06 / R08 | V3ProjectionEngineTests、V3ProjectionAttributeTests、V3ProjectionRuleBindingTests | Flatten、名前合成、順序、属性由来設定と解除 |
| R09 / R11 | V3PresentationTests、V3PresentationOptionsTests、V3PresentationCollectionOptionsTests、V3ProjectionOptionsTests、LocalizationTests | 再書式化、カルチャ・衝突、Path/型/メンバー/要素/キー、軸別上書き |
| R12 | V3ScalarMemberFastPathTests、V3ScalarSequenceComparisonTests、LazyDiffTests、V3ProjectionSourceTests、V3ComparisonTests | 遅延、短絡、Dispose、並行再投影、比較非再実行、AOT/実測 |

S01/S07/S13: V3ProjectionEngineTests、S02/S03/S14: V3ProjectionAttributeTests/V3DisplayKeyTests/V3ProjectionCollectionTests、S04/S17: V3ProjectionCollectionTests/V3ProjectionOperationsTests、S06/S10/S11/S12: V3ProjectionOptionsTests/V3ProjectionRuleBindingTests/V3PresentationOptionsTests、S08: V3PresentationTestsおよびPresentationScopeTests、S09: V3ComparisonTests/V3ProjectionCollectionTests、S15/S16: V3ProjectionEngineTests/V3ProjectionSourceTests。S05（利用側LINQでの任意抽出/整列との合成）: V3ProjectionOperationsTests.Caller_linq_filter_and_sort_preserve_original_row_identity_and_comparison（CI 48290999077で成功）。外部抽出後の自動可視性追跡は対象外。

[性能監査](v3-performance-audit.md)に保持メモリ、幅/深さ、生成C#ソース、直接Diffの制約を記録。任意Stryker監査はv3のInspectionComparisonのRoot検証・直接Diff、KeyedIndex.HasRelativeReorder、InspectionRuntime.V3.DiffKeyedV3に対象を修正。旧対象のMutation Scoreをv3へ転用しない。重点監査の最終結果と限界は後段を参照する。通常CIでStryker全変異を要求しない。

## PBT

混合構造の性質テストは144入力×4設定（576組）を実行する。構造の複製と逆方向、NaN、Infinity、符号付きゼロ、null、タプル、ネストした辞書、カスタム複合キー、Ignore、Atomicを組み合わせる。表示書式は独立したテストで扱う。有限領域の全列挙、独立Oracle、大規模固定入力ストレステストは維持する。

FsCheck.Xunit 3.6.0をテスト専用依存として採用する。混合構造は固定Replay・125個の有界整数から、同じキー領域・値領域・構造を生成する。入力の各要素は独立に縮小でき、配列長の縮小も欠落スロットを0として解釈する。移行試験では同一Property・同じ144ケースと分布の自前Random基準と比較した（乱数列自体は異なる）。実測後に比較用基準を削除し、通常CIはFsCheckを実行する。既存の2つの単純なFsCheck試験は独立Oracle・全列挙と重複したため削除する。固定seedの大規模ストレステストはPBTフレームワークの代替ではなく固定の負荷・回帰シナリオである。

## Dafny試験導入

Dafny 4.11.0とZ3 4.12.1をCIの検証ジョブに限定する。本番ライブラリ・NuGetパッケージの依存には追加しない。`eng/formal/Reordered.dfy`は整数の残存旧位置列について、隣接要素の非増加検出が全ての位置ペアの厳密な昇順性の否定と同値であることを証明する。キー照合自体、Comparer実装、C#の走査・例外処理は証明対象外。旧位置列が残存する一意のキーの旧位置を表すことは呼び出し側の前提である。

CIでは `dafny verify`、`dafny audit`、`dafny run --target:cs` を実行し、コンパイル済み参照実装の65ベクトルをxUnitの4経路と比較する。通常のxUnit実行では同じベクトルを独立した順序比較で評価し、formalジョブでは参照出力が必須。明示的な証明バイパスを禁止する。証明・監査結果と参照出力をArtifactへ保存する。単一出口への変更後、[CI 47928101810](https://github.com/P-tan/StructuralInspection/actions/runs/47928101810)で4件の検証成功、監査指摘0件、生成C#コンパイル・実行、65ベクトルの4経路照合すべてに成功した。

参考：Dafny 4.11.0公式資料 https://dafny.org/v4.11.0/ 、C#連携 https://dafny.org/v4.11.0/DafnyRef/integration-cs/IntegrationCS 。

## カバレッジ・ミューテーション

Linux CIでCoverlet 6.0.4のCobertura XML・TRXを保存する。未検証分岐を分析し、仕様上重要な欠落を優先して補う。100%等の一律の閾値は設定しない。測定はテストの通過・網羅性の証明ではない。ミューテーションはStryker.NETの重点監査に一本化し、通常PRで全変異を実行しない。Windows CIは通常のビルド・テスト・pack・独立Consumerを対象にし、Windows Native AOTは未検証。

## v2リリース監査履歴（現行v3の承認ではない）

新規CIの実測結果、証明監査、テスト結果とカバレッジの分析を実施し、2026-12-08に安定版公開の明示承認を取得した。最終機能PR #87のCI 48032555611でLinux/Windows各241件、独立Consumer、Linux x64 Native AOT、Dafnyが成功した。重点Strykerは変更前の限定範囲の結果であり、ローカライズ追加コードのMutation Scoreではない。形式検証で未対応領域が残ることは明記し、C#実装全体が形式証明されたとは扱わない。


## 初回カバレッジと追加対策

[CI 47926747925](https://github.com/P-tan/StructuralInspection/actions/runs/47926747925)でLinux/Windows各218件成功、Linux pack・Native AOT成功。Coverageは次のとおり。

| 対象 | Line | Branch |
|---|---:|---:|
| StructuralInspection | 92.7% | 86.0% |
| StructuralInspection.Generator | 79.3% | 67.8% |

上位未検証箇所を確認し、Generatorの不正XML・DTD・値欠落・リソースファミリー曖昧性の診断5ケース、BCL辞書6種×集合5種の30組での4経路適合性、非対応の文化依存順序Comparerの明示拒否を追加した。単なる網羅率向上のために到達不能分岐や内部防御コードをテストしない。KnownScalarTypesのGenerator側分岐やその他の診断・公開APIの境界は再測定後に優先順位を判断する。

証明実行の失敗を警告抑制で回避せず、単一出口への変更で生成コードの問題を解消した。後続の再測定結果を参照する。


## 再測定と追加品質監査

[CI 47928101810](https://github.com/P-tan/StructuralInspection/actions/runs/47928101810)でLinux/Windows各225件成功、pack・Linux Native AOT・Dafny形式証明と参照出力照合に成功。ランタイムLine 93.3%/Branch 87.0%、Generator Line 79.8%/Branch 68.1%。対象分岐を効率的に補強し、全登録Scalarの境界値と未定義enum、明示的ポリシーIDの大文字小文字の区別を追加検証する。

初回の選択的変異8個はCI 47930355205で8/8検出した（ジョブ約140秒）。自前HarnessはStryker.NET試験後に廃止する。既存の検出テストは維持し、Strykerの範囲外にあるGenerator・設定・表示契約は通常テストとカバレッジを維持する。Strykerの今回の重点範囲が旧手動監査の全8変異を包含するとは主張しない。

形式検証の保証はReorderedの整数列判定に限定される。実行時のキー抽出、カスタムComparer、C#コード全体の正しさはテストと入力契約に依存する。


## FsCheckとStryker.NETの費用対効果試験

[CI 47930355205](https://github.com/P-tan/StructuralInspection/actions/runs/47930355205)で226件成功、選択的変異8/8検出。通常テスト約8秒、選択的変異監査ジョブ約140秒、formalジョブ約42秒（ジョブ全体とテスト本体の時間は直接比較できない）。

FsCheck.Xunit 3.6.0（xUnit v2対応）をテスト専用固定依存として導入する。固定Replayの各100ケース、位置比較とキー比較の2性質を独立Oracleに照合し、実入力配列のshrinkingを利用する。キー重複除去によりshrinking中も妥当なキー入力を保つ。既存の全列挙・混合構造PBTは維持し、追加効果を測定する。Dafnyと本番パッケージの依存は変えない。

Stryker.NET 5.2.0（.NET 10）を隔離CIジョブに固定する。Standard、perTest、2並列。試験範囲はValueTreeInspection.cs全体とInspectionRuntime.csのDiffDefaultArray・DiffKeyedCore。変異対象・設定・runnerを固定し、FsCheckテストのみ除外した場合と含む場合を比較する。通常テストは各構成をwarmup後に3回実行し、CLI起動を含むwall time中央値を測定する。Strykerは各構成1回、Killed/Survived/NoCoverage/Timeout/その他を分離し、変異位置・演算子・置換が一致する集合で追加検出と喪失を分析する。TimeoutやCompileErrorはKilledに数えない。JSON/HTML・ログをArtifact保存。各変異実行を12分、ジョブを35分に制限し、時間超過の場合は対象縮小を検討する。全ソースMutation Scoreではない。

### 実測結果と運用方針

[CI 47934035784](https://github.com/P-tan/StructuralInspection/actions/runs/47934035784)でWindows/Linux各228件、Dafny・pack・Linux Native AOT成功。比較結果は[Artifact](https://github.com/P-tan/StructuralInspection/actions/runs/47934035784/artifacts/16111576392)に保存。

| 指標 | FsCheckなし | FsCheckあり |
|---|---:|---:|
| 通常テスト実時間の中央値 | 9.367秒 | 10.524秒 |
| Stryker実時間 | 154.04秒 | 156.30秒 |
| Killed | 81 | 81 |
| Survived | 6 | 6 |
| NoCoverage | 1 | 1 |
| Timeout | 0 | 0 |
| 実行可能変異の検出率 | 92.05% | 92.05% |

FsCheck単独は中央値2.779秒（CLI起動含む）。追加検出0、検出喪失0。同じ変異集合（全プロジェクトのJSONでは1857個、Ignored 1583、CompileError 186を含む）。コンパイル不能・範囲外は検出率に含めない。なお、対象2ファイルのうち選択したRuntime 2メソッドではKilled 39/Survived 3/NoCoverage 1/その他Ignored 8、ValueTreeInspection全体ではKilled 42/Survived 3/CompileError 19/Ignored 13。StrykerのSafe ModeによるCompareメソッドの変異除外もあるため、全ての意味論を自動変異で検証したとは扱わない。

未検出7件をJSONで個別レビューした。
- ValueTree.Diffのbefore/after nullチェック削除2件：APIの事前条件を呼出し時に検証。
- DiffKeyedCoreの参照同一短絡削除1件：同一スナップショットを列挙しない契約を検証。
- inspectAfter??=inspectの単純代入化1件：追加/削除でそれぞれ対応するOperandのProjectionを使用する契約を検証。
- 残存旧位置の < から <= への変更2件：一意キーにより同一の旧位置が二度現れず、初期値-1は有効位置でないため妥当な入力で結果等価。
- Reordered判定後のbreak削除1件：正しい一意キー・安定したスナップショット・正常に動作するComparerの前提で意味論的結果は同じ。早期終了の性能差はベンチマークの領域とし、タイミング依存アサーションで変異を無理に検出しない。

実質的な4欠落に対する3テストをMutationGapTestsに追加。再検証結果は未取得。残存変異は理由を記録し、100%を目的にしない。

### 再検証・統合

[CI 47941599554](https://github.com/P-tan/StructuralInspection/actions/runs/47941599554)の追加テスト後は229件成功、Strykerは169.66秒で85 Killed/3 Survived、未カバー0（実行可能変異の96.59%）。残存3件は上記の2件の等価比較とbreak削除の性能差のみだった。修正前の検出不足4件は全件検出に転じた。

Stryker.NETは自前8変異の監査に比べて探索範囲・検出力・保守性に優れ、今回の測定から一本化を採用する。ただし変異集合と計測範囲が異なるため、実行効率の厳密な比率は比較できない。自前の変異スクリプトとCIジョブは削除する。全プロジェクトの自動Mutation Scoreを測定したわけではない。

FsCheckは単純な2性質を追加するだけでは検出増分0で、通常テストに約1.16秒追加した。これは自前PBTとの同一条件速度比較ではない。そこで混合構造PBTをFsCheckに置き換え、共通Property・144入力・同じ入力範囲・4設定でRandomと比較する。各方式warmup後5回、CLI wall timeとTRXのテスト実行時間の中央値を計測する。実行時間は合否条件にしない。CI 47944058367で実測した。既存全列挙・固定大規模ストレスケースは削除しない。

### 同一条件のPBT比較とStrykerの測定信頼性

[CI 47944058367](https://github.com/P-tan/StructuralInspection/actions/runs/47944058367)ではLinux/Windows各227件成功、Dafny・AOT成功。各方式5回の中央値は以下のとおり（共通Property、144入力×4設定、乱数列は異なる）。

| 方式 | CLI wall | TRX test |
|---|---:|---:|
| Random | 3.1258秒 | 0.5490秒 |
| FsCheck | 4.2353秒 | 0.7646秒 |

FsCheckのテスト実時間は約39%増加したが、絶対値の増分は約0.216秒。入力縮小と保守性を優先して採用し、比較用Random、比較専用CIモード、計測コードを削除する。履歴と計測Artifactは保持する。

一方、Stryker perTestでは61 Killed/16 Survived/11 NoCoverage（148.41秒）に低下した。変更していないMutationGapTestsのnull事前条件・同一参照の短絡・after側Projectionの4変異について、報告のcoveredByに該当回帰テストが存在しないことを確認した。通常テストの発見・成功は確認されているため、FsCheckの検出力低下とは断定しない。カバレッジ選択の不整合が疑われる。最適化を無効化（coverage-analysis=off）し、テストフィルターなしで同じ変異範囲を再検証する。既知4変異を監査の健全性確認に利用し、未検出なら失敗させる。実行上限を25分、ジョブ35分に設定する。正しい結果を優先し、未測定の性能向上や再検証成功は主張しない。全テストを用いるため実行コストの増加が予想される。

公式資料にはoffについて「All unit tests are run against all mutants.」と記載されている（https://stryker-mutator.io/docs/stryker-net/configuration/）。

### 統合後の最終再検証（2026-12-08）

[CI 47954966318](https://github.com/P-tan/StructuralInspection/actions/runs/47954966318)でLinux/Windows各227件、pack・生成Native AOT・Dafny（4 verified、0 errors）・参照出力照合が成功。Strykerはcoverage-analysis=offで401.34秒、88 Killed、0 Survived、0 NoCoverage、0 Timeout。CompileError 186、Ignored 1583は分母外（#81と同数）。既知4変異の検出確認も成功した。実行可能な重点範囲で88/88を検出したが、全コードの完全性を保証しない。旧perTestの不整合および旧生存3変異の検出理由の根本原因は未確定。現時点では測定信頼性を優先してoffを採用し、通常CIにStrykerを含めない。

**運用**：通常PRではExample、FsCheck、有限全列挙、Dafny、Coverage、両OS/pack/AOT。Strykerは重点領域の監査PR・手動実行で一回、noneは監査省略。Strykerの一律スコア閾値は設けず、既知変異の検出と生存変異・等価性・検出不足をレビューする。重要領域の変更では対象範囲の拡大を検討する。

公式資料：
- https://www.nuget.org/packages/dotnet-stryker/5.2.0
- https://stryker-mutator.io/docs/stryker-net/configuration/
- https://www.nuget.org/packages/FsCheck.Xunit/3.6.0
- https://fscheck.github.io/FsCheck/RunningTests

## v3形式検証・PBT強化（2026-12-09）

[CI 48293319156](https://github.com/P-tan/StructuralInspection/actions/runs/48293319156) の全必須job成功。339テスト/TFM、移行回帰285/TFM。ランタイム行93.9%/分岐89.5%、Generator行83.3%/分岐72.8%。

- Reordered.dfy: 4 verified / 0 errors、audit 0。65ベクトルを直接DiffとCompareの計8経路で照合。
- KeyedProjection.dfy: 11 verified / 0 errors、audit 0。整数Identityの集合分割（Removed/Matched/Added）の完全性・排他性と、共通可視キーの位置列における逆転存在・可視性分類を検証。256照合ベクトルと81可視性ベクトルをC#に接続し、左右のマスク全列挙で実際のProjectionと比較。
- FsCheckの既存144入力×4設定を拡張。全体/変更のみ/非対称/全非表示Projectionの元Change参照、元Node/Path、左右Source、再書式化の非干渉、Path連結/相対化/等価性・Hash・LeafFirstを検査。
- Dafnyモデルは整数Identityへ正規化済みであることを前提とし、実際のComparer、ハッシュ辞書、C#カーネル全体を証明していない。C#との有限照合と形式仕様の保証を区別する。

### 重点ミューテーション監査

通常CIでの追加Stryker実行は省略し、v3/quality-cost-audit のPRで対象を限定して実行する。InspectionComparison（Root検証、直接Diff）、KeyedIndex.HasRelativeReorder、InspectionRuntime.V3.DiffKeyedV3。既知のnullガード除去変異の検出を監査健全性の条件とし、生存変異・NoCoverage・Timeout・CompileErrorを区別する。旧v2のMutation Scoreを今回の結果とみなさない。製品の公開API・依存は変更しない。

[CI 48294747558](https://github.com/P-tan/StructuralInspection/actions/runs/48294747558) / PR #112: 100.68秒、Killed 30、Survived/NoCoverage/Timeout 0、CompileError 270、Ignored 1240。実行可能30/30検出、既知nullガード変異も検出。コンパイル不能/対象外は分母に含めない。全プロジェクトの報告集計であり、CompileErrorの発生箇所・対象内外の内訳はこのログから未確認。比較カーネルの監査は成功し#110へ統合済み。v3固有のProjection可視性判定も重点監査に追加し、ファイル別集計を記録する。

[CI 48295982426](https://github.com/P-tan/StructuralInspection/actions/runs/48295982426): 230.22秒、51 Killed、3 Timeout、0 Survived/NoCoverage、391 CompileError、1270 Ignored。実行可能54件の94.44%を検出。ProjectionEngine 21 Killed/3 Timeout、InspectionComparison 22 Killed、KeyedIndex 8 Killed。InspectionRuntime.V3は0 Killed/76 CompileError/80 Ignoredで、直接キー付きDiff自体のミューテーション検証は成立していない。タイムアウトはBeforeRows.Add文削除、TryGetValue否定反転、OR→XOR。小さい回帰ケースを追加し、追加タイムアウト10秒で再試行する。コンパイル不能変異の扱いは別途分析する。

[CI 48301789780](https://github.com/P-tan/StructuralInspection/actions/runs/48301789780): 全job成功、343テスト/TFM、移行289/TFM。Stryker 201.08秒、52 Killed/2 Timeout（96.30%）、0 Survived/NoCoverage。残るTimeoutはTryGetValueの否定反転とcount++文削除であり、変異集合のタイムアウト位置が変化した。恒久的な無限ループを生む変異ではない。全テスト実行による計測揺らぎを切り分けるため、対象契約に関係するテストクラスの明示フィルター・単一並列・追加20秒に変更して再検証する。通常CIの全テスト・PBT・有限照合は変更しない。直接Diffの実行可能変異がない問題は未解決。CompileErrorの理由と位置を記録し、対象範囲内の変異が実行不能なのか、範囲外の集計なのかを調べる。異なるテスト集合のスコアと実行時間を同一条件の比較とは扱わない。

[CI 48303824849](https://github.com/P-tan/StructuralInspection/actions/runs/48303824849): 全必須jobと任意監査job成功。ただし Stryker は47 Killed / 7 Survived / 0 Timeout / 0 NoCoverage（47/54、87.04%）、391 CompileError、1270 Ignored。CI成功を全変異の検出成功と同一視しない。

生存変異のソースレビュー:
- KeyedIndex.HasRelativeReorder の `entry.Position < previous` → `<=`：入力は一意なキーから成り、位置は非負かつ各共通キーの位置は一度だけ出現する。初期値-1との等号も成立しないため等価。
- ProjectionEngine.RecordOrder の `position < maximum` → `<=`：BeforeRowsは各Sourceの一意な位置を保持し、After側でもSourceが重複しない。最大値との等号は成立しないため等価（既存の投影行対応の不変条件に依存）。
- InspectionComparison.ValidateRoots のOR→AND、throw削除、メッセージ空文字：左右いずれかのみが非rootである場合、および両方が非rootである場合のDiff/Compare呼び出し時の例外と診断を明示テストする。メッセージ全体は固定しない。
- ProjectionEngine.Hide の存在しない側の早期return削除と子への再帰削除：片側だけ非表示にした祖先の配下での変更、追加・削除で存在しない側を非表示にした場合を、全体/変更のみ両モードで検証する。

回帰テスト12ケースを追加。再実行前の時点では検出結果は未確定。InspectionRuntime.V3 のCompileError 76件はログに位置と変異内容が出力されたが、理由はいずれも一般的な「Mutant caused compile errors」で具体的なコンパイラ診断は取得できていない。直接Diffの変異検証を完了とはしない。通常CIの直接Diff回帰・有限照合・Dafny接続は維持する。

[CI 48305840474](https://github.com/P-tan/StructuralInspection/actions/runs/48305840474): 全4 job成功。355テスト/TFM、移行301/TFM。Stryker 52 Killed / 2 Survived / 0 Timeout / 0 NoCoverage（96.30%）、391 CompileError、1270 Ignored。前回の非等価生存変異5件を全件検出し、残存2件は前述の位置一意性に基づく等価変異のみ。直接Diffの76 CompileErrorは未解決。

### Coberturaによる未検証契約レビュー（2026-12-09）

同CIの [linux-test-results](https://github.com/P-tan/StructuralInspection/actions/runs/48305840474/artifacts/16285079499) 内の独立した両TFM Cobertura XMLを解析した。Assembly集計は両TFMで一致。

| Assembly | Line | Branch |
|---|---:|---:|
| StructuralInspection | 93.9% | 89.5% |
| StructuralInspection.Generator | 83.3% | 72.8% |

同一ファイル/行の重複レコードを集約した概算の優先箇所:

| File | 未検証分岐 | 未実行行 | 対応 |
|---|---:|---:|---|
| InspectionGenerator.cs | 175 | 103 | 任意スキーマのロールバック、正常Flags/nullable/Map/Set生成をテストプロセス内Roslynで実行・コンパイル・Emit検証 |
| KnownScalarTypes.cs (Generator) | 33 | 0 | 型分類の多数の分岐。型ごとの公開動作を優先、数値だけの網羅はしない |
| PresentationConfiguration.cs | 19 | 21 | 既定ラベル・値/キー書式の競合、同一値の再設定、Builder失敗時の不変性、型とメンバーの優先順位 |
| ReflectionInspection.cs | 19 | 20 | CreateDelegate失敗時のfallback、スキーマ上限や内部ガード等。未到達理由と再現可能性の評価を継続 |
| InspectionRuntime.V3.cs | 14 | 5 | BCL既定Sequenceのポリシー差は通常のBCL providerでは発生しない。内部防御分岐を埋めるためだけの人工入力は追加しない |
| GeneratedSchema.cs | 12 | 7 | 設定・任意スキーマ・null境界の公開経路を追加レビュー |
| ScalarSequenceKernel.cs | 11 | 9 | 配列のカスタムComparer経路等の実際の到達性を確認。既存の非配列/短絡/列挙子破棄テストは維持 |

Generatorのビルド時実行は通常のテストプロセスのカバレッジに計上されないため、既存の実Generatorで生成した型のテストと、Roslynをテスト内で実行するカバレッジを区別する。今回、Presentation設定7ケース、Generatorコンパイル2ケースを追加。新CIの測定値・テスト結果は未確認。カバレッジ100%を機械的なリリース条件にしない。

[CI 48308019109](https://github.com/P-tan/StructuralInspection/actions/runs/48308019109): 全4 job成功、364テスト/TFM、移行308/TFM。Stryker 112.53秒、52/54 Killed、残存は前述の等価変異2件、Timeout/NoCoverage 0。CompileError 391、Ignored 1270は変化なし。カバレッジはランタイム94.6% line / 90.4% branch、Generator 94.7% line / 80.4% branch（CIで選択したCoberturaレポートの集計）。追加9ケースの成功を確認。#113はこのCIで検証したheadをmergeし、#110へ統合した。

未実行箇所の追加レビューはReflection/生成設定の実際に到達する契約、直接Diffの実行可能変異に集中する。数値だけのためのテストは追加しない。直接Diffの76 CompileErrorについてはStrykerの具体的コンパイル診断が未取得。既存の回帰・有限照合・形式モデルとの接続は維持する。

追加の契約レビュー: ReflectionInspection/GeneratedSchemaのルートnull境界を、両方向・既定/設定付きの4ケースでInspect/Diff/Compareとsnapshot比較の一致として検証する。ScalarSequenceKernelの短絡に加えて、構造要素を持つ非配列Sequenceについて、生成/Reflectionの2ケースで列挙開始前の未評価・Any短絡・両列挙子破棄・再列挙時の独立性を検証する（cef8d46, 3853fef）。統合CI 48315890306および後続CIで成功した。型システムやBCL providerの不変条件上到達不能な防御分岐を埋めるための人工的なテストは追加しない。


## v3候補の最終品質整理

[CI 48343966763](https://github.com/P-tan/StructuralInspection/actions/runs/48343966763): 370テスト/TFM、移行回帰314/TFM、ランタイム行94.6%/分岐90.4%、Generator行94.7%/分岐80.4%。同梱Skillの5例を両TFMでコンパイル・実行。独立Consumer・Linux Native AOT・公開API候補一致・Windows・Dafnyを含む必須job成功。main統合後の[CI 48352751518](https://github.com/P-tan/StructuralInspection/actions/runs/48352751518)も全必須job成功。

#114の[CI 48317056207](https://github.com/P-tan/StructuralInspection/actions/runs/48317056207)では、直接Diffの代表Negate変異をソースに直接適用し、コンパイルでき、既存テストが失敗することを確認。Strykerの直接Diffの76 CompileErrorすべての原因を確定したわけではない。実行可能な重点変異52/54、残存2件は位置一意性に基づく等価変異。未実行領域を含め100%の検出を主張しない。PBT・有限照合・例示テスト・Dafnyの保証範囲は維持する。

独立Skill評価の実現性は[CI 48331695184](https://github.com/P-tan/StructuralInspection/actions/runs/48331695184)で確認。CLI既定モデルの初稿はSkillあり8/8、Native AOT7/7成功、なし0/8（未実装）。各1回、実モデル・費用未確認、対照群にAPIメタデータを与えない限定試験。GPT-6 Lunaは明示モデル選択不可。基本・高度課題の正解実装は[CI 48343966896](https://github.com/P-tan/StructuralInspection/actions/runs/48343966896)で8/8・9/9およびAOT成功。最新Skillは[CI 48421531745](https://github.com/P-tan/StructuralInspection/actions/runs/48421531745) で7同梱例と追加Reflection課題が両TFMで成功。[高度課題のauto試験](../eng/skill-evaluation/review/advanced-auto-pilot.md) はSkillあり機能8/8・属性0/1・AOT8/8、なしコンパイル失敗。各1回、実モデル・消費credits・自律参照選択は未検証。固定書式の属性優先を明確化する文書修正後の独立評価は未実施。


## v4 比較カーネル統合後の監査

#178 / #179 の統合により公開された構造比較（現行名 CompareStructure）とメモ化した Alignment が比較の唯一の製品経路となった。旧直接 Diff カーネルを削除し、移行オラクルは複合 fixture のイベント種類・順序・元値・残存キー順序の明示的期待値に置き換える。Dafny・有限照合・PBT・既存回帰・独立 Core/Package/Native AOT consumer を維持する。任意 Stryker 監査の対象範囲を現行 CompareStructure のルート検証、Alignment の差分列挙、KeyedIndex の相対順、Projection の可視性に更新。旧監査の Mutation Score は履歴であり、v4 の検証結果ではない。監査範囲の変更後に測定した結果と未検出の条件は [v4 の重点監査](#v4-の重点監査) を参照。
