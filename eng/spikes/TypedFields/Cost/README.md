# 型付き項目を生成する費用の測定

.NET 11 SDK と同梱の Roslyn で、リポジトリ直下から実行する。各プロジェクトの中間ファイルもこの試行用ディレクトリ内に置く。

```bash
cd eng/spikes/TypedFields/Cost
dotnet build Cost.csproj --no-incremental -c Release -warnaserror --artifacts-path "$PWD/artifacts" --source https://api.nuget.org/v3/index.json
DOTNET_TieredCompilation=0 dotnet artifacts/bin/Cost/release/Cost.dll
```

`GenerateFieldCatalog` を付けた 1 クラスに `int` プロパティを 10、100、500 個置く。None は生成器なし、Original は既定の生成器、A は `SI_TYPED_FIELDS`、A+ はさらに対象クラスの `[GenerateTypedFields]` と `SI_SCOPED_ROWS` を指定する。A と A+ には [実際の補助型](../TypedField.cs) も含める。単一値だけのモデルなので、繰り返しの個数や階層による費用は測れない。

- `generated_utf8_B` は生成テキストの UTF-8 バイト数の合計で、BOM と手書きの補助型は含めない。`dll_B` は補助型を含む利用側の Release DLL の大きさ。参照先の DLL と PDB は含めない。
- 新しいコンパイルとドライバーでの初回を `fresh`、同じ入力での再実行を `noop`、関係のない別ファイルの式を 1 から 2 へ変更した後の再実行を `edit` とする。再実行では直前のドライバーを使い、生成物は入力に戻さない。
- `RunGeneratorsAndUpdateCompilation` の経過時間（μs）と呼び出しスレッドの割り当て量（バイト）を測る。モードの開始順を入れ替え、各条件で 3 回の予熱後に 15 回の中央値を列ごとに示す。構文木の準備、ドライバーの作成、検証は計時外。
- `emit` は、上の 3 回の生成後に初回の結果をコンパイルし、メモリ上に DLL を出力してバイト列を取り出す時間と割り当て量。生成時間とは別に測る。ビルド全体の時間やプロセス全体のメモリ量は分からない。
- 全実行で生成ファイル名と内容の一致を確認する。予熱中に生成 API の有無と列数を調べ、変更前後をコンパイルし、同じ入力の DLL がバイト単位で一致することも確かめる。時間や割り当て量に合否の閾値は設けない。
