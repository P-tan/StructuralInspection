# 品質検証マトリクス

v2.0.0-alpha.1の品質強化。既存のテストを維持し、形式仕様・例示テスト・性質テストを補完的に運用する。テスト件数だけで十分性を判定しない。

| 契約 | 例示・境界・異常系 | 性質・独立参照モデル | 形式検証 |
|---|---|---|---|
| 型付きScalar/Elementの等価性・ハッシュ | V2TypedPolicyTests、PolicyInvariantTests、ScalarFastPathTests | V2TypedPolicyTests、QualityProperties | 将来候補 |
| 位置比較・空Diff | LazyDiffTests、DeferredCollectionDispatchTests | FiniteDomainTests、ValueTreeDiffTests、QualityProperties | 将来候補 |
| キー照合・相対順序・追加削除 | CollectionPolicyTests、ReflectionConfiguredKeyTests、GeneratedCollectionOptionsTests | V2ConformanceAuditTests（6241組）、LargeSnapshotTests、QualityProperties | Reordered.dfy（残存旧位置列） |
| 型・設定・Projection/Decomposition/Identityの独立性 | InspectionOptionsTests、OptionalSchemaTests、DecompositionOptionsTests、ReleaseAuditRegressionTests | QualityProperties（4設定） | 将来候補 |
| ネストしたNullable・タプル・コレクション | ReflectionSchemaTests、OperandSnapshotTests、ReleaseAuditRegressionTests | QualityProperties | 将来候補 |
| 遅延、短絡、例外、Dispose | LazyDiffTests、ReflectionCollectionTests、GeneratedGuardTests、QualityFailureTests | 独立列挙の交互実行 | 状態モデルは将来候補 |
| 循環・DAG・Plan寿命・並行性 | GeneratedGuardTests、OperandSnapshotTests、V2AccessorLifetimeSpikeTests | 既存固定入力の並行実行 | 将来候補 |
| Presentation非干渉・カルチャ・衝突 | PresentationContractTests、PresentationScopeTests、ConfiguredKeyPresentationTests、LocalizationTests | QualityPropertiesの同一表示Formatter | 将来候補 |
| Generator診断・決定性 | UnsupportedSchemaTests、GeneratorDiagnosticTests、GeneratorDeterminismTests | 生成コードのコンパイル | 対象外 |
| 配布物・AOT・OS | Linux/Windowsのbuild/test/packと独立Consumer、Linux Native AOT | CIで継続実行 | 対象外 |

## PBT

追加の混合構造テストは固定seed 17、2026、982451653、各48入力、4種類の設定で計576組の設定付き比較を行う。構造の複製と逆方向、NaN、Infinity、符号付きゼロ、null、タプル、ネストした辞書、カスタム複合キー、Ignore、Atomic、Formatterを組み合わせる。既存の独立参照モデルは維持する。失敗時はseedとケース番号を用いて再現する。外部PBTライブラリの導入は今回は見送り、既存xUnit・固定乱数で実施する。自動shrinkingは未対応。

## Dafny試験導入

Dafny 4.11.0とZ3 4.12.1をCIの検証ジョブに限定する。本番ライブラリ・NuGetパッケージの依存には追加しない。`eng/formal/Reordered.dfy`は整数の残存旧位置列について、隣接要素の非増加検出が全ての位置ペアの厳密な昇順性の否定と同値であることを証明する。キー照合自体、Comparer実装、C#の走査・例外処理は証明対象外。旧位置列が残存する一意のキーの旧位置を表すことは呼び出し側の前提である。

CIでは `dafny verify`、`dafny audit`、`dafny run --target:cs` を実行し、コンパイル済み参照実装の65ベクトルをxUnitの4経路と比較する。通常のxUnit実行では同じベクトルを独立した順序比較で評価し、formalジョブでは参照出力が必須。明示的な証明バイパスを禁止する。証明・監査結果と参照出力をArtifactへ保存する。単一出口への変更後、[CI 47928101810](https://github.com/P-tan/StructuralInspection/actions/runs/47928101810)で4件の検証成功、監査指摘0件、生成C#コンパイル・実行、65ベクトルの4経路照合すべてに成功した。

参考：Dafny 4.11.0公式資料 https://dafny.org/v4.11.0/ 、C#連携 https://dafny.org/v4.11.0/DafnyRef/integration-cs/IntegrationCS 。

## カバレッジ・ミューテーション

Linux CIでCoverlet 6.0.4のCobertura XML・TRXを保存する。未検証分岐を分析し、仕様上重要な欠落を優先して補う。100%等の一律の閾値は設定しない。測定はテストの通過・網羅性の証明ではない。ミューテーションテストは最初に比較の分岐・照合・順序判定を対象に限定して検討し、今回の証明・PBTの結果確認後に必要性を判断する。Windows CIは通常のビルド・テスト・pack・独立Consumerを対象にし、Windows Native AOTは未検証。

## リリース条件

新規CIの実測結果、証明監査、テスト結果とカバレッジの分析を行うまで安定版承認を求めない。形式検証で未対応領域が残ることは明記し、C#実装全体が形式証明されたとは扱わない。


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

`eng/mutation_audit.py`は8個の選択した非等価変異（位置Scalarの比較、キー削除、残存順序、Tree順序、ポリシーID、Ignore、表示衝突、Generatorのリソース欠落診断）を独立に適用する。各変異の基準テスト成功、警告エラー扱いのビルド成功、同一テスト件数、TRXに基づく失敗検出を確認し、ソースを復元する。コンパイル失敗・実行基盤エラーは検出扱いしない。対象外の変異に対するMutation Scoreを保証しない。通常のPRへの負荷を避け、監査PR（v2/mutation-audit系統）またはworkflow_dispatchで実行する。隔離作業コピーを使用する。試験結果は未取得で、成功確認後に公開判断を行う。

形式検証の保証はReorderedの整数列判定に限定される。実行時のキー抽出、カスタムComparer、C#コード全体の正しさはテストと入力契約に依存する。


## FsCheckとStryker.NETの費用対効果試験

[CI 47930355205](https://github.com/P-tan/StructuralInspection/actions/runs/47930355205)で226件成功、選択的変異8/8検出。通常テスト約8秒、選択的変異監査ジョブ約140秒、formalジョブ約42秒（ジョブ全体とテスト本体の時間は直接比較できない）。

FsCheck.Xunit 3.6.0（xUnit v2対応）をテスト専用固定依存として導入する。固定Replayの各100ケース、位置比較とキー比較の2性質を独立Oracleに照合し、実入力配列のshrinkingを利用する。キー重複除去によりshrinking中も妥当なキー入力を保つ。既存の全列挙・混合構造PBTは維持し、追加効果を測定する。Dafnyと本番パッケージの依存は変えない。

Stryker.NET 5.2.0（.NET 10）を隔離CIジョブに固定する。Standard、perTest、2並列。試験範囲はValueTreeInspection.cs全体とInspectionRuntime.csのDiffDefaultArray・DiffKeyedCore。変異対象・設定・runnerを固定し、FsCheckテストのみ除外した場合と含む場合を比較する。通常テストは各構成をwarmup後に3回実行し、CLI起動を含むwall time中央値を測定する。Strykerは各構成1回、Killed/Survived/NoCoverage/Timeout/その他を分離し、変異位置・演算子・置換が一致する集合で追加検出と喪失を分析する。TimeoutやCompileErrorはKilledに数えない。JSON/HTML・ログをArtifact保存。各変異実行を12分、ジョブを35分に制限し、時間超過の場合は対象縮小を検討する。全ソースMutation Scoreではない。

まず通常PRのFsCheck少数ケースと既存テスト、Dafnyを維持し、自動変異は品質監査PR・手動実行に限定する。実測後、既存の固定seed PBTの重複削減、FsCheckの試行数調整、Strykerの差分対象・広域監査の運用を判断する。手動8変異は比較基準として一時的に保持する。自動変異で検証できない仕様固有の変異だけを残すかを検討する。Mutation Scoreの閾値は初回試験では設定しない（break=0）。Stryker結果は未取得。

公式資料：
- https://www.nuget.org/packages/dotnet-stryker/5.2.0
- https://stryker-mutator.io/docs/stryker-net/configuration/
- https://www.nuget.org/packages/FsCheck.Xunit/3.6.0
- https://fscheck.github.io/FsCheck/RunningTests
