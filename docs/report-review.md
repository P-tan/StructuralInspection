# ポンプの帳票から項目設定に戻る

[実行例](../examples/ReportReview/Program.cs) は装置の流量と運転時間から送液量を計算する。
`dotnet run --project examples/ReportReview -c Release` で実行できる。
元のモデルで変更されたのは時間。帳票で変更されたのは送液量で、流量は等しい。

## 現行 API での結果

1. ポンプの下に流量と計算列を並べる。独立した動的 View なら Group と Field を使う。生成カタログと共有する項目は、同じ意味の列に同じ明示 ID を割り当てる。親の表示名や比較パスの文字列は保存しない。
2. 旧設定を Restore する。アプリのテストで、旧設定、計算列の型と親、入力と期待値を固定する。流量 2 mL/min で運転時間が 5 分から 6 分になれば、送液量は 10 mL から 12 mL になる。単位や式を変えたとき、ID と型が同じでもこのテストで発見できる場合がある。
3. 差分を表示し、変更行から設定画面に戻る。比較と HTML 表示で計算は左右各 1 回。変更後の値を Read し直す場合は 1 回増える。TryResolveField は取得済みの変更や投影行を使い、同じ計算を繰り返さない。

## 変更と投影行から設定画面を開く

```csharp
foreach (var row in comparison.Project().EnumerateRows())
{
    if ((row.After ?? row.Before) is { } visible &&
        catalog.TryResolveField(visible, out var field))
        Console.WriteLine(field.Reference);
}
```

- 取得時と同じカタログのインスタンスを使う。旧設定を復元して比較した場合も同じ。設定画面用にカタログを再構築する場合は、先に元のカタログで FieldReference を取得してから、新しい側の TryGetField に渡す。個別の値を Read 済みなら Selection.Reference が使える。
- 表示上の並びや翻訳した名前は識別に使わない。辞書ではキーと値の元パスが同じになる。AsEntries で表示したキーと値は別々の項目に戻る。キーのみと値のみの別々のツリーを比較すると、両側の項目が異なるため変更からの逆引きは false になる。各側の行からは個別に取得できる。見出し、仮想ルート、名前空間用の親には対応する定義がない。
- 画面を介さない差分ログでは TryResolveField(change, out var field) を使う。並べ替えは列の繰り返し自体、追加・削除は存在する側に対応する。辞書のキーと値を両方選んで 1 件の変更となる場合は値側の定義に戻る。計算列の参照が示すのは計算結果の項目で、依存するプロパティの一覧は含まない。
- モデルの直接比較、無関係なカタログ、別のカタログから取得したツリー同士の比較では false を返す。実行時の由来は保存しない。Path の等価性や変更の件数にも影響しない。

## v4 の範囲を判断する材料

- [#260](https://github.com/P-tan/StructuralInspection/issues/260) の直接配置は、生成済みのすべての列とその構造を保ち、既存の親の直下へ新しい列を足すときに必要になる。帳票の対象列を自分で決める場合はこの例で足りる。元の全列を保って別の親に追加する場合は Extend が使える。
- [#261](https://github.com/P-tan/StructuralInspection/issues/261) の逆引きはこの例で使用している。
- [#150](https://github.com/P-tan/StructuralInspection/issues/150) の全項目検査は、保存例に現れない列まで継続的に保証したい場合に必要になる。[既存のテスト例](catalog-compatibility-review.md) は実際に保存した選択と既知の入出力の検査を扱う。未使用の列の廃止や任意の計算式の等価性までは検証できない。
