# 型付きの行指定が生成量とコンパイルに与える影響

同じ一覧の要素を選ぶ記述を短くしたとき、型・プロパティ・生成量が列数と一覧数に対してどう増えるかを調べる。検証用ブランチのルートで実行する。

```sh
dotnet build eng/spikes/TreeSelection/Cost -c Release -warnaserror
DOTNET_TieredCompilation=0 dotnet run --project eng/spikes/TreeSelection/Cost -c Release --no-build
```

コンパイルだけを確認する場合は run コマンドの末尾に `-- --smoke` を付ける。各条件を 1 回ずつ実行し、時間は集計しない。

- `Current` は既存の `Model.Fields.Peaks.Area.Select(Model.Fields.Peaks.ByKey(1))`。ほかの 2 案は `Model.Fields.Peaks.ByKey(1).Area`。解析時の定義シンボルは `Struct` が `SI_TREE_STRUCT`、`Extension` が `SI_TREE_EXTENSION`。各式を別アセンブリから呼び出して `FieldSelection` として返せるか確認する。
- `lists` 個の一覧で同じ要素型を共有する。各要素は int のキー Id と、Area を含む `cols_excl_key` 個の int 列を持つ。全案で `TypedFields = true` を有効にする。
- `generated_utf8_B` は生成テキスト合計の UTF-8 バイト数。BOM は含めない。`dll_B` はモデル DLL のサイズ。公開型と公開 getter のあるプロパティはモデル DLL のメタデータから数える。コンパイラが生成する公開型も含む。`delta_*` は同じ入力の Current からの増分。呼び出し側は測定に含めない。
- 同じプロセスで各案を 3 回予熱し、先頭の案を順に入れ替えて各 9 回の中央値を取る。毎回新しいドライバーで生成・コンパイル更新を行い、次に DLL をメモリへ出力する。出力時の計測には配列へのコピーを含む。時間はマイクロ秒、割り当ては実行スレッドのバイト数。構文解析と参照解決の準備、別アセンブリの確認、サイズ集計は計測外。
- 生成テキストと DLL は同じ条件で毎回一致することを確認する。時間は実行環境や同時負荷の影響を受ける。アプリの実行時間、IDE の増分編集、利用者の操作時間はこの検査の対象外。
