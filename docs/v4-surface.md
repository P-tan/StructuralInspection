# v4 の公開範囲と後続の検討事項

[責務の監査](logical-structure.md) と [全公開型の用途](public-api-use-cases.md) を前提に、v4 の対象範囲を示す。安定版のリリースには別途承認が必要。

[署名一覧](v3-public-api-candidate.txt) の 118 型のうち、生成された葉の定義を表すのは `ScalarField<TValue>` と `FieldColumn<TScope, TValue>`。前者はそのまま `Prepare` に渡せる。後者は一覧内の項目を表し、取得するには `peaks.All().Area` のように対象の要素を明示する。別 DLL の生成モデルでも同じ `FieldSelection` を使える。

`TypedFields = true` を指定したオブジェクト型に `Fields` を生成する。グループやリストの構造に応じて型を生成し、個別の葉はプロパティで表す。単一値やコレクション自体をルートにする場合は指定を省略する。[選択と保存の契約](field-catalog-contract.md#コードから指定する項目と保存する参照) を参照。

## まず入力と出力を選ぶ

| 利用者の目的 | 定義の入口 | 実行と結果 |
|---|---|---|
| 機器の設定全体を監査 | モデルに GenerateInspection。変更できない場合は ReflectionInspection | model.Inspect() と before.CompareStructure(after) |
| 固定の帳票だけを比較 | [独立した View](../examples/ViewComparison/Program.cs) を作成 | 通常の Inspect、CompareStructure。項目を選ぶなら CreateFieldCatalog と MapSource |
| 既存の列に計算列を加える | [Extend または ExtendElement](../examples/PeakReport/Program.cs) | 元の行の位置・キーで照合 |
| 装置の仕様から列を作る | [FieldCatalog&lt;T&gt;.Define](../examples/DynamicReport/Program.cs) | 生成済みカタログにも合成可能。以下の選択操作は共通 |
| 統計値の対象を変える | [データと条件を入力として渡す](../examples/AggregateReport/Program.cs) | カタログを使い回し、左右別々に集計する |

## 入力を開く前に項目を選ぶ

選択画面では `catalog.GetChildren()` で最上位を表示し、利用者が親を開いたら `catalog.GetChildren(parent.Reference)` で直下を列挙する。繰り返しの定義と入力中の各要素は別で、ここでは実データの行数も値も取得しない。[定義のツリーと値](usage.md#定義のツリーから値をたどる) を参照。

## 利用の流れ

[動的な分析帳票](../examples/DynamicReport/Program.cs) の選択処理。入力型 `Run` には `[GenerateFieldCatalog("run", TypedFields = true)]` を指定する。装置で使える列は実行時に登録し、行は元のピーク ID で選ぶ。ID 7 の面積が 5 から 6 に変わると、係数 2 の補正値は 10 から 12 に変わる。

```csharp
var calibration = FieldCatalog<Peak>.Define(new("calibration"), fields =>
{
    foreach (var column in columns)
        fields.Field(new FieldId(column.Id), peak => peak.Area * column.Factor);
});
var runs = Run.CreateFieldCatalog();
var peaks = Run.Fields.Peaks;
var catalog = runs.ExtendElement(peaks.Reference, calibration, (Peak peak) => peak);
var corrected = new FieldReference(calibration.Id, new("corrected"));
var saved = catalog.Prepare(new FieldSelection(corrected, ElementSelector.ByKey(peaks.Reference, 7))).Export();

var view = catalog.Restore(saved);
var values = view.Read(after);           // 欠損を説明する
var tree = view.Inspect(after);          // 単一帳票に使う
var diff = view.CompareStructure(before, after);  // 選択の範囲で変更を調べる
var html = tree.RenderHtml();
var markdown = diff.RenderMarkdown();
```

`Read`、`Inspect`、`CompareStructure` はそれぞれ新しい評価を開始する。比較と前後の帳票が必要なら、`CompareStructure` を 1 回呼び、`diff.Before` と `diff.After` を再利用できる。
表示形状は Project、翻訳や書式は Presentation、媒体ごとの出力は Renderer が扱う。

## 動的定義と単一ツリーの公開 API

- FieldCatalog&lt;TSource&gt;.Define(CatalogId, Action&lt;FieldBuilder&lt;TSource&gt;&gt;) は不変の定義を返す。構築完了後の登録は拒否する。
- [FieldBuilder&lt;TSource&gt;](../src/StructuralInspection/FieldBuilder.cs) に Field（単一値）、Group（子の入力）、Repeat（位置）、Repeat（キー）の 4 操作。ID、型付き Getter、任意の表示名を受け取る。Group と Repeat は子の登録関数を、キー版はキー取得、任意の照合規則とその ID も受け取る。動的な列は IReadOnlyList の範囲。辞書・集合は既存の型から定義できる。
- PreparedFieldSelection&lt;TSource&gt;.Inspect(TSource) は InspectionNode を返す。元の位置を保つ。行なしを個別に確認するときは Read を使う。

構築を複数の関数に分ける場合はコールバックから関数を呼び、同じ Builder を渡せる。
独立した CreateBuilder と Build、別の View 用比較エンジン、集計関数、出力専用の選択型は追加しない。

## 取得済みの結果から項目定義へ戻る

FieldCatalog&lt;TSource&gt;.TryGetField は FieldReference、ProjectedNode、Change のいずれかを受け取り、対応する FieldDefinition を返す。投影行と変更には同じカタログのインスタンスを使う。[帳票と差分ログから設定に戻る例](report-review.md) を参照。

C# 13 以降では ID 検索のオーバーロードを優先し、既存の `TryGetField(new(...), out var field)` を維持する。型を明記する場合は `new FieldReference(...)` を使う。

## v4.0 の対象外とした機能

| 候補 | 現状でできること | 残る制約 |
|---|---|---|
| 既存 Group に個別の列を直置き | Extend で別の親を付ける。独立 View で構造全体を定義する | 自動生成した親の直下に追加する汎用操作はない。親 null と変換失敗を区別する必要がある |
| 全項目の永続契約を比較する公開 API | [固定した選択と入力例を利用側 CI で照合](catalog-compatibility-review.md) | Restore 成功だけでは単位・意味・照合規則の互換性を保証しない。保存形式を変更しない |

[直接配置 #273](https://github.com/P-tan/StructuralInspection/issues/273) と [全項目の契約検査 #274](https://github.com/P-tan/StructuralInspection/issues/274) で追跡する。版付きの選択の保存・復元の保証は維持する。
