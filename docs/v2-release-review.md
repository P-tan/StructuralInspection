# v2.0.0 安定版リリース監査

状態：承認前レビュー（2026-12-08）。安定版majorの承認は1、バージョンは2.0.0-alpha.1のまま維持する。最終PRのCI成功とユーザーの明示承認なしに安定版を公開しない。

## 監査結果と根拠

| 対象 | 根拠 |
|---|---|
| 結果・Equality・Identity | #51–#59、#72、#76。型付きポリシー、5種のGroup、4種のChange、空Group、null、ハッシュ、Reordered |
| 共通照合 | #54、#63–#65、#67、#72、#76。独立参照モデル、6,241組の4経路適合性、部分木とbefore/after別走査 |
| Options・宣言型 | #60–#61、#64、#66–#71、#74–#75。型付きセレクター、単一/2成分キー、Ignore復元、Atomic/Structural、設定解決 |
| Reflection | #62–#65、#69–#70、#73–#75。型付きPlan、弱参照キャッシュ、循環/深度、書式、明示経路 |
| Generator | #66–#69、#71、#74–#76。既定直接経路、型付き設定経路、追加Descriptor、実パッケージAOT |
| Presentation | #70、#73、#75、#87。明示カルチャ、enum/Flags、衝突通知、表示階層省略、既定リソース型とキー規則 |
| 適合性・性能 | #76–#77。208テスト成功、pack、独立Consumer、Native AOT、実配布v1/v2性能比較 |
| 最終回帰 | #78で継承メンバーIdentityとネストした書式スコープを修正。CI 47922485553成功（210件） |

追加品質検証：#79–#82（[最新確認済みPR CI 47954966318](https://github.com/P-tan/StructuralInspection/actions/runs/47954966318)）。Linux/Windows各227件、pack・生成Native AOT、Dafny 4 verified/0 errors・参照出力照合成功。FsCheckへのPBT統合、重点Stryker監査で実行可能な88変異を全件検出（401.34秒、CompileError 186・Ignored 1583は除外）。詳細と制約は[品質検証報告](test-quality.md)。有限領域の全列挙やテストは全入力に対する形式証明ではない。Reflection AOTはユーザー決定により保証対象外。

## 公開契約レビュー

公開面は属性・Formatterインターフェース、InspectionOptionsと型付きBuilder、ReflectionInspection、ValueTree/Scalar/Group/PathSegment/Changeの結果モデル、PresentationContextと表示拡張、ValueTreeInspection、生成コード用InspectionRuntime/GeneratedSchema/GeneratedMember/GeneratedShapesである。生成コード用公開型も同一majorのバイナリ互換性監査対象とする。生成されたinternal拡張クラス、privateヘルパー名は契約外。既存の型なしコンストラクターと読み取り専用Change投影は利便性APIとして残すが、型付きノードとは比較ドメインが異なる場合がある。手動構築では型付きファクトリーを推奨する。Groupの型なし空コンストラクターは型付き空Groupを推定しない。

実装の変更によって元の宣言型を完全復元する必要はない（空MultiMapのユーザー承認済み判断）。任意派生型のValueTreeやPathSegment、手動作成した不正なパス、可変入力や不正Comparerは対応契約外。公開コード生成補助APIは生成コードが満たす入力契約の下で使用する。

## 対応範囲の最終確認事項

- 明示キーは単一・2成分に限定し、3成分以上と属性複合キーはv2.1以降の拡張候補とする（2026-12-08ユーザー承認）。属性キーは単一。実測では複合キーの全列挙コストは単一キーより増加するが、型付きAOT経路は成立する。
- 既知非Object形状へのStructural上書きは意図的に非対応と確定（2026-12-08ユーザー承認済み）。型固有の比較意味論を維持し、通常構造型のAtomic指定の解除に限定する。生成できない追加Descriptorは明示的に拒否する。任意の独自読み取り専用辞書の型消去検出は網羅保証しない。
- 多次元配列（#47）は合意済み延期。構造Flattenは導入せず表示階層省略を利用。Reflection AOT/trimmingは保証外。
- 既定非再帰経路は概ねv1同等。再帰型には安全ガードの追加コストがある。設定付き/Reflectionの位置Scalar比較は最適化済みだが、構造要素のキー付き全列挙には追加時間・割り当てが残る（同runの設定付きで約2.1〜2.5倍、Reflectionはケースにより約2.4〜4.9倍。共有runnerの探索的測定で変動あり）。ユーザーは設定付き・Reflection・再帰ガードの追加コストを許容し、利用時のボトルネックに応じて追加最適化する方針を承認済み。生成ソース増加は測定報告に記録する。詳細は[測定報告](../benchmarks/PackageComparison/README.md)。

現行仕様から追加で確認する境界：キー付きSequenceと非既定のネイティブ要素Comparerの組合せは非対応を維持する（2026-12-08ユーザー承認）。明示キー自体のComparerは対応する。BCLのソートポリシーは非stringの既定順序（呼び出し側で整合性を保証）とordinal系stringに限定する。Generatorのルートはアクセス可能・非ジェネリック・ボックス化可能な型に限定し、任意のIEnumerable、実行時派生型の暗黙展開、非対応グラフは対象外。深度制限は256構造階層、Generatorの形状数上限4096・構築型構成要素数上限128。生成経路のNative AOTはLinux x64の実パッケージConsumerで検証済みであり、Windows Native AOTは未検証。設定・Presentationの全組合せを全列挙しているわけではない。

上記境界と性能トレードオフをユーザーが受け入れることを安定版承認の条件とする。追加機能の要否は公開前に決定する。

## 安定版までの最終計画

- #86：#87の[CI 48031341885](https://github.com/P-tan/StructuralInspection/actions/runs/48031341885)で239件、Linux/Windows、別アセンブリの実パッケージConsumer・Native AOT、Dafnyが成功。継承・構築ジェネリック・フィールド・Flagsの既定リソース解決とReflection診断の追加回帰テストを最終候補で検証する。旧Stryker監査は追加コードに対する保証ではない。最終HEADのCIが成功するまで完了しない。

- #39–#44：上表の実装証跡と[現行設計仕様](design.md)・[品質検証マトリクス](test-quality.md)を照合し、既知の制限を承認レビューに供する。未承認の対応範囲縮小や実装不足は完了としない。
- #45：#77以後の本番修正を含む現行候補の配布パッケージを、公開済みv1.0.0と同じHarnessで再測定する。性能上の重大な回帰・契約違反があれば修正して再検証する。既存の重点ミューテーション監査結果はコード未変更の限り再利用する。Optionsの新規解決を含む測定はプロセス初回JITとは区別する。[CI 47978199584](https://github.com/P-tan/StructuralInspection/actions/runs/47978199584)で再測定成功。既定位置・キーDiffは概ね同等、深度64のAnyは2.57倍、設定付きキー全列挙は約2.14–2.29倍、Reflectionは約2.27–2.81倍。位置Inspectは今回1.63倍（前回0.96倍）と変動があり、共有runnerの単回比較から恒常的回帰とは断定しない。結果は[測定報告](../benchmarks/PackageComparison/README.md)に記録。2026-12-08に性能方針を承認済み。ただし文書更新後のCI 47983360680では既定位置Inspectが126.678→252.926 µs（約2倍）と再度増加したため、既定Inspectのみ独立プロセスのABBA順で追加調査する。[CI 47996490078](https://github.com/P-tan/StructuralInspection/actions/runs/47996490078)で追加測定成功。独立測定はv1 106.061/119.824 µs、v2 157.708/178.042 µs（ABBA順、平均比約1.49）、通常測定は187.667→152.073 µs。割り当てはほぼ同等。共有runnerと測定順・JIT等の影響を完全には排除しておらず、恒常的な性能差の原因は未特定。型付き比較ドメインの保持などの正しさを優先し、承認済みの性能方針に従って追加最適化は実利用のボトルネックに応じて行うことを推奨する。
- #46：安定版の対応範囲と性能の明示承認後にのみ、バージョン・承認ポリシー・CHANGELOG・README・現行仕様・移行ガイド・リリース手順を同期する。ValueCollections 1.0.0の固定依存を維持し、Linux/Windows build/test/pack、隔離Consumer、生成Native AOT、Dafny、必須CIの成功後にマージする。初回v2安定版は同一majorの先行安定版がないため、以後の互換性基準となる。
- 公開後にmain CIのreleaseジョブの成功、v2.0.0タグと対象コミット、nupkgおよびSHA-256の照合を確認する。成功確認後に#46と#36を完了する。#47は延期のまま保持する。

追加の機能や検証方式の導入は、承認済みの契約を満たすために必要な場合を除いて行わない。品質ゲートを省略せず、既存公開物を上書きしない。

## 公開手順

最終PRのCI成功・マージ後に承認を得る。承認された場合に限り別コミット/PRでDirectory.Build.propsのVersionを2.0.0へ、eng/release-policy.jsonのapprovedStableMajorを2へ変更し、CHANGELOG・README・利用ガイドを安定版に合わせる。pack・隔離Consumer・AOT・必須チェックを再実行してからmainへマージする。公開済みv1およびalphaの履歴を変更しない。安定版nupkgを新majorのApiCompat基準とする。
