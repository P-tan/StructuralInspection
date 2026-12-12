# Diffベンチマーク

`dotnet run --project benchmarks/DiffBenchmarks -c Release`で実行する。基準はb10675f7ae8dcf9d3e80668494cd258e051ce853の実際のEagerランタイム・Generatorで、衝突を避けるため名前空間のみ変更している。両バージョンを同一プロセス内の等価な入力で比較する。Fullは不変コレクションへの実体化、Anyは最初の変更での短絡を計測する。Sequence・キー付きケースについて変更なし、先頭、末尾、全件変更を対象とする。交互に実行する7回の校正済み測定から実時間とスレッドローカルな割り当てバイト数の中央値を報告する。この軽量ベンチマークはBenchmarkDotNetや統計的有意性検定ではない。共有CI runnerにはノイズがある。PR CIは結果表をsummaryとArtifactへ出力する。代表的なハードウェア・データセットで測定せず本番レイテンシを推定しない。

## 項目選択

生成と Reflection それぞれで、キー付きの 4,096 行から末尾の 1 行を ByKey と Where で選ぶ場合、All で全行を選ぶ場合を測る。Where は ID を条件に使い、読み取り・比較の対象は Value とする。各行のキーは固定し、比較時は全行の Value を変更する。カタログの生成と Prepare を計測から除き、毎回新しい Read の結果または CompareStructure の Changes を最後まで列挙する。実行前に取得件数と差分件数を検証する。ByKey でも入力ごとのキーの一意性確認と索引作成が必要になる。

## 過去の計測結果

N=4096におけるメタデータの割り当て量（Inspect / 全列挙、byte）：既定 491936 / 1049112、Formatter 655776 / 1376792、カスタムComparer 786976 / 1639024、両方 950816 / 1966704。[CI計測](https://github.com/P-tan/StructuralInspection/actions/runs/47698170521)。共有runnerでの探索的な時間計測は正しさのゲートではない。
