# 競合ライブラリ比較

[v4 の機能比較と測定結果](../../docs/v4-competitors.md)・[全条件の数値](v4-measurements.csv) を参照。キーと元位置を区別するため、v4 の再測定では先頭の ID を 10,000 に変更した。旧測定と直接比較する際は注意する。

同じ変更を検出する場合のコストと、各ライブラリの機能・制約を検証する。初回は公開済みStructuralInspection 3.0.0、v4監査は固定v3.0.0ソースと現行v4ソースを対象とし、生成経路・Reflection経路を独立測定。競合のバージョンは固定する。製品の依存関係には追加しない。

## 記録済みの v4 比較を再実行する

[測定値](v4-measurements.csv)と[相対比較](v4-relative.csv)の対象は、[cbd429dd8a437995c77ec9ce3dee4922de5c90f5](https://github.com/P-tan/StructuralInspection/commit/cbd429dd8a437995c77ec9ce3dee4922de5c90f5) の StructuralInspection 4.0.0-alpha.1。比較コード、モデル、生成器、本体をこのコミットから取り出す。履歴更新に合わせて、測定時と同一の Git ツリーを持つコミットを指定した。CSV の SICommit はこの再現用の参照先を示す。測定値は変更していない。

Linux x64 で Bash、Git、tar、Python 3、.NET SDK 11.0.101、Microsoft.NETCore.App 10.0.16 を用意する。元の測定環境は Debian 13、CPU は 4 個として認識された。NuGet.org にアクセスでき、上記コミットを含むリポジトリのルートで実行する。浅いクローンで対象コミットがなければ `git fetch origin cbd429dd8a437995c77ec9ce3dee4922de5c90f5` で取得する。

```sh
bash benchmarks/CompetitorComparison/reproduce.sh /tmp/si-competitors-run
python3 benchmarks/CompetitorComparison/report.py --from-run /tmp/si-competitors-run
```

- 出力先は親ディレクトリが存在し、まだ作成されていないパスを指定する。既存ディレクトリへの再実行は拒否する。失敗した場合は別名でやり直す。
- [reproduce.sh](reproduce.sh) は `git archive` を一時ディレクトリに展開し、SDK の自動繰り上げを無効にする。NuGet.org から復元し、本体、生成器、ベンチマークの版と [dependencies.json](dependencies.json) を照合する。元の復元結果から直接・推移依存と生成器用を含む 23 パッケージの ID、バージョン、NuGet コンテンツハッシュ（`project.assets.json` の `sha512`）を固定した。追加・不足・不一致がある場合はビルド前に停止する。署名付き nupkg 全体のファイルハッシュとは異なる。
- Release ビルド後、指定の .NET ランタイムで実装の実行順を変えて 2 回測定する。生の結果は `forward.md` と `reverse.md`。両方のプロセスが成功した時点で `dependencies.json` を出力先へコピーする。リポジトリの測定結果は更新しない。
- 同じ版・入力・計測方法でも時間と割当量は変動する。別マシンで再実行する場合は CPU、OS、同時負荷を記録し、同じ実行内で比較する。現在の開発版を評価するワークフローは下記「v4 再測定」を参照。

## 初回実験
- CompareNETObjects 4.84.0: https://www.nuget.org/packages/CompareNETObjects/4.84.0 （全件取得時MaxDifferences=int.MaxValue、存在判定は1、キー照合を明示）
- SmartObjectDiffKit 1.0.1: https://www.nuget.org/packages/SmartObjectDiffKit/1.0.1 （DiffKey、設定済みdifferを再利用）
- ObjectDiff.Net 0.3.0: https://www.nuget.org/packages/ObjectDiff.Net/0.3.0 （MatchCollectionElementsByKey）
- StructuralInspection 3.0.0: https://github.com/P-tan/StructuralInspection/releases/tag/v3.0.0 （SHA-256固定）

同じ不変モデル、個別に構築した左右インスタンス、キー照合を使う。128/1024/4096要素、変更なし・先頭・末尾・10%・全件を測る。タイミング前に期待する変更件数、変更種別、パスのキー、メンバー、元値と新値、重複なし、存在判定を確認し、不一致/例外は順位から除外する。型付き差分と文字列差分の情報量は同一とは限らない。Fullは各ネイティブAPIの全件結果、Anyは利用目的の等価性のみを比較する（内部短絡の有無は異なる）。生成・Reflection・競合のウォーム比較と現在スレッド割当量を測定、中央値・最小・最大を記録する。入力構築、設定構築、正規化・検証は時間外。Anyでは共通計測ハーネスのboolボックス化が含まれる。GCの全プロセス割当/保持量・コールド起動・信頼区間は未測定。共有CIランナーの数値は予備測定であり厳密な統計的優劣とはしない。

純粋順序変更、キー追加削除変更、空コレクションのネイティブイベントは別に観察する。CompareNETObjectsの差分種別はアダプターの便宜的なModifiedラベルであり、ネイティブ分類ではない。異なるセマンティクスの速度は直接比較しない。

## 検証範囲
`dotnet run -c Release -- --features-only` で時間計測を省き、キーの重複、入れ替え、階層、辞書の欠損と null、多次元配列などを確認できる。複合キー、カスタム Comparer、循環、初期化・保持メモリ、AOT、帳票の実装工数を全製品で比較する場合は追加検証が必要になる。実測・ドキュメント確認・未確認を区別し、競合の公開契約外の機能を不存在と断定しない。差分出力のパス表現と変更件数の違いは個別報告する。初回のCI計測結果は暫定で、仕様差の検証を経て採用判断を行う。

追加実験: aqua-graphcompare 1.4.0（https://www.nuget.org/packages/aqua-graphcompare/1.4.0）。ObjectKey属性、GraphComparer.Compare、Deltas、Breadcrumbの元オブジェクト・プロパティを使い検証する。空コレクションの両側の実行時型をPeak[]に統一する（初回実験ではコンパイラ生成コレクション型の違いが混入）。aquaは差分時の表示値生成を含むため、実行経路の情報量とコストの差に注意する。

## v4 再測定

v3.0.0の固定コミット df30e847e83b625880810cf7da89ccc991d2a375 とv4を同一runner、同一SDK、同じモデルで独立Consumerとしてビルドする。v3は直接Diff、v4はCompareStructure.Changes/HasChanges。競合パッケージは初回と同一バージョンに固定。初回のv4監査はv3→v4全競合→v4 SIのみ逆順→v3 SIのみ逆順。#185〜#187の最適化後の監査ではv4の逆順プロセスでも全競合を測定する。各ライブラリを独立2プロセス×5バッチで評価し、順序効果・プロセス間変動を確認する。v4のネイティブ変更列を配列化するFullと存在判定を測る。結果の意味論が一致しない場合はランキングから除外する。配布済みパッケージを再取得・再配布しない。測定値の解釈は比較単位と結果の情報量を明記する。

最適化後の再測定対象: #185 Scalarブロック比較、#186 compact key alignment、#187 typed key indexを統合済みのv4。#188の専用差分キャッシュは不採用。競合の再測定は同一runner内の結果のみを比較する。
