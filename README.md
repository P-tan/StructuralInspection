# StructuralInspection

.NET 10向けの構造展開・差分検出ライブラリです。不変スナップショットから、型付きの値ツリーと変更前後の詳細差分を生成します。Source Generatorによる経路と明示的なReflection経路を備え、モデルの共通インターフェースは不要です。v2.0.0はv1からの破壊的変更を含む安定版です。v1から更新する場合は移行ガイドを参照してください。

## クイックスタート

[プライベートNuGetの設定](docs/nuget.md)に従ってパッケージを導入します。Generatorは同梱され、ValueCollectionsは推移的な依存関係です。

```csharp
using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.Diff(after).ToArray();

if (tree is not Group || changes.Length != 3 ||
    changes.Count(c => c.Kind == ChangeKind.Modified) != 1 ||
    changes.Count(c => c.Kind == ChangeKind.Added) != 1 ||
    changes.Count(c => c.Kind == ChangeKind.Removed) != 1)
    throw new InvalidOperationException("Inspection contract failed.");

foreach (var change in changes)
    Console.WriteLine(change.Kind);

[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

InspectはValueTree、Diffは遅延評価のIEnumerable<Change>を返します。上の例ではID=2の削除、ID=1のArea変更、ID=3の追加を検出します。サンプルはCIで実際の配布パッケージに対してコンパイル・実行されます。

## 主な機能

- 宣言型に基づくclass、struct、interface、Scalar、Nullable、辞書、集合、順序付きコレクションの構造展開。
- 不変InspectionOptionsによるメンバー選択・型付き比較・単一/複合キー設定。
- 明示的なReflectionInspectionと生成経路、投影済みValueTreeの比較。
- IDによる要素照合、追加・削除・変更・並べ替えの検出。
- 対応するComparerとValueCollectionsの等価性ドメインの保持。
- 型付きの値、値等価なパス、精度を保持する既定の数値表示。
- アセンブリ・型の既定リソース型とキー命名規則、DisplayAttribute、.resx、カスタムFormatterによる表示の局所化。
- Generatorによるモデル・リソース・Formatter設定のコンパイル時検証。

入力は不変で非循環、Getterは副作用のないことが前提です。未知のComparerやポリモーフィズムは自動推測しません。汎用パッチ、シリアライズ、UIレンダラーは対象外です。

## ドキュメント

- 次期v3.0.0開発：[承認済み要件仕様](docs/v3-requirements.md)、[設計検証・実装計画](docs/v3-design-plan.md)（現行v2の利用契約ではありません）。

- [利用ガイド](docs/usage.md)：導入・属性・表示・差分・コレクション。
- [現行設計仕様](docs/design.md)：比較契約・入力制約・出力モデル・性能。
- [v2統合設計仕様](docs/v2-design.md)：承認済みの目標契約と技術検証事項。
- [v1→v2移行ガイド](docs/v2-migration.md)、[v2リリース監査](docs/v2-release-review.md)、[品質検証マトリクス](docs/test-quality.md)。
- [NuGet設定](docs/nuget.md)、[リリース手順](docs/release.md)。
- [開発Harness](AGENTS.md)、[品質ゲート](docs/build-quality.md)、[stable major判定](docs/v1-readiness.md)。
- [変更履歴](CHANGELOG.md)、[リリース](https://github.com/P-tan/StructuralInspection/releases)、[ベンチマーク](benchmarks/DiffBenchmarks/README.md)、[v1/v2パッケージ性能比較](benchmarks/PackageComparison/README.md)。

## 開発

.NET 10 SDK、Python 3、Gitが必要です。

```sh
python3 eng/validate.py
dotnet restore StructuralInspection.slnx -warnaserror
dotnet build StructuralInspection.slnx -c Release --no-restore -warnaserror
dotnet test StructuralInspection.slnx -c Release --no-build
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts -warnaserror
```

[Semantic Versioning 2.0.0](https://semver.org/)に従います。公開APIと互換性の契約はHarnessに定義します。
