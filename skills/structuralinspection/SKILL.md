---
name: structuralinspection
description: .NET 10/11 の StructuralInspection v3 を使うコードの実装・レビュー。構造の Inspect、遅延 Diff、Compare、Traversal、Projection、Presentation、キー・等価性、ローカライズ、診断、Native AOT。
---

# StructuralInspection v3

この Skill は restore した NuGet の版に対応する利用者向けガイド。旧版の API を推測で使わない。生成専用 `StructuralInspection.Generated` の型は手動で構築しない。

## 最初に確認すること

対象は .NET 10 / 11。NuGet に Generator と Runtime が同梱され、追加の共通インターフェースや partial、ValueCollections は不要。対象のルート型に `[GenerateInspection]` を付け、利用側で `using StructuralInspection;`。型が変更できない場合は明示的な `ReflectionInspection.Inspect<T>/Diff<T>/Compare<T>` を検討する（Native AOT・trimming 非保証）。入力は不変・非循環で、Getter・比較関数・キーが安定していること。

| 目的 | 操作 | 戻り値 |
| --- | --- | --- |
| 元の構造取得 | value.Inspect(options) | InspectionNode |
| 差分だけ・存在確認 | before.Diff(after, options) | IEnumerable<Change>（Any で短絡） |
| 左右の構造と差分の再利用 | before.Compare(after, options) | Comparison |
| 元構造の走査・検索 | node.EnumerateScalars() / TryGetNode(path, out node) | (Path, Scalar) / bool |
| 比較結果の出力構造変換 | comparison.Project(projectionOptions, changesOnly: true) | ProjectedComparison |
| 表示文字列生成 | row.GetDisplayName/GetDisplayValue/GetDisplayKey/GetChangeDisplay(context, presentationOptions) | 文字列または ScalarChangeDisplay? |

options を省略できる。既存スナップショット同士も Diff / Compare できるが、両方ともルートである必要がある。比較表示は既定で変更のみ、全体表示には changesOnly: false を指定。

## 実装の順序

1. 比較対象・Identity・等価性を決める。順序付きシーケンスは位置が既定。安定 ID で照合するなら要素メンバーに InspectionKey、または InspectionOptions の Key / KeyBy。
2. 差分だけなら Diff、左右の再表示が必要なら Compare。Change の型をパターンマッチで処理し、Added.After / Removed.Before / Modified.Before・After / Reordered.BeforeOrder・AfterOrder を使う。
3. InspectionIgnore は比較そのものから除外する。比較を残して表示だけ隠すなら ProjectionIgnore または ProjectionOptions。Projection は元の差分・元Pathを変更しない。
4. 文字列化・丸め・ローカライズは Presentation。比較値を書式化した文字列で照合しない。表示衝突は HasDisplayCollision で検知する。
5. [API利用契約](references/contracts.md) のシグネチャ、設定優先順位、対応境界、追加の実行例を参照し、実際の restore 済みパッケージでコンパイル・テストする。

## 実行可能な基本例：比較、非表示差分、再表示

以下は独立した console Program.cs（implicit usings 有効）。IDによる照合、追加・削除・相対順序変更、表示上の丸めを検証する。

```csharp
using System.Globalization;
using StructuralInspection;

var before = new Method(10, [new Peak(1, 1.2344), new Peak(2, 2), new Peak(3, 3)]);
var after = new Method(11, [new Peak(2, 2), new Peak(1, 1.2345), new Peak(4, 4)]);
if (!before.Diff(after).Any()) throw new InvalidOperationException("Expected a change.");
var comparison = before.Compare(after);
if (comparison.Changes.Count != 5 ||
    comparison.Changes.OfType<Change.Added>().Count() != 1 ||
    comparison.Changes.OfType<Change.Removed>().Count() != 1 ||
    comparison.Changes.OfType<Change.Reordered>().Count() != 1 ||
    !before.Diff(after).SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Unexpected change set.");

var pb = ProjectionOptions.CreateBuilder();
pb.For<Method>().Member(x => x.Peaks).AsList();
var projection = pb.Build();
var sb = PresentationOptions.CreateBuilder();
sb.For<double>().Formatter((v,c) => v.ToString("F2",c));
sb.For<Peak>().Member(x => x.Area).DisplayName("面積");
var presentation = sb.Build();
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);

var changed = comparison.Project(projection);
var audit = changed.Changes.Single(x =>
    x.Change.Path.LastSegment is PathSegment.Member { Id: "Audit" });
if (audit.Visibility != ProjectionVisibility.Hidden)
    throw new InvalidOperationException("Audit must remain a hidden change.");

var full = comparison.Project(projection, changesOnly: false);
var peaks = full.After!.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Member { Id: "Peaks" });
var peak = peaks.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Key { Value: 1 });
var area = peak.Children.Single(x =>
    x.Origin.Node.Segment is PathSegment.Member { Id: "Area" });
var display = area.GetChangeDisplay(context, presentation);
if (display is not { HasDisplayCollision: true, Before: "1.23", After: "1.23" } ||
    area.GetDisplayName(context, presentation) != "面積" ||
    area.Origin.Node is not InspectionNode.Scalar { Value: 1.2345 })
    throw new InvalidOperationException("Presentation changed comparison semantics.");
Console.WriteLine($"{area.GetDisplayName(context,presentation)}: {display.Before} -> {display.After} (collision)");

[GenerateInspection]
public sealed record Method([property: ProjectionIgnore] int Audit, IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey, ProjectionIgnore] int Id, double Area);
```

例のように、ProjectedNode の Children を目的の階層まで走査する。ルート直下だけの列挙で全 Scalar を取得できるとは限らない。元値は Origin.Node の Scalar.Value から取得する。全体表示・差分表示・CultureやFormatterの切替に再比較は不要。

## 利用方法

restore した NuGet のグローバルパッケージフォルダー（`dotnet nuget locals global-packages --list`、または設定されたカスタムキャッシュ）内の `structuralinspection/<version>/skills/structuralinspection/` を参照する。利用するエージェントにこの SKILL.md を明示指定するか、利用者の承認を得てフォルダー全体をエージェントの Skill ディレクトリへ配置する。バージョン変更時に内容を同期する。自動発見はエージェント依存で保証しない。restore/build は利用プロジェクトを書き換えるフックを実行しない。
