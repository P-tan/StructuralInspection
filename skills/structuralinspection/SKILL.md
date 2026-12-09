---
name: structuralinspection
description: .NET 10/11 の StructuralInspection v3 で構造の Inspect、遅延 Diff、Compare、Projection、Presentation、キー・等価性・表示を実装・レビューする際に使う。
---

# StructuralInspection v3

この Skill は同じ NuGet に含まれる API の利用側ガイド。利用プロジェクトで実際に restore した版の Skill を優先し、コンパイラ・IntelliSense・独立 Consumer の検証を正本とする。旧バージョンの API を推測で使用しない。生成専用 Runtime を手動で呼び出さない。

## 操作の選択

- 構造を取得するなら `value.Inspect(options)`。結果は `InspectionNode`。
- 差分だけなら `before.Diff(after, options)`。遅延列挙の `IEnumerable<Change>`。存在確認は `Any()`。全件を要求するときだけ実体化する。
- 左右ツリーと差分を繰り返し表示するなら `before.Compare(after, options)`。結果は `Comparison`。
- 取得済みのルートスナップショット同士にも `Diff` / `Compare` が使える。
- `Comparison.Project(projectionOptions, changesOnly: true)` で差分表示、false で全表示。単一スナップショットにも Project。表示文字列は ProjectedNode の GetDisplayName / GetDisplayValue / GetDisplayKey / GetChangeDisplay で取得する。
- Source Generator を原則とする。`[GenerateInspection]` と `using StructuralInspection;` が必要。Reflection は `ReflectionInspection.Inspect/Diff/Compare` を明示使用し、Native AOT・trimming 対象にはしない。

## 例

```csharp
using StructuralInspection;

var before = new Method([new Peak(1, 1.2344)]);
var after = new Method([new Peak(1, 1.2345)]);
var comparison = before.Compare(after);

var pb = ProjectionOptions.CreateBuilder();
pb.For<Method>().Member(x => x.Peaks).AsList();
var sb = PresentationOptions.CreateBuilder();
sb.For<double>().Formatter((v,c) => v.ToString("F2",c));
sb.For<Peak>().Member(x => x.Area).DisplayName("面積");
var presentation = sb.Build();
var view = comparison.Project(pb.Build());
var context = PresentationContext.ForCulture(
    System.Globalization.CultureInfo.InvariantCulture);

foreach (var row in view.After!.Children)
    Console.WriteLine(row.GetDisplayName(context,presentation));

[GenerateInspection]
public sealed record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey, ProjectionIgnore] int Id, double Area);
```

入力・設定・結果の契約、診断、検証上の注意は [API利用契約](references/contracts.md) を参照する。表示のために再比較しない。依頼された機能だけを実装し、利用側コードの構造変更や依存関係追加は必要性を説明する。

## 利用方法

restore した NuGet のグローバルパッケージフォルダー（`dotnet nuget locals global-packages --list`、または設定されたカスタムキャッシュ）内の `structuralinspection/<version>/skills/structuralinspection/` を参照する。利用するエージェントにこの SKILL.md を明示指定するか、利用者の承認を得てフォルダー全体をエージェントの Skill ディレクトリへ配置する。バージョン変更時に内容を同期する。自動発見はエージェント依存で保証しない。パッケージの restore/build は利用プロジェクトを変更するフックを実行しない。
