---
name: structuralinspection
description: .NET のデータモデルを構造ツリーに展開し、変更前後の値・コレクション要素の差分を検出する StructuralInspection の利用ガイド。設定変更の確認・監査ログ・編集画面の変更判定・比較表示・汎用的なプロパティ一覧の実装やレビューに使用する。
---

# StructuralInspection

## 目的と利用タイミング

StructuralInspection は、設定や計測メソッドなどの不変データモデルを、宣言型に基づいて構造化し、メンバーやコレクション要素の変更を特定する .NET 10 / 11 向けライブラリである。変更の種類、対象のパス、元の値を取得できる。比較のルールと、ユーザーに見せる構造・名前・書式を分離できる。

- 設定の編集前後を比較し、保存確認や変更された項目の表示を行う。
- 監査ログや変更レビューで、何が追加・削除・変更・並べ替えされたかを記録する。
- データモデルを共通のツリーとして走査し、プロパティ一覧や比較画面、帳票を構築する。

既存の等値判定だけで目的を満たせる場合は導入不要。可変オブジェクトの変更監視、変更の適用（パッチ）、シリアライズ、UIの描画自体を行うライブラリではない。監査ログの保存・完全性やアクセス制御は利用側で実装する。

## 目的に応じてAPIを選ぶ

| 必要な結果 | 操作 |
| --- | --- |
| 現在の構造・値のツリー | `value.Inspect()` → InspectionNode |
| 変更の有無だけ | `before.Diff(after).Any()`（遅延列挙・短絡） |
| 詳細な差分だけ | `before.Diff(after)` → `IEnumerable<Change>` |
| 左右の構造と差分を繰り返し利用 | `before.Compare(after)` → Comparison |
| 元ツリーの走査・特定パスの検索 | `node.EnumerateScalars()` / `node.TryGetNode(path, out node)` |
| 一覧・比較画面向けの出力構造 | `node.Project()` / `comparison.Project()` |
| ローカライズ・値やキーの書式 | ProjectedNode の GetDisplayName / GetDisplayValue / GetDisplayKey / GetChangeDisplay |

Compare は比較結果を保持するため、全体表示・変更のみ表示・カルチャ変更で再比較する必要がない。比較結果の Project は既定で変更のみ。全体には `changesOnly: false` を指定する。

## 基本の使い方

NuGet の StructuralInspection を参照し、ルート型に `[GenerateInspection]` を付ける。`using StructuralInspection;` で Inspect / Diff / Compare の拡張メソッドを利用できる。Source Generator が同梱されるため別途導入不要。入力は不変・非循環で、Getter・比較関数・キーは安定し副作用がないこと。

**固定のルールは、変更可能なモデル上の属性で宣言する。** 順序付きシーケンスは既定で位置比較。辞書・集合は対応する比較ポリシーに従う。安定した ID で照合したい場合は要素の直接メンバーに InspectionKey を付ける。positional record のプロパティには `[property: ...]` を使用する。

以下は独立した Program.cs（implicit usings 有効）。ピーク ID で照合して面積の変化を比較し、表示上は ID を非表示にする。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StructuralInspection;

var before = new Method([new Peak(7, 12.3)]);
var after = new Method([new Peak(7, 13.5)]);
var comparison = before.Compare(after);
var view = comparison.Project(changesOnly: false);
var area = view.After!.Children.Single().Children.Single().Children.Single();
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);

if (comparison.Changes.Single() is not Change.Modified ||
    area.GetDisplayName(context) != "面積" ||
    area.GetDisplayValue(context) != "13.50 mg/L")
    throw new InvalidOperationException("Unexpected comparison or display.");
Console.WriteLine($"{area.GetDisplayName(context)}: {area.GetDisplayValue(context)}");

[GenerateInspection]
public sealed record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak(
    [property: InspectionKey, ProjectionIgnore] int Id,
    [property: Display(Name = "面積"),
        DisplayFormat(DataFormatString = "{0:F2} mg/L")] double Area);
```

差分の有無だけが必要な処理では Compare の代わりに `before.Diff(after).Any()` を使う。差分の詳細は Change.Added / Removed / Modified / Reordered のパターンマッチで取得する。元の Scalar 値は `row.Origin.Node` を `InspectionNode.Scalar` として取得する。Children は階層的に走査する。

## 比較・投影・表示の設定を分ける

| 設定するもの | 主な属性 |
| --- | --- |
| 比較対象・照合・等価性 | InspectionIgnore / InspectionKey / InspectionId / InspectionAtomic / InspectionStructural |
| 出力の構造・順序 | ProjectionIgnore / ProjectionFlatten / ProjectionAsList / Display(Order) |
| 表示名・書式・翻訳 | Display / DisplayFormat / PresentationFormatter / PresentationResource / PresentationResourceKey |

InspectionIgnore は比較から除外し、ProjectionIgnore は元の差分を保持して表示だけ除外する。元のキー・パス・値は投影や書式化によって変化しない。丸めで表示文字列が一致する場合も差分は残り、GetChangeDisplay の HasDisplayCollision で検知する。

複合キー、カスタムComparer、実行時の条件、画面別の投影や書式など、属性で表現できないルールや用途別の上書きには InspectionOptions / ProjectionOptions / PresentationOptions の Builder を使う。固定の属性設定と同じ内容を二重に記述しない。

対象型を変更できない場合も、属性を付けられる外側のルートから生成できるならその方法を優先する。生成経路を利用できない場合は明示的な `ReflectionInspection.Inspect<T>` / `Diff<T>` / `Compare<T>` を検討する。Native AOT・trimming が必要な場合は生成経路を使い、実際の publish/run で検証する。

## 詳細を確認して実装する

[API利用契約](references/contracts.md) に、属性の適用対象、具体的な呼び出し方、比較・投影・表示の設定優先順位、対応境界、診断、実行可能な例（追加・削除・並べ替え、書式衝突、リソースによる多言語化、複合キー、辞書のキー・値書式）を記載している。必要な契約と例を参照し、restore 済みのパッケージでコンパイルと動作を確認する。生成コード用の StructuralInspection.Generated の補助型を直接構築しない。

この Skill はパッケージに同梱される。restore 済みの実バージョンの `structuralinspection/<version>/skills/structuralinspection/` を参照する（キャッシュの場所は `dotnet nuget locals global-packages --list` で確認）。エージェントへの配置が必要な場合は利用者の承認を得て references を含むフォルダー全体を配置する。バージョン変更時に同期する。
