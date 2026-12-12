# StructuralInspection

.NET 10 / 11 向けの開発版 v4 です。不変の入力をツリーに展開し、同じ ID の行を照合して追加・削除・変更・並べ替えを検出できます。Source Generator は同梱されています。

## 最初の比較

このパッケージを復元済みのコンソールアプリで、`Program.cs` に次のコードを貼り付け、`dotnet run --no-restore` を実行します。標準の暗黙的な using を有効にしてください。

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

どちらの入力もピークが 2 行あります。`InspectionKey` で ID を照合するため、ID 2 の削除（Removed）、ID 1 の面積の変更（Modified）、ID 3 の追加（Added）が各 1 件表示されます。

変更の有無だけを確認するには `before.CompareStructure(after).HasChanges` を使います。詳細や帳票も必要なら、同じ比較結果を保持し、`Changes` や `RenderMarkdown()` を使えます。必要な値を遅延評価するので、結果を使い終えるまで入力を変更しないでください。

## 特定のピークだけを比較する

上の `Document` に `[GenerateFieldCatalog("document", TypedFields = true)]` も付け、宣言を `public sealed partial record Document(...)` に変更します。`var peaks = Document.Fields.Peaks;` とすると、ID 1 の面積は `Document.CreateFieldCatalog().Prepare(peaks.ByKey(1).Area)` で選べます。この結果の `CompareStructure(before, after)` では面積の変更が 1 件だけ残ります。全ピークの面積を対象にする場合は `peaks.All().Area` を渡します。

## 詳しく調べる

以下は GitHub の開発ブランチ（main）にある資料です。手元の版に対応する Agent Skill は、このパッケージ内の `skills/structuralinspection/SKILL.md` から読めます。

- [パッケージの導入と更新](https://github.com/P-tan/StructuralInspection/blob/main/docs/nuget.md)
- [比較対象の選び方と実行例](https://github.com/P-tan/StructuralInspection/blob/main/README.md)
- [項目選択・計算列・表示の利用ガイド](https://github.com/P-tan/StructuralInspection/blob/main/docs/usage.md)
- [v3 からの移行と検証範囲](https://github.com/P-tan/StructuralInspection/blob/main/docs/v4-release-review.md)
