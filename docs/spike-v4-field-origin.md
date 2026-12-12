# #261 論理項目への逆参照

## 仮説と利用場面

帳票の差分から設定画面の列に戻る。入力の再評価や全ノードへの ID 追加を避け、既存のカタログの定義と結果の元パスから該当する FieldReference を解決できるか確認する。同じ入力に対して選択を変えても、論理項目の定義は同じである。

```csharp
var comparison = prepared.Compare(before, after);
foreach (var change in comparison.Changes)
{
    if (catalog.FindField(change) is { } id && catalog.TryGetField(id, out var column))
        Console.WriteLine(column.GetDisplayName(context));
}
```

ここでの FindField は内部の試験用メソッド。公開署名は未決定。選択を直接読み取る場合は、すでに FieldValue.Selection.Reference があるため逆参照は不要。

## 検査項目

[テスト](../tests/StructuralInspection.Tests/FieldOriginTests.cs) で以下を検査する。異なる項目に解決した場合、または未選択 Getter を起動した場合は不採用とする。

- 元データの走査から得る Path と Node、変更の Path と片側のノード、投影行の Origin と Role を使う。表示名や Flatten 後の深さ、具体的なキー値、インデックスは論理項目の識別に使わない。
- 比較で追加・削除は存在する側、変更は変更後、並べ替えは繰り返し自体を参照する。辞書のキーだけを選んだ変更はキーを返す。キーと値を選んだ場合は比較に残る値側の項目を返す。変更件数は変えない。
- 辞書のキーと値は同じ実行時パスを持つ。キー専用の Scalar と AsEntries の MapKey はキー定義へ戻す。合成行 MapEntry、公開項目のないルートや合成用の親、未知のパスは null とする。
- カタログ合成後の完全修飾参照は、明示 ID と実効定義から取得する。元のプロパティ名や自動 ID 文法から復元しない。

## 実装上の制約

[実装](../src/StructuralInspection/FieldOrigin.cs) は定義のステップ列を末端からたどる索引を最初の逆参照時だけ構築する。索引構築と保持の上限は全定義の深さの合計に比例する。検索はパスの深さに比例し、Parent をたどるためキー比較・文字列の生成・パス配列の複製を要しない。並行初回アクセス時は同じ索引を一時的に複数構築し得る。製品化時には既存の表示用パス解決との共有や索引構築費用も評価する。

解決は同じカタログで取得した結果が前提。実際にその行が存在するか、別のカタログが偶然同じパスを持つか、元の Getter がどのデータに依存したかは判定しない。計算項目は計算結果の宣言に戻す。複数の項目を含む親の変更を選択した葉へ展開する機能は提供しない。FieldValue.Missing や NullAncestor の到達パスは葉を特定しないため、元の Selection を使う。

## 結果と採否

main の 0f8a5e2 を基に Release・警告エラーで FieldOriginTests を実行し、.NET 10 と .NET 11 で各 6 件成功。生成と Reflection の両方で辞書・疎な入れ子の照合を確認した。合成・Flatten・並行解決と行単位の計算項目・並べ替えは生成経路で確認した。単独の選択 Inspect との統合は別途検証する。

元パスと役割の組を使う方式を採用候補とする。パス単体で一意に解決する案は辞書で成立しない。公開時は、元カタログを呼び出し側が管理するか、結果側で所有関係を保証するかを先に判断する。このブランチは検証専用で、索引と試験用の入口はそのまま製品へ取り込まない。
