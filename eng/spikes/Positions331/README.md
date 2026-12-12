# 時間切れになった位置照合の追試

対象は [製品 PR #332](https://github.com/P-tan/StructuralInspection/pull/332) の d899dfee811b84f0cbcff3983ece38ea77151221。Linux x64、SDK 11.0.101、Release、net10.0。

[変更前の追試](../Review320/mutation)では旧ループに監視を足して、停止しない入力を特定した。今回は製品のループが左右の選択件数の和で反復を打ち切る。旧 9 件のうち同じ位置に適用できる 7 件を 1 件ずつ入れ、製品が時間切れの前に失敗し、元に戻すと成功するか調べた。旧 while の条件を変える 3889 と 3893 は対応する条件自体がないため対象外。文の削除は空のブロックで表した。

## 再現

対象コミットの独立した作業コピーで tests/StructuralInspection.Tests を restore した後、コピーのルートからこのディレクトリの [replay.py](replay.py) を Python 3 で実行する。検査中は InspectionComparison.cs を上書きするため、編集のある作業コピーでは実行しない。最後に適用前の内容に戻して再検査する。

[結果](results.txt) は 7 件すべてで新しい上限の InvalidOperationException を検出。末尾の 0 は復元後の合格。過去の Stryker スコアの更新や全変異の再実行ではない。Dafny の集合分割との照合は別途 [formal ジョブ](https://github.com/P-tan/StructuralInspection/actions/runs/48982267905/job/150657644607) で成功。

同じコミットの [API 性能検査](https://github.com/P-tan/StructuralInspection/tree/d899dfe/benchmarks/V4ApiCosts) も --strict で実行。[net10.0](strict332-net10.0.log) と [net11.0](strict332-net11.0.log) は各 111 件で上限超過なし。位置照合の全条件の性能を保証するものではない。
