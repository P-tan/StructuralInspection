# 実行時に列が決まる分析レポート（#260、公開前の案）

## 利用の流れ

分析装置の種類で必要な補正列が変わる。モデルの全変更は従来どおり
`before.Compare(after)`、構造確認は `after.Inspect()` で行う。
帳票では生成済みのピーク一覧に、設定から決めた列だけを追加する。
以下はテストの DynamicRun（Rows は Id で照合）を使った利用案。
Define はこの検証、Inspect は #265 の内部実装。両方の公開は未決定。

```csharp
var calculated = new CatalogId("calculated");
var columns = FieldCatalog<DynamicRow>.Define(calculated, fields =>
{
    foreach (int factor in new[] { 2, 3 })
        fields.Field(new FieldId($"area-{factor}"), row => row.Area * factor);
});
var rows = new FieldReference(new("analysis"), new("Rows"));
var doubled = new FieldReference(calculated, new("area-2"));
var catalog = DynamicRun.CreateFieldCatalog()
    .ExtendElement(rows, columns, (DynamicRow row) => row);

var saved = catalog.Prepare(new FieldSelection(doubled, RepeatBinding.ByKey(rows, 7))).Export();
// 次回は保存したデータを復元する。定義を作るだけでは入力を読まない。
var view = catalog.Restore(saved);
var after = new DynamicRun([new(8, 10), new(7, 3)]);
var before = new DynamicRun([new(7, 2)]);
var values = view.Read(after);        // 行なし、途中の null、値を区別
var tree = view.Inspect(after);       // 単一帳票。存在する行のみ
var diff = view.Compare(before, after); // 左右の対応を保った比較
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var settings = new RenderConfiguration {
    Presentation = catalog.CreatePresentation(
        FieldFormat.For<double>(doubled, (n, c) => n.ToString("F2", c.Culture)))
};
var html = tree.Project().RenderHtml(context, settings);
var projected = diff.Project();
var markdown = projected.RenderMarkdown(context, settings);
var changes = projected.RenderHtml(context, settings);
```

列をすべて実行時に定義する場合も、選択以降は共通にする。

```csharp
var catalog = FieldCatalog<DynamicRun>.Define(new("analysis"), fields =>
    fields.Repeat(new("Rows"), run => run.Rows, row => row.Id, row =>
    {
        row.Field(new("Id"), x => x.Id);
        row.Field(new("Area"), x => x.Area);
    }));
```

集計条件だけが変わる場合は入力に条件を含め、定義は固定する（#263）。
個々の Read、Inspect、Compare 呼び出しは別の評価単位。同じ結果を複数の出力で使い回す。

## 判定

仮説は、型付きの取得規則を既存の生成スキーマに変換すれば、第二の評価器も比較器も不要というもの。
DynamicFieldTests で .NET 10 / 11 各 5 件成功。生成・Reflection・動的で同じ定義情報と選択を使い、
行の移動後の変更パス、取得値、親の null を照合。位置とキーの入れ子、Group、計算、
未選択項目の非評価、複数媒体の Getter 回数、生成済みの行への列追加、既存 Group への内部配置、
Comparer と ReportValue の書式も検査した。いずれかが異なる場合はこの変換を採用しない。

製品には既存スキーマを使う方針を推奨。コールバック終了時にメンバーをコピーするため Build を公開せずに済む。
構築を複数の工程で持ち回る用途では独立 Builder の方が扱いやすい。
このブランチはマージしない。サンプル全体のパッケージ検証、ID 衝突、キーの独自照合、
同じ型を繰り返す有限定義、ラベル、互換性の範囲、既存 Group への配置の公開可否は別途確認する。
