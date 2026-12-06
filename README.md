# StructuralInspection

.NET 10 向けの Source Generator ベースの構造展開・詳細差分検出ライブラリです。

Compile-time inspection and structural diff for immutable .NET 10 snapshots, with localized member labels.

イミュータブルなデータ構造から、レポート用の名前・値ツリーと変更前後の詳細差分を生成します。実行時 Reflection、モデルの共通インターフェースは不要です。結果モデルの値等価性には ValueCollections を利用します。

## ドキュメント

| ドキュメント | 内容 |
| --- | --- |
| **[利用ガイド](docs/usage.md)** | インストール、実行可能なコード例、属性一覧、Inspect、Diff、コレクション、多言語化、診断、API リファレンス、制約 |
| [設計仕様](docs/design.md) | 実装方針、比較セマンティクス、データモデル、設計上の契約 |
| [テスト](tests/StructuralInspection.Tests/) | 実際の利用例、差分、リソース切替、Generator 診断の検証 |
| [GitHub Releases](https://github.com/P-tan/StructuralInspection/releases) | プライベート配布用 NuGet パッケージ |
| [GitHub Actions](https://github.com/P-tan/StructuralInspection/actions) | ビルド・テスト・パッケージ検証結果 |

## 主な機能

- Inspect(): record やコレクションを型付きの ValueTree に変換。
- Diff(): Added / Removed / Modified / Reordered の詳細差分を取得。
- IReadOnlyList / IReadOnlyCollection / IReadOnlyDictionary / IReadOnlySet に対応。ID付き要素の変更を識別。
- Flags enum は有効ビットの集合として展開し、Added / Removed をビット単位で検出。InspectionAtomic で Scalar 表現を選択可能。
- ValueStack による値等価な共有パス、同一参照の短絡比較。
- DisplayAttribute と .resx によるプロパティ・enum の多言語表示、コンパイル時のリソース定義検証。
- UI、監査、レポート、CFAA から独立したデータモデル。

## インストール

.NET 10 SDK が必要です。[Private Releases](https://github.com/P-tan/StructuralInspection/releases) から利用可能な .nupkg を取得し、ローカルまたは社内 NuGet フィードに配置します。例（v0.5.0 が公開済みの場合）:

```bash
dotnet add package StructuralInspection --version 0.5.0 --source ./packages
```

Generator はパッケージに同梱されています。NuGet.org には公開していません。プロジェクト参照で利用する方法は [導入](docs/usage.md#1-導入) を参照してください。

## クイックスタート

Program.cs の例:

```csharp
using System.ComponentModel.DataAnnotations;
using StructuralInspection;

var before = new Document(new[] { new Peak(1, 120), new Peak(2, 200) });
var after = before with
{
    Peaks = new[] { new Peak(1, 135), new Peak(3, 300) }
};

var tree = after.Inspect();      // ValueTree
var changes = before.Diff(after); // IEnumerable<Change>

// Enumerate lazily; call ToImmutableArray() to retain a snapshot.
foreach (var change in changes)
    Console.WriteLine(change.Kind);

[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);

public sealed record Peak(
    [property: InspectionKey] int Id,
    [property: Display(Name = "Peak area")] double Area);
```

差分は ID=2 の Removed、ID=1 の Area の Modified、ID=3 の Added の3件です。表示名は Member.GetDisplayName() で解決し、構造上の ID は Member.Id から取得します。Path.RootFirst() でルートからのパスを取得できます。

## 多言語化（v0.2）

標準の DisplayAttribute と public static string リソースプロパティを利用します。

```csharp
[property: Display(
    Name = nameof(Resources.Threshold),
    ResourceType = typeof(Resources))]
double Threshold
```

利用側の csproj でリソース検証を有効にします。

```xml
<ItemGroup>
  <AdditionalFiles Include="Resources/Resources*.resx" />
</ItemGroup>
```

登録された中立・翻訳ファイルのキー不足はビルドエラーになります（SI003）。リソースプロパティの不備は SI002、検証対象ファイルなしは SI004 の警告です。ファイル自体が未登録・未作成の言語は自動検出されません。[多言語リソースの設定手順](docs/usage.md#7-多言語リソース) を参照してください。

CultureInfo を明示する場合は PathSegment.GetDisplayName(culture) と Scalar.GetDisplayValue(culture) を使用します。enum のフィールドにも DisplayAttribute を設定でき、enum キーを含む Inspect/Diff の結果は元の値を保持します。

## 重要な制約

ReadOnly インターフェースは不変性を保証しません。入力は安定した非循環 Snapshot とし、破壊的変更しないでください。キーは一意・非 null、比較は既定の EqualityComparer を利用します。独自 comparer、任意のポリモーフィズム、循環グラフ、汎用パッチ・シリアライズ、UI renderer は対象外です。詳細は [利用ガイド](docs/usage.md#10-設計上の契約性能監査)。

## 開発方針

v0.x は設計探索期間とし、破壊的変更を許容します。後方互換性より設計の一貫性・簡潔性・性能を優先し、互換性維持だけを目的とする API や実装は残しません。公開 API の安定化と後方互換性の維持は v1.0 以降の方針とします。変更の意図とテストは引き続き明確にします。詳細は [設計仕様](docs/design.md#development-policy) を参照してください。

## 開発

```bash
dotnet restore StructuralInspection.slnx
dotnet build StructuralInspection.slnx -c Release --no-restore
dotnet test StructuralInspection.slnx -c Release --no-build
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts
```

Runtime: net10.0 / Generator: netstandard2.0（Roslyn host）。CI はビルド、テスト、パッケージ生成、独立したコンシューマーからの Generator 検証を実行し、main で成功した場合に private release を作成します。

## Private package dependency

ValueCollections 0.2.1 is a transitive runtime NuGet dependency. Configure the authenticated private feed as described in [docs/nuget.md](docs/nuget.md). The private feed requires authenticated access. See the usage guide for precision-preserving scalar formatting and scoped formatter policies.
