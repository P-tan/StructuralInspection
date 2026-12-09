# StructuralInspection

.NET 10 / .NET 11向けの構造展開・差分検出ライブラリです。不変スナップショットから、型付きの値ツリーと変更前後の詳細差分を生成します。Source Generatorによる経路と明示的なReflection経路を備え、モデルの共通インターフェースは不要です。この開発ブランチはv3.0.0のプレリリース候補です。安定版v2.0.0とは公開契約が異なります。

## クイックスタート

[プライベートNuGetの設定](docs/nuget.md)に従ってパッケージを導入します。Generatorは同梱され、CoreはValueCollectionsに依存しません。

```csharp
using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.Diff(after).ToArray();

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

InspectはInspectionNode、Diffは遅延評価のIEnumerable<Change>を返します。Compareは左右のスナップショットと差分を保持し、Projectによる出力構造の変更とPresentationによる再書式設定を独立して行えます。上の例ではID=2の削除、ID=1のArea変更、ID=3の追加を検出します。サンプルはCIで実際の配布パッケージに対してコンパイル・実行されます。

## 主な機能

- 宣言型に基づくclass、struct、interface、Scalar、Nullable、辞書、集合、順序付きコレクションの構造展開。
- 不変InspectionOptionsによるメンバー選択・型付き比較・単一/複合キー設定。
- 明示的なReflectionInspectionと生成経路、取得済みInspectionNodeの比較。
- IDによる要素照合、追加・削除・変更・並べ替えの検出。
- 対応するBCLコレクションのComparerと型付き等価性ドメインの保持。
- 型付きの値、値等価なパス、精度を保持する既定の数値表示。
- アセンブリ・型の既定リソース型とキー命名規則、DisplayAttribute、.resx、カスタムFormatterによる表示の局所化。
- Generatorによるモデル・リソース・Formatter設定のコンパイル時検証。

入力は不変で非循環、Getterは副作用のないことが前提です。未知のComparerやポリモーフィズムは自動推測しません。汎用パッチ、シリアライズ、UIレンダラーは対象外です。

## ドキュメント

- 次期v3.0.0開発：[承認済み要件仕様](docs/v3-requirements.md)、[設計検証・実装計画](docs/v3-design-plan.md)（現行v2の利用契約ではありません）。

- [v3 利用ガイド](docs/v3-usage.md)：比較・投影・書式・設定・移行。
- [v2 利用ガイド（履歴）](docs/usage.md)：安定版v2の導入・属性・表示・差分・コレクション。
- [v2 設計仕様（履歴）](docs/design.md)：v2の比較契約・入力制約・出力モデル・性能。
- [v2統合設計仕様](docs/v2-design.md)：承認済みの目標契約と技術検証事項。
- [v1→v2移行ガイド](docs/v2-migration.md)、[v2リリース監査](docs/v2-release-review.md)、[品質検証マトリクス](docs/test-quality.md)。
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
