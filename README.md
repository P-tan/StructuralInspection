# StructuralInspection

同じ ID の要素を追跡して、値の変更・追加・削除・並べ替えを調べられます。たとえば、計測結果の 2 行目が別の ID に入れ替わったときは、元の行の削除と新しい行の追加を区別できます。

StructuralInspection は .NET 10 / 11 向けのライブラリです。不変の入力を型付きのツリーに展開し、比較結果を画面や帳票で再利用できます。

**このページは未配布の開発版 v4 向けです。** [安定版 v3.0.0 の使い方](https://github.com/P-tan/StructuralInspection/blob/v3.0.0/README.md)・[v3 からの移行](docs/v4-release-review.md#v300-からの移行)・[以前の v4 開発版からの再ビルド](docs/nuget.md#以前の-v4-開発版からの更新)

## クイックスタート

次の例ではピークを ID で照合します。変更前も変更後も 2 行あります。**どのピークが残ったか**に注目してください。

| ピーク ID | 変更前の面積 | 変更後の面積 | 検出する差分 |
|---|---:|---:|---|
| 1 | 120 | 135 | 変更（Modified） |
| 2 | 200 | 行なし | 削除（Removed） |
| 3 | 行なし | 300 | 追加（Added） |

[ローカルで v4 をビルドして参照する手順](docs/nuget.md#開発版-v4) に従い、コンソールアプリの `Program.cs` に次のコードを貼り付けます。Source Generator はパッケージに含まれます。モデルに共通インターフェースを実装する必要はありません。

```csharp
using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.CompareStructure(after).Changes.ToArray();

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

実行すると、上の表にある 3 種類の差分が各 1 回表示されます。照合に使うプロパティを指定しているのが、最後の行の `InspectionKey` です。[実行例](examples/QuickStart/Program.cs) は CI で実パッケージを使って検証しています。

### 次に何をしたいですか

- **変更があるかだけ知りたい**ときは `before.CompareStructure(after).HasChanges` を使います。最初の差分で判定できます。
- **ID 1 の面積だけを比較したい**ときは [ツリーから比較する項目を選びます](docs/usage.md#定義のツリーから値をたどる)。`peaks.ByKey(1).Area` と指定すると、ID 2 の削除と ID 3 の追加は比較対象から外れます。
- **入力の中身をたどる**には `after.Inspect()` が返すツリーを使います。必要になった値から読み取り、結果を保持します。
- **同じ差分を画面と帳票に出す**には `before.CompareStructure(after)` の戻り値を保持し、そこから `Changes`、`Project()`、`RenderMarkdown()` や `RenderHtml()` を使います。表示から項目を隠しても元の差分は残ります。

## 何を比較するか

[同じ試料を三つの観点で比較する例](examples/ViewComparison/Program.cs) では、面積を 100 から 50、係数を 1 から 2 に変えています。補正後面積は変更前が 100 × 1、変更後が 50 × 2 で、どちらも 100 です。何を比較するかで、検出する件数が変わります。

| 目的 | 使う機能 | 変更件数 |
|---|---|---:|
| 元の入力を監査する | 元モデルの `Inspect` / `CompareStructure` | 2 |
| 補正後面積だけを確認する | 計算結果を持つ View の `Inspect` / `CompareStructure` | 0 |
| 面積と補正後面積を利用者が選ぶ | `Extend` で両方の項目を用意し、`Prepare` で選んで比較 | 1 |

固定の View は通常のモデルと同じように扱えます。項目の列挙・選択・再利用が必要なときは Field Catalog を使います。[比較と表示の使い分け](docs/public-api-use-cases.md#比較対象と表示の選び方) も参照してください。

## 目的別の実行例

リポジトリのルートで次のコマンドを実行すると、補正後面積の変更を確認できます。別の例を試すときは `PeakReport` を表のプロジェクト名に置き換えます。

```sh
dotnet restore examples/PeakReport --source https://api.nuget.org/v3/index.json -warnaserror
dotnet run --project examples/PeakReport -c Release --no-restore
```

| 目的 | プロジェクト | 主な操作 |
|---|---|---|
| 項目の定義をたどり、入力をツリーに展開して表にする | [FieldTree](examples/FieldTree/Program.cs) | `GetChildren`、`All()`、`ByKey`、`Inspect` |
| 同じデータから元の値と計算結果を別々に比較する | [ViewComparison](examples/ViewComparison/Program.cs) | `MapSource`、`Extend` |
| 指定したピークの計算列を選び、保存・復元して出力する | [PeakReport](examples/PeakReport/Program.cs) | `Extend(peaks.Reference, …)`、`ByKey`、`Export`、`Restore` |
| 実行時に装置別の列を追加し、単一の帳票と差分を作る | [DynamicReport](examples/DynamicReport/Program.cs) | `Define`、`Prepare`、`Inspect`、`CompareStructure` |
| 数値・測定不能・エラーを含む列を翻訳後の文字列で検索する | [MeasurementReport](examples/MeasurementReport/Program.cs) | `ReportValue<T>`、`WhereDisplayValue` |
| 条件を変えて平均・標準偏差・CV・件数を比較する | [AggregateReport](examples/AggregateReport/Program.cs) | [アプリ側の集計と評価の共有](docs/aggregate-report.md) |
| 差分や帳票の行から再計算せずに項目設定へ戻る | [ReportReview](examples/ReportReview/Program.cs) | [同じカタログでの逆引き](docs/report-review.md) |

## 主な機能

- `[GenerateFieldCatalog("method")]` を付けた partial 型から `Method.CreateFieldCatalog()` で[項目一覧・親子関係・繰り返しの型情報](docs/usage.md#カタログ識別子)を取得できます。入力インスタンスは不要です。選択画面では `catalog.GetChildren()` で最上位を表示し、親を開いたときだけ `catalog.GetChildren(parent.Reference)` で直下の定義を取得できます。[選択画面の例](examples/FieldTree/Program.cs)では `GetParent` で親へ戻り、`GetAncestors` で選んだ項目の位置を表示します。[再帰する型](docs/usage.md#再帰する型のどこまでを比較するか)でも、`catalog.GetDescendants(maxDepth: 3)` で定義を上から 3 段まで列挙できます。項目を選んで値・ツリー・差分を取得するには [Prepare と Read / Inspect / CompareStructure](docs/usage.md#項目の選択と値取得) を使います。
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

- [v4 利用ガイド](docs/usage.md) と [公開 API の用途一覧](docs/public-api-use-cases.md)
- [論理構造と表示の責務](docs/logical-structure.md)、[v4 の公開範囲と制約](docs/v4-surface.md)
- [パッケージ同梱の Agent Skill](skills/structuralinspection/SKILL.md)、[NuGet の設定](docs/nuget.md)
- [v4 公開前レビュー・移行・性能](docs/v4-release-review.md)、[ベンチマーク](benchmarks/DiffBenchmarks)、[検証項目](docs/test-quality.md)
- [競合 4 製品との機能の星取り表](docs/v4-competitors.md#機能の星取り表)・[性能早見表（SI v4 比）](docs/v4-competitors.md#性能早見表)、[性能回帰の調べ方](benchmarks/V4PairedComparison/README.md#公開前の回帰検出)
- [開発規約](AGENTS.md)、[品質ゲート](docs/build-quality.md)、[版の更新とリリース手順](docs/release.md)
- [変更履歴](CHANGELOG.md)、[リリース](https://github.com/P-tan/StructuralInspection/releases)

## 開発

.NET 10 / .NET 11 SDK、Python 3、Git が必要です。ソリューション全体のテストでは [nuget.config](nuget.config) の GitHub Packages から ValueCollections を復元するため、パッケージの読み取り権限が必要です。v4 本体と上記の実行例はこのパッケージに依存しません。

```sh
python3 eng/validate.py
dotnet restore StructuralInspection.slnx -warnaserror
dotnet build StructuralInspection.slnx -c Release --no-restore -warnaserror
dotnet test StructuralInspection.slnx -c Release --no-build
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts -warnaserror
```

[Semantic Versioning 2.0.0](https://semver.org/)に従います。公開APIと互換性の契約はHarnessに定義します。
