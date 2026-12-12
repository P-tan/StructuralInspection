# 変更履歴

## 未リリース

## 4.0.0-alpha.1

- 開発版で各要素に計算項目を追加する `ExtendElement(scope, view, map)` を `Extend(scope, view, map)` に統一しました。[以前の開発版からの移行](docs/v4-release-review.md#以前の-v4-開発版からの移行)を参照して利用側を再ビルドしてください。
- `FieldCatalog<TSource>.GetChildren()` で最上位、`GetChildren(parent.Reference)` で直下の定義を取得できます。同じ型を多数の経路で使う大規模なカタログでは実効定義を共有し、必要な経路を展開します。定義数の `int.MaxValue` 制限を廃止しました。
- 開発版の `catalog.Fields` と `catalog.EnumerateFields()` を `catalog.GetDescendants()` に統一しました。親は `GetParent`、祖先は `GetAncestors` で取得できます。生成・Reflection ともに再帰する定義を扱えます。指定した枝から再帰に到達する場合は `maxDepth` を指定してください。生成された `Model.Fields` は引き続き利用できます。
- 属性から生成した既定カタログの定義と索引を共有します。逆引きには引き続き、選択に使ったカタログを使用します。
- `TypedFields` の生成コードで、親にアクセスしたときに未使用の子グループまで初期化する処理を省きました。

- 単一値として扱う独自の値型 `T` で、`T?` の値がある場合にも宣言型を維持するよう修正。生成・Reflection ともに `T?` 用の書式と比較器を使用できる。取得済みの `T` と `T?` の直接比較では、値が同じでも型の違いを変更として検出する。

- `[GenerateFieldCatalog("method", TypedFields = true)]` で [親から葉までたどる項目選択](docs/usage.md#ツリーから比較する項目を選ぶ) を生成します。繰り返しでは `peaks.ByKey(7).Area` や `peaks.All().Area` のように対象を明示します。
- 旧開発版の `Select`、`FieldRow`、`Binding` を廃止しました。実行時に組み立てる要素指定は `ElementSelector` を使います。[旧開発版からの移行](docs/v4-release-review.md#以前の-v4-開発版からの移行) で保存用プロパティの改名も確認してください。

- 本体 DLL の AssemblyVersion を v4 系で 4.0.0.0 に固定。以前の開発版を使用している場合は[アプリと依存プロジェクトを再ビルド](docs/nuget.md#以前の-v4-開発版からの更新)してください。
- キー照合に使用した元値と、繰り返しの選択経路を再利用し、比較時のメモリ割り当てを削減。

- [帳票の変更・投影行から設定へ戻る](docs/report-review.md) ため、同じカタログの TryGetField で項目を取得できる。

- [装置ごとの計算列を追加する例](examples/DynamicReport/Program.cs) とともに、型付きの Field、Group、Repeat を登録する FieldCatalog<T>.Define と、選択後に単一のツリーを得る PreparedFieldSelection<T>.Inspect を追加。

- [v3 からの移行と検証範囲](docs/v4-release-review.md) を整理。
- Field Catalog で項目選択、位置・キー・元値・表示文字列による絞り込み、選択した値の取得と論理比較に対応。独立した View、元の項目や各行への計算列の追加、選択データの保存・復元と一括診断を追加。

- 論理項目ごとに比較と表示を指定できる。標準の ReportValue<T> またはアプリ独自の型から基本値を取り出し、数値の書式と測定不能などの表示を分けられる。
- Markdown と HTML 断片の出力を追加。構造・比較とその投影から文字列を取得でき、投影済みの結果は TextWriter に直接書き込める。単一3形式と比較6形式、日英・任意リソース、元差分の可視性と書式衝突に対応。
- 論理カタログの識別に CatalogId、FieldId、完全修飾の FieldReference を追加。

- 破壊的変更: 設定集約をInspectionConfiguration/ProjectionConfiguration/PresentationConfiguration、構築型をConfigurationBuilder、局所設定型をScopeとする。GeneratedShapes→GeneratedSchemaFactory、ProjectionOperations→ProjectionTransform、SnapshotComparison→InspectionComparison。旧名aliasは設けず、生成コード・テスト・利用例・パッケージ検証を同時更新。比較・書式・メモ化の意味論は維持。

- 破壊的変更として、生成モデル・Reflection・取得済みルート・選択済み View の構造比較を `CompareStructure` に統一しました。従来の `Compare` と `Diff` は廃止しました。[呼び出しを更新し、利用側を再ビルド](docs/v4-release-review.md#v300-からの移行)してください。
- `Comparison.HasChanges` は最初の差分まで評価し、`Changes` は `IEnumerable<Change>` でメモ化したイベントを列挙します。
- InspectとCompareStructureは不変入力を前提とするメモ化Lazy結果へ変更。Getter/Comparerの成功・失敗、元ノード、投影の対応を再利用。直下の構造確定・キー検証には列挙が必要な場合があり、非インデックス型Sequenceの元列挙は一度完了・破棄する。全件評価が必要な操作では遅延部分も評価する。

- Flattenの名前合成区切りをUICultureで遅延解決する動的設定とリソース属性を追加。既存固定指定・生成ヘルパーは維持。

- 主要な結果型にデバッガ向けの簡易表示を追加。ユーザーのFormatterや任意オブジェクトのToStringを暗黙実行しない。公開APIと通常のToStringは変更しない。
- 投影結果の単一行走査と左右比較行列挙を追加。変更後優先を既定とし、変更前優先も選択可能。元の比較・表示設定を再利用する。

## 3.0.0

- 2026-12-10、ユーザーがv3.0.0安定版リリースを承認。初回安定版の同一major互換性保証を開始する。非公開配布と基準nupkgの保管は既定の管理者手順に従う。
- 構造展開・遅延Diff・Compare・Traversal・Projection・Presentationを独立した機能として提供。生成経路と属性不要のReflection経路、型付き複合キー、元パス・差分の保持、表示衝突通知、ローカライズを含む。
- .NET 10/11、独立Consumer、Linux x64 Native AOT（生成経路）、公開API・XML・機能別Agent Skillを検証。Skillの7利用例と追加Reflection課題は両TFMで成功。高度課題の独立AI試験は全8機能とAOT成功、属性優先の説明を改善した。
- 代表規模の性能監査に基づき現行実装を採用。詳細最適化は#125へ分離。最新実v2基準との再測定、Windows AOT、全C#形式証明、独立AIの自律参照選択は未検証。
- 公開Release/Actions Artifact/NuGet.orgにnupkgを置かない。タグの上書き・旧版の再公開なし。検証済み安定版コミットから管理者がpack・非公開保管・アクセス権検証を行う。

## 3.0.0-alpha.1

- v3の開発候補。安定版配布は未承認。
- InspectionNode / InspectionPath / Changeの単一結果モデルと順序付き値等価のInspectionArrayを採用。本体のValueCollections依存を撤去。BCL入力と明示比較設定を使用。
- Generator/ReflectionのInspect・遅延Diff・Compare、取得済みルート同士の比較とTraversalを提供。
- Comparisonから左右のProjectionを構築し、非表示、Flatten、順序、AsList、AsEntries、元の由来と差分可視性を保持。Presentationは独立設定で再書式化・ローカライズ・表示衝突検出。
- 型付きFormatter、外部構築を抑制した結果型、実パッケージ公開APIスナップショットを採用。XML doc・Agent Skillを同梱し、両TFM/独立Consumer/Native AOTで検証。
- NuGetの公開配布を停止。公開Release/公開Actions Artifactにnupkgを置かない。互換性保証はv3から開始し、同majorの基準は非公開保管する。旧v2移行ガイドは不要。

## 2.0.1-alpha.1

- Generator診断を改善。完全修飾メンバー名・リソース型・アセンブリ・キー・設定由来・原因・修正案を明示し、AIや開発者がビルドログから修正箇所を特定できるようにする。SI001、SI002、SI003、SI005の発生条件とseverity、公開API、生成コードの契約は維持する。

## 2.0.0

- 2026-12-08、既知の対応境界・性能・検証上の制限を含め、ユーザーが正式リリースを明示承認。v2.0.0-alpha.1からの安定化。ValueCollections 1.0.0を固定依存とする。初回v2安定版を同一majorの互換性基準とする。

- 多言語表示名の既定リソース型・カスタムキー命名規則を追加。SI004を廃止し、任意登録されたニュートラルresxのみ追加検証。部分翻訳と外部リソースアセンブリを許容。

- 統合設計仕様に基づきv1実装を刷新。v2.0.0-alpha.1ではCI Artifactのみを生成し、安定版の公開は今回の承認に基づく。
- 型付き不変結果モデル、宣言型に基づく構造展開、共通の比較エンジン、明示的Reflection経路、InspectionOptionsと型付きGenerator Descriptorを実装。
- 単一・2成分複合キー、コレクションの正規化、循環参照・深度ガード、弱参照Planキャッシュ、PresentationContextと表示衝突通知を追加。表示衝突時の自動フォールバックを廃止。
- Ignoreメンバーの追加Descriptor生成、Structural属性の優先順位、無効なIdentity設定の拒否を改善。日本語ドキュメントを正本とする規約を追加。
- 独立参照モデルによる4経路の適合性、実配布パッケージのNative AOT、v1/v2性能比較を検証。設定付きScalar比較の不要な割り当てを削減。
- 継承メンバーの設定Identityとネストしたコレクションの書式スコープを修正。
- v2の対応範囲は[当時の設計仕様](docs/design.md)、公開前の確認事項は[リリース監査](docs/v2-release-review.md)を参照。

## 1.0.0

- 初の安定版。ValueCollections 1.0.0を固定依存関係とする。公開結果モデル、生成シグネチャ、診断ID・severityを同一majorの互換性契約とする。
- 不正パス・並べ替え形状・非対応モデル型・無制限のジェネリック展開を拒否し、重複または空白のメンバーIdentityをコンパイル時に検証。
- SHA-256とダウンロード後のバイト比較でプライベートリリース資産を検証。
- API互換性注記：安定版基準の確立前に結果recordのinit Setterを意図的に削除。with式でIdentityや値を更新せず、新ノードを構築する。

## 0.5.1

- 不変の生成Member Descriptorを再利用し、参照同一のプロパティでパス生成を回避。
- 冗長な遅延Sequence Iteratorの階層を削減し、遅延IEnumerableとnull遷移の遅延を維持しながら既定array比較を特殊化。
- 完全列挙と不変arrayへの実体化のベンチマークを分離。密な位置列挙はEagerと同程度、キー付き列挙と割り当て量は改善。密な位置実体化は設計上のトレードオフとしてEagerより遅い。
- ValueCollections依存を0.3.0に更新。依存更新前に52テスト成功。

## 0.5.0

- 空Group・ordered mapを含め、対応するコレクションComparer Identityをツリー・パス等価性に反映。
- MultiMapと型付きPriorityQueueを構造比較。明示カスタム値ComparerはAtomic値比較を使用（当時の仕様）。未知Comparer・非互換なキー付きSequenceは明示的に失敗。
- コンパクトな任意メタデータ、容量を考慮したBuilder、共有参照の走査スキップで既定ノード割り当てを削減。
- 深度256の非循環スナップショットと4096要素のランダム差分を独立参照モデルに対して検証。
- ValueCollections 0.2.1に依存。バージョン更新前に49テストと独立パッケージGenerator検証が成功。

## 0.4.0

- 精度を保持する既定Scalar表示、型付き静的Formatter属性、DisplayFormatによる値・要素・キー単位の表示に対応。
- Scalar変更の表示衝突を検出し、標準表示へフォールバック（当時の仕様）。生の値と等価性は変更しない。
- 低割り当ての永続パスを含むValueCollections 0.2.0に依存。
- バージョン由来のプライベートリリースWorkflowとパッケージGenerator・書式のSmoke Testを追加。

## 0.3.0

遅延IEnumerable Diff、ValueCollectionsによる値等価性、enum/flagsの表示対応。
