# 定義の共有と選択画面での利用検証

[課題 #314](https://github.com/P-tan/StructuralInspection/issues/314) の [製品実装 #317](https://github.com/P-tan/StructuralInspection/pull/317) を確認した。測定対象は変更前の `d8441415b037c420601e562835914ff30ea6d0ea` と変更後の `9a40e35c04bee8fb9ecd8cd01b9c9337580d6bf8`。2026-12-12、Linux x64、SDK 11.0.101、Release、.NET 10.0.16。割当は 1 回予熱後、同じスレッドで 1 回実行したときのマネージド割当バイト数。GC 後の保持量や時間短縮率は計測対象外。

## 実行結果

[変更前](si-main.txt) と [変更後](si-share314.txt)。同じ型の Left と Right を持つオブジェクトを n 段重ね、最下段に Value を持つ。項目数は 3 × 2ⁿ − 1。

| 段数 | 項目数 | 方式 | 変更前の構築 B | 変更後の構築 B | 右端まで開く B | 1 項目の準備・保存・復元 B |
|---:|---:|---|---:|---:|---:|---:|
| 14 | 49,151 | 生成 | 76,261,920 | 99,648 | 107,616 | 80,936 |
| 14 | 49,151 | Reflection | 79,407,936 | 106,288 | 107,616 | 80,120 |
| 20 | 3,145,727 | 生成 | 未実施 | 130,872 | 191,808 | 123,560 |
| 20 | 3,145,727 | Reflection | 未実施 | 139,496 | 191,808 | 122,744 |
| 24 | 50,331,647 | 生成 | 未実施 | 148,808 | 261,056 | 152,728 |
| 24 | 50,331,647 | Reflection | 未実施 | 158,648 | 261,056 | 151,912 |

- 構築は CreateFieldCatalog の呼び出し。変更前は過大な割当を避けるため 14 段まで。変更後は 30 段でも試し、3,221,225,471 件は Count に収まらず構築時に拒否された。
- 開く操作では GetChildren の直下の結果を配列にして右へ進み、最後は葉であることを検査する。最上位から末尾までの一連の費用であり、途中の段ごとに経路と ID を作るため、経路長に比例するという保証はない。全経路の一覧作成や全件の保存を高速化したものでもない。
- 準備・保存・復元は末尾の FieldReference を作り Prepare → Export → Restore するまで。最終的に 3 → 7 の変更が 1 件であり、その変更から同じ定義を引けることを検査した。選択した経路の比較に要した割当量は表に含まない。
- 同じコミットの通常の [API 性能回帰検査 .NET 10](fcosts-net10.0) と [.NET 11](fcosts-net11.0) は、ローカルの --strict で各 103 件すべて上限以内。時間比には実行環境による揺れがある。

## 再現

この記録を含むリポジトリのルートで次を実行する。別のビルド出力を使い、製品ソースの参照先を切り替える。

```sh
base=$(mktemp -d)
git worktree add --detach "$base/old" d8441415b037c420601e562835914ff30ea6d0ea
git worktree add --detach "$base/new" 9a40e35c04bee8fb9ecd8cd01b9c9337580d6bf8
for target in old new; do
  dest="$base/probe-$target"
  mkdir "$dest"
  cp eng/spikes/Catalog314/{Probe.csproj,Program.cs} "$dest"
  baseline=false
  if [ "$target" = old ]; then baseline=true; fi
  dotnet build "$dest/Probe.csproj" -c Release -warnaserror -p:TargetRoot="$base/$target" -p:Baseline=$baseline
  dotnet "$dest/bin/Release/net10.0/Probe.dll"
done
```

## 初見の利用者による確認

対象は 9a40e35 のローカルパッケージ 4.0.0-alpha.1、SHA-256 は `7abcc6525c72dfe6e6312fac81bd1ae2936b4061fd3f313916dab45e8c88cca3`。同梱 Skill を eng/skill_trial.py で展開した。開発履歴を渡さず、別々の新規エージェントが初稿を書いた。モデルの正確なビルド番号は不明。初稿のコードだけを評価側のプロジェクトに移し、資格情報を渡さず、新しい NuGet キャッシュと候補のみのローカルソースで復元。両方とも .NET 10 と 11 で警告エラー化ビルド、実行が成功した。各 1 回の試行で、成功率の推定や安定版の公開判定には使わない。

- [規定課題の初稿](first/Program.cs) と [結果](first/output.txt)。task.txt、SKILL.md、references の entrypoints.md、results.md、projection.md を参照した。固定 ID volume、表示名「送液量」、保存・復元、40 → 42 の変更 1 件、変更と投影行の逆引き、左右各 1 回の計算、Noise のみの変更 0 件を検査。計算回数の確認と副作用の回避を両立するため、参照ごとのカウンターは検証だけに用いた。
- [ツリー操作の追加課題の初稿](tree/Program.cs) と [結果](tree/output.txt)。SKILL.md、references の entrypoints.md、source-generator.md、inspection.md、results.md を参照した。Document → Peaks → 要素 → Area と入力なしで枝を開き、ID 7 の面積を取得。ID 8 の値も変わり順序も入れ替わる中で、ID 7 だけの 100 → 105 の変更と逆引きを検査。選択後も面積の親のパスがキーであることは初稿作成時の仮定で、実行時に確認した。

## 再帰する部品表の上限

[部品表のコード](depth/Program.cs) と [結果](depth/output.txt)。上と同じ開発版パッケージを .NET 10 / 11 で実行。親から子へ進む 1 本の鎖を作った。各部品は Id と Value、末端でも空の Children を持つ。親への逆リンクは `[InspectionIgnore]` で展開・比較から明示的に除外した。

- 生成・Reflection の両方で、1・127・128 個の部品をすべて列挙できた。末端の値を変えると差分がちょうど 1 件になった。
- 129 個では展開・比較のどちらも全列挙中に深さ上限の例外になった。部品オブジェクトと子の一覧が各 1 段、128 個で 256 段になるため。128 はこのモデルの結果で、すべての型の一律の上限ではない。
- 逆リンクの除外は、親への経路を比較しない設計でだけ使う。表示だけで隠しても、循環する入力を比較対象から外すことはできない。

## 既存シナリオの再実行

9a40e35 の同じローカルパッケージを [前回の監査手順](../Quality313/run.py) に渡し、初稿の再ビルド、比較 3,584 通り、例外共有と並行評価、文字列 8,000 通り、[負荷 6 条件](stress.txt) が通った。32,768 行の計算列をすべて比較すると GC 後の増分保持量は約 92.55 MB、グループごとに 1 行をキーで指定すると約 0.38 MB。これは入力を維持したままの単回の概算値。後者でも照合のために 65,536 個のキーを読み、計算は両側の合計で 128 回だった。今回改善したカタログの構築と、実データを展開した後の保持量は別に評価する。
