# StructuralInspection

.NET 10 / .NET 11向けの構造展開・差分検出ライブラリです。不変スナップショットから、型付きの値ツリーと変更前後の詳細差分を生成します。Source Generatorによる経路と明示的なReflection経路を備え、モデルの共通インターフェースは不要です。v3.0.0を互換性保証の開始バージョンとします。過去のmajorとの互換性は保証対象外です。安定版NuGetパッケージはGitHub Releaseから配布します。

## クイックスタート

[NuGetの設定](docs/nuget.md)に従ってパッケージを導入します。Generatorは同梱され、CoreはValueCollectionsに依存しません。

```csharp
using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.Compare(after).Changes.ToArray();

if (tree is not InspectionNode.Group || changes.Length != 3 ||
    changes.Count(c => c is Change.Modified) != 1 ||
    changes.Count(c => c is Change.Added) != 1 ||
    changes.Count(c => c is Change.Removed) != 1)
    throw new InvalidOperationException("Inspection contract failed.");

foreach (var change in changes)
    Console.WriteLine(change.GetType().Name);

[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

Inspectはメモ化された遅延評価のInspectionNodeを返します。Compareは左右の検査結果と差分を共有し、変更有無はHasChanges、差分列挙はChanges（IEnumerable<Change>）で取得します。Projectによる出力構造の変更とPresentationによる再書式設定を独立して行えます。上の例ではID=2の削除、ID=1のArea変更、ID=3の追加を検出します。サンプルはCIで実際の配布パッケージに対してコンパイル・実行されます。

## 何を比較するか

[同じ試料を三つの観点で比較する例](examples/ViewComparison/Program.cs) では、面積を 100 から 50、係数を 1 から 2 に変えています。

| 目的 | 使う機能 | 変更件数 |
|---|---|---:|
| 元の入力を監査する | 元モデルの `Inspect` / `Compare` | 2 |
| 補正後面積だけを確認する | 計算結果を持つ View の `Inspect` / `Compare` | 0 |
| 面積と補正後面積を利用者が選ぶ | `Extend` で両方の項目を用意し、`Prepare` で選んで比較 | 1 |

固定の View は通常のモデルと同じように扱えます。項目の列挙・選択・再利用が必要なときは Field Catalog を使います。[比較と表示の使い分け](docs/public-api-use-cases.md#比較対象と表示の選び方) も参照してください。

## 主な機能

[測定結果の帳票例](examples/MeasurementReport/Program.cs) は、標準の `ReportValue<T>` で数値や測定不能を保持し、数値書式と翻訳を適用します。画面の表示文字列で検索し、元の値で比較できます。

[実行時に列を追加する例](examples/DynamicReport/Program.cs) は、装置別の計算列を生成済みのピークに追加し、同じ選択で単一の帳票と差分を作ります。

[集計条件を変更する例](docs/aggregate-report.md) では、平均・標準偏差・CV・件数をアプリ側で計算し、同じ比較結果から複数の帳票を作ります。[論理構造と表示の責務](docs/logical-structure.md) も参照してください。

[ピーク面積レポートの実行例](examples/PeakReport/Program.cs) は、行ごとの計算項目、画面での選択、設定の保存・復元、比較、Markdown / HTML 出力を一つの流れで示します。リポジトリのルートで `dotnet run --project examples/PeakReport -c Release` を実行できます。

- v4 開発版では、`[GenerateFieldCatalog("method")]` を付けた partial 型から `Method.CreateFieldCatalog()` で[項目一覧・親子関係・繰り返しの型情報](docs/usage.md#カタログ識別子)を取得できます。入力インスタンスは不要です。特定の項目だけを読み取る場合や比較する場合は [Prepare と Read / Compare](docs/usage.md#項目の選択と値取得) を使います。
- [表示文字列や元の値で要素を絞り込む](docs/usage.md#表示文字列や元の値で要素を絞り込む) ことができます。比較では前後どちらかが一致する行を対象にします。
- [計算項目の View](docs/usage.md#計算項目の-view) を元の入力から生成し、単独で使うか既存のカタログに追加できます。
- 宣言型に基づくclass、struct、interface、Scalar、Nullable、辞書、集合、順序付きコレクションの構造展開。
- 不変InspectionConfigurationによるメンバー選択・型付き比較・単一/複合キー設定。
- 明示的なReflectionInspectionと生成経路、取得済みInspectionNodeの比較。
- IDによる要素照合、追加・削除・変更・並べ替えの検出。
- 対応するBCLコレクションのComparerと型付き等価性ドメインの保持。
- 型付きの値、値等価なパス、精度を保持する既定の数値表示。
- アセンブリ・型の既定リソース型とキー命名規則、DisplayAttribute、.resx、カスタムFormatterによる表示の局所化。
- 単一の構造と左右比較を Markdown 表・リストや HTML 断片に出力する [Renderer](docs/usage.md#markdown-と-html-への出力)。
- Generatorによるモデル・リソース・Formatter設定のコンパイル時検証。

入力は結果の利用中も不変で非循環、Getterと比較ポリシーは安定かつ副作用のないことが前提です。直下の構造やキーの確定時にコレクションを列挙する場合があります。非インデックス型のSequenceは一度列挙して破棄し、値Getterは必要時に評価します。Equals/GetHashCodeや完全な表示では全件評価が発生し得ます。未知のComparerやポリモーフィズムは自動推測しません。汎用パッチ、シリアライズ、UIレンダラーは対象外です。

## ドキュメント

- [承認済み要件仕様](docs/v3-requirements.md)、[設計検証・実装計画](docs/v3-design-plan.md)。

- [利用ガイド](docs/usage.md)：比較・投影・書式・設定。
- [Agent Skill](skills/structuralinspection/SKILL.md)：NuGet同梱の利用側エージェント向け契約・実装ガイド。
- [品質検証マトリクス](docs/test-quality.md)。
- [NuGet設定](docs/nuget.md)、[リリース手順](docs/release.md)。
- [開発Harness](AGENTS.md)、[品質ゲート](docs/build-quality.md)、[stable major判定](docs/v1-readiness.md)。
- [変更履歴](CHANGELOG.md)、[リリース](https://github.com/P-tan/StructuralInspection/releases)、[ベンチマーク](benchmarks/DiffBenchmarks/README.md)、[v2/v3パッケージ性能比較](benchmarks/V3PackageComparison/README.md)、[v3表示性能](benchmarks/V3ProjectionBenchmarks/README.md)、[v1/v2パッケージ性能比較（履歴）](benchmarks/PackageComparison/README.md)。

## 開発

.NET 10 / .NET 11 SDK、Python 3、Gitが必要です。

```sh
python3 eng/validate.py
dotnet restore StructuralInspection.slnx -warnaserror
dotnet build StructuralInspection.slnx -c Release --no-restore -warnaserror
dotnet test StructuralInspection.slnx -c Release --no-build
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts -warnaserror
```

[Semantic Versioning 2.0.0](https://semver.org/)に従います。公開APIと互換性の契約はHarnessに定義します。
