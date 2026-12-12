# 入れ子の項目選択の検証（#297）

基点は 8eceda2。比較 API の改名とは独立した実験で、このブランチはマージしない。

仮説は、全件を含む各範囲を明示すれば、親をたどるだけで同名の項目を取り違えずに選択できること。実行はリポジトリ直下から次のとおり。

```sh
dotnet run -c Release --project eng/spikes/ChainProbe -f net10.0
dotnet run -c Release --project eng/spikes/ChainProbe -f net11.0
```

- 条件は付属の Program.cs の検査がすべて通り、TypedFieldCompilationTests で範囲の欠落やキー型の誤りがコンパイル時に検出されること。
- ローカルの .NET 10 と 11 で生成と Reflection の両方が成功。2 件の測定、ピーク数は順に 1 件と 2 件。全測定の全ピークは 10, 20, 30、測定 3 の全ピークは 20, 30、全測定の先頭は 10, 20。範囲を省くと CS1503。グループ、同じ型の別パス、表示後の検索、取得回数、値の null、親の null、位置の欠損、固定 ID、ユーザー項目 Binding を確認。
- JSON の名前を変更すると開発中の旧データはそのままでは読めず、マッピングで復元可能。v3 安定版にはこの API が存在しない。合意に従い製品には移行コードを加えず、C# と既定 JSON の両方を ElementSelectors に統一する。選択データの版は 1。
- 採用対象は明示的な All と型付きの連鎖。実行時に追加する項目は ElementSelector と FieldSelection を使う。実験のコードを直接統合せず、製品 PR で再検証する。任意の再帰展開や辞書の型付き生成は対象外。生成量は項目数と経路数に依存する。
