# #287 のスカラー差分に関する測定記録

4,096 個の値がすべて変わったとき、差分列挙の割当量はキー付きの Peak で生成 24.6% 減、Reflection 17.9% 減。位置照合の int 配列では両方 56.1% 減。経路や条件で時間はばらつく。

- [変更前 8f5ff2b](https://github.com/P-tan/StructuralInspection/commit/8f5ff2b23aa4e152041c3a62eb3ca4f41e3ad489) と [変更後 490652b](https://github.com/P-tan/StructuralInspection/commit/490652bd5b39819ce746dcc86860510f4522f925)。[全測定値と評価](https://github.com/P-tan/StructuralInspection/issues/125#issuecomment-7646334565)。
- [変更後と競合 4 製品の比較](competitors/summary.md) と [全 160 条件の絶対値・相対値](competitors/v4-relative.csv)。SI 生成を 1 とする。各製品が返す情報の範囲は異なる。[機能と適用条件](../../../docs/v4-competitors.md#機能の星取り表) も確認する。
- このブランチは測定記録用。製品へのマージ対象外。GitHub Actions の測定とは独立に、Debian 13 x64、Xeon Platinum 8573C、.NET が認識する CPU 数 4、SDK 11.0.101、.NET 10.0.16、Release で実行した。

## 記録ファイルの読み方

前を base、後を head とし、各組で別プロセスを使った。時間は µs、割り当ては現在のスレッドの B/op。通常の測定は 5 バッチの中央値を各版 2 回分で平均した。

| ファイル | 実行順 | 入力と操作 |
|---|---|---|
| base-1.md など | base-1 → head-1 → head-2 → base-2 | CompetitorComparison の `--si-only`。2 は `--reverse` を追加 |
| *-paired.md | 同上 | [V4PairedComparison](../../V4PairedComparison/run.sh) の Program.cs を両版とも V4 でビルドして 4096 を渡す |
| *-recheck.md | head-3 → base-3 → base-4 → head-4 | 追加検証。Program.cs に [差分](recheck.patch) を適用して測定を 6 条件に絞り、予熱 128 回、15 バッチの中央値を使った |
| competitors/forward.md と reverse.md | 正順 → 逆順 | 変更後のみ。他社を含めた結果。aqua-graphcompare はリソース予算上 128 件のみ |

## 競合比較を再実行する

測定記録のブランチのルートから実行する。専用の一時作業ツリーに今回の固定コミットとパッケージハッシュを設定する。既存の記録を再集計する場合は再測定の reproduce.sh を省き、記録ディレクトリのコピーを report.py に渡す。

```bash
set -euo pipefail
work=$(mktemp -d)
git worktree add --detach "$work/source" 490652bd5b39819ce746dcc86860510f4522f925
tool="$work/source/benchmarks/CompetitorComparison"
cp benchmarks/results/490652b/competitors/dependencies.json "$tool/"
bash "$tool/reproduce.sh" "$work/results"
python3 "$tool/report.py" --from-run "$work/results"
cat "$work/results/summary.md"
```

集計後は一時作業ツリー内の dependencies.json を元に戻し、git worktree remove でその作業ツリーを外せる。
