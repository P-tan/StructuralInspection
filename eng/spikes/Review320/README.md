# どの状態を共有し、何を保持するか

[#320](https://github.com/P-tan/StructuralInspection/issues/320) の切り分けと [#313](https://github.com/P-tan/StructuralInspection/issues/313) の追試。現行は main 767dc31 と同じソースの fd038dc。試作は検証専用で、main に未反映。

- [比較の保持量](#比較の保持量) は、追加の要素 View を使わない選択から改善できる。選んだ計算列を比較する場合も削減余地がある。
- [ノード単位の型共有](node/README.md) は可能。経路を型引数にも持たせれば、一覧の取り違えをコンパイル時に検出できた。実際のジェネレーターの出力量、コンパイル時間、AOT サイズはこの例から予測できない。自動カタログで再帰を受け付けるには、有限の Fields と任意の深さの経路の関係を決める必要がある。
- [変異テスト](mutation/README.md) では時間切れ 9 件すべてで進行不良を再現。元の位置照合は対象 256 組すべて正常。元の監査から当該ファイルの変更はなく、現行でも再現結果が一致した。Stryker 全体の再実行はしていない。

## 比較の保持量

[測定コード](heap/Program.cs) は [前回の監査](../Quality313/README.md) と同じ 64 組 × 512 行を左右それぞれに用意。両階層ともキー照合。全件で変更は 32 件。各組の末尾だけを選ぶ key は 16 件。MB は 10⁶ B。入力と準備済み選択を保持し、HasChanges と全差分の配列化後、投影前に GC.GetTotalMemory(true) の増分を測定した。片側 2,048 行で予熱後、各条件を別プロセスで 1 回測定。ピークやプロセス全体の使用量、保証値を示すものではない。

|選択|現行の保持増 MB|試作の保持増 MB|現行の差分配列だけを残した増分 B|
|---|---:|---:|---:|
|base 元の列、拡張なし|3.27|未測定|30,592|
|raw 元の列、拡張あり|58.08|3.33|30,640|
|all 拡張した計算列|92.54|67.37|31,512|
|direct 同じ計算を元の列の Getter で実行|3.28|未測定|30,592|
|key 拡張した計算列、各組 1 行|0.38|0.29|25,272|

[現行](heap/baseline.txt) と [試作](heap/compact.txt)。compare_B はスレッドの累積割当量で、all は 273.89 → 238.11 MB。live_B が上表の保持増。差分だけの測定は Markdown と HTML を各 2 回出力し、比較本体と投影を参照しなくなった後。今回は単一値の変更だけであり、追加や削除で子を含む場合は結果から部分木を保持し得る。差分を配列にしても比較中のピークは減らない。再列挙と再表示で評価回数が増えないこと、キー・変更前後の値・表示対象を検査した。

### 原因を分ける

1. raw と base の入力・選択・結果は同じ。どちらも追加 View の生成は 0 回。CatalogPlan.MountElement が MapElementViews で行を置き換える際に TypedRows を外すので、元の列だけでも型付きの列比較を使えない。[ヒープの参考件数](heap/counts.txt) では AlignmentNode が 130 → 65,666 個、Scalar が 64 → 65,536 個になる。
2. all はさらに行の下に View を置く。変更のない行にも左右のグループ、遅延評価のページ、比較用のノードとパスが残る。Group は 131,332 個、AlignmentNode は 98,434 個。direct は同じ Map().Total を同じ 65,536 回呼ぶ。計算自体が大きな保持量を必要とするわけではない。direct はパスや識別子が変わる対照実験であり、既存の選択との置換はできない。
3. [試作](heap/compact.patch) は元の直接列だけを明示選択した場合に型付き列を再利用し、同じメンバーの単一列レイアウトを共有し、子が 1 件ならページと配列を小さな保管領域に置き換えた。既存テストはローカル Release で .NET 10 / 11 各 879 件合格。製品化前に比較器の上書き、複合 View、並行評価・例外、単一要素以外の速度の回帰を追加確認する。拡張した計算列を列単位で評価し、表示時まで階層の生成を遅らせる案は未検証。値と例外の再利用、経路、null を維持できることが条件。

### 再現

Linux x64、SDK 11.0.101、.NET 10.0.16。現行パッケージ SHA-256 は `2c57ed91624eaf013b1d663eac1f992c50215e3d9dc3900cb42eac7f78ddc445`。試作は `ca3144f0c91d260af81ddc4b533b0bfbd886362a9772de43ade07e4105e33d3b`。いずれもローカル専用の 4.0.0-alpha.1。再ビルド時はコミットと作業ツリーも確認する。

この README のあるディレクトリで実行する。対象ソースを別の空の作業ツリーに用意し、各条件で空のパッケージキャッシュを使う。

```bash
probe=$PWD
for version in baseline compact; do
    work=$(mktemp -d)
    git worktree add --detach "$work/src" 767dc31
    if [ "$version" = compact ]; then
        git -C "$work/src" apply --unidiff-zero "$probe/heap/compact.patch"
    fi
    (cd "$work/src" && dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release -warnaserror -o "$work/feed")
    for app in heap node; do
        cp -R "$probe/$app" "$work/$app"
        (cd "$work/$app" && dotnet restore -s "$work/feed" --packages "$work/cache" -warnaserror &&
            dotnet build -c Release --no-restore -warnaserror)
    done
    (cd "$work/heap" && for mode in base raw direct all key; do
        dotnet bin/Release/net10.0/Stress.dll "$mode" 64 </dev/null
    done)
    (cd "$work/node" && dotnet run -c Release --no-build)
done
```

別プロセスで heap のビルド先から `python3 collect.py all raw base`、`python3 report.py all.txt raw.txt base.txt`。dotnet-gcdump 10.0.750501 を PATH に置く。.NET 10 はイベント欠落の可能性があるので、型別件数は補助データとし、バイト数は計測ツールを接続せずに取得した。ヒープダンプは保存対象外。
