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

Dafny 4.11.0をCIの検証ジョブに限定する。本番ライブラリ・NuGetパッケージの依存には追加しない。`eng/formal/Reordered.dfy`は整数の残存旧位置列について、隣接要素の非増加検出が全ての位置ペアの厳密な昇順性の否定と同値であることを証明する。キー照合自体、Comparer実装、C#の走査・例外処理は証明対象外。旧位置列が残存する一意のキーの旧位置を表すことは呼び出し側の前提である。

CIでは `dafny verify`、`dafny audit`、`dafny run --target:cs` を実行し、コンパイル済み参照実装の65ベクトルをxUnitの4経路と比較する。通常のxUnit実行では同じベクトルを独立した順序比較で評価し、formalジョブでは参照出力が必須。明示的な証明バイパスを禁止する。証明・監査結果と参照出力をArtifactへ保存する。試験導入のCIが通過するまでは証明済みと主張しない。

参考：Dafny 4.11.0公式資料 https://dafny.org/v4.11.0/ 、C#連携 https://dafny.org/v4.11.0/DafnyRef/integration-cs/IntegrationCS 。

## カバレッジ・ミューテーション

Linux CIでCoverlet 6.0.4のCobertura XML・TRXを保存する。未検証分岐を分析し、仕様上重要な欠落を優先して補う。100%等の一律の閾値は設定しない。測定はテストの通過・網羅性の証明ではない。ミューテーションテストは最初に比較の分岐・照合・順序判定を対象に限定して検討し、今回の証明・PBTの結果確認後に必要性を判断する。Windows CIは通常のビルド・テスト・pack・独立Consumerを対象にし、Windows Native AOTは未検証。

## リリース条件

新規CIの実測結果、証明監査、テスト結果とカバレッジの分析を行うまで安定版承認を求めない。形式検証で未対応領域が残ることは明記し、C#実装全体が形式証明されたとは扱わない。
