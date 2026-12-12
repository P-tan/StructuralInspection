# 祖先列挙の割当量

繰り返す型を使うときに、各祖先のパスをたどるために全セグメントの文字列配列を毎回作る必要があるかを調べた。

[検査コード](https://github.com/P-tan/StructuralInspection/blob/5e7dc87/benchmarks/V4ApiCosts/Program.cs) は両版で同一。変更前の 3e56022 の作業コピーでも 5e7dc87 の benchmarks/V4ApiCosts/Program.cs を使い、各コピーで Release ビルド後に net10.0 と net11.0 の V4ApiCosts.dll を実行した。Linux x64、SDK 11.0.101。列挙が返した件数を検査する。次の値は一度の列挙に割り当てたマネージドメモリ（B）。時間は他のビルドも動いていたので判断材料に含めない。

| ランタイム | 経路 | 3e56022 | 5e7dc87 | 上限 |
|---|---|---:|---:|---:|
| net10.0 | Shared.GetAncestors | 15,200 | 3,248 | 98,304 |
| net10.0 | Shared.DeepAncestors | 1,728,624 | 148,704 | 524,288 |
| net11.0 | Shared.GetAncestors | 15,200 | 3,248 | 98,304 |
| net11.0 | Shared.DeepAncestors | 1,728,624 | 148,704 | 524,288 |

二分木の右端から 9 件を取得する条件と Next が連なる再帰定義から 128 件を取得する条件を別に測った。後者は改善前に上限を超えた。セグメントの分割を span で処理し、解決済みの親と辺を再利用すると両方で上限内に収まったため採用。親をすべて求めたときの ID 全体の文字数は深さの二乗で増える。
