# 論理構造と公開 API の責務

[公開型と利用例](public-api-use-cases.md) を、構造を決める時点と結果を使う時点から見直す。
[#153](https://github.com/P-tan/StructuralInspection/issues/153) の監査。[公開範囲のレビュー](v4-surface.md) で今回の範囲と保留事項を区別する。

## 何を比較するか

型付き入力を明示した構造に従って展開し、比較結果を再利用する。
同じピークデータでも、目的に応じて定義を選ぶ。

- 装置の設定変更をすべて調べる場合、生成された Inspect と CompareStructure を直接呼ぶ。カタログの構築や項目 ID は不要。変更できない型では明示的な Reflection を選べる。
- 計算した補正値だけを監査する場合、[独立した View](../examples/ViewComparison/Program.cs) に値を宣言する。選択が必要なら MapSource で入力から変換する。元の面積と併記するなら [ExtendElement](../examples/PeakReport/Program.cs) で同じ行に追加する。
- 設置された装置に応じて列そのものが変わる場合、型付き Getter を登録する動的定義が必要になる。[#260](https://github.com/P-tan/StructuralInspection/issues/260) では既存の生成スキーマに変換する。Generator を使う通常経路に動的な列探索を追加しない。

いずれも取得した値を InspectionNode として扱い、Comparison から差分を読む。

## 選択画面の定義と入力ごとの値

[ピークの面積を選ぶ例](usage.md#定義のツリーから値をたどる) では、入力を開く前に `catalog.GetChildren()` で最上位に `Peaks` を表示する。`catalog.GetChildren(peaks.Reference)` が返すのは、ピーク 1 件の構造を表す `Group` 一つ。これを開くと `Area` と `Id` が並ぶ。測定したピークの件数はここでは関係しない。

選んだ葉と経路上の繰り返しに対する要素指定を `Prepare` で検証する。実際の行の存在や Getter の成功は入力を評価するまで分からない。同じ選択から、入力ごとの値を `Read`、実際の行を含むツリーを `Inspect`、測定間の差分を `CompareStructure` で取得する。表にするときは、何を 1 行とするかを表示側で決める。

## 公開面の判定

| 利用者の操作 | 現行の入口 | 判断と境界 |
|---|---|---|
| 定義をたどり、親子・値型・繰り返しを調べる | FieldCatalog、FieldDefinition、FieldRepetition | 定義と検索を担当。実際の値や行、並べた後の位置は保持しない。 |
| 元の項目を残すか決める | MapSource、Extend、ExtendElement | 入力変換、ルート拡張、行単位の拡張を区別。既存 Group への直接追加は親が null の場合も含めて別途検討する。 |
| どの葉と要素を読むか決める | FieldSelection、ElementSelector、Prepare | 位置とキーは元の繰り返しに結び付ける。WhereDisplayValue は明示した表示条件で対象行を選ぶ。表示文字列が行の同一性や値の等価性を決めることはない。 |
| 値を取り出す・構造を得る・変更を検出する | PreparedFieldSelection、Read、Inspect、CompareStructure | Read は選択順と欠損の診断に必要。Inspect は単独入力の選択ツリーを返す。左右の片方だけが条件を満たす場合も追跡するには、同じ選択で直接 CompareStructure する。 |
| 値に到達したか、測定できたかを区別する | FieldValue、ReportValue、WithVariant | 親が null、行なし、到達した値が null は別。到達した値の状態には [任意の補助型](../examples/MeasurementReport/Program.cs) か既存の独自型を使う。 |
| 許容する差を決める | WithComparer、WithVariantComparer | 論理項目単位の規則と、基本値・その他の状態の規則を分ける。元のドメイン比較・キー照合は維持する。 |
| 保存した項目を再利用する | Export、Restore | 版、参照、スコープ、キーの復元を検査。単位や計算式の意味が同じことは保証しない。[利用側の固定データ](catalog-compatibility-review.md) で比較する。 |
| 差分を残し、画面から列を隠す | ProjectionConfiguration | 非表示・順序・Flatten は表示に限る。未選択項目を評価対象から外したいなら Prepare に戻る。 |
| 同じ値を翻訳・書式化する | CreatePresentation、PresentationConfiguration | 前者は項目 ID から実効パスへの対応付けを担当。出力ごとの書式設定は後者を渡す。カタログに出力状態を持たせない。 |
| 帳票を出す | RenderConfiguration | 媒体・配置・展開範囲を指定。既存の投影を再利用し、集計や比較を追加しない。 |

## 変更の単位と評価の共有

[集計例](../examples/AggregateReport/Program.cs) ではデータと条件を一組の入力にする。平均、標準偏差、CV、件数はアプリが計算する。
条件や行数が変わっても同じ定義と選択を使う。左右で独立に集計し、結果が等価ならその列の変更はない。
対象の変化も検出する場合は対象 ID を別の項目として含める。固定集合を比較するなら同じ条件を左右に明示する。

中間結果は入力ごとの型付き View で共有する。Read、単一の展開、CompareStructure の別々の呼び出しは評価を共有しない。
同じ比較から変更を列挙し、投影して複数媒体に出す場合は比較結果を保持する。任意の Getter 間で共通の計算を自動検出しない。

## ID と位置

保存した FieldReference は列の識別子。比較の InspectionPath は実際の行を含む位置。
投影上の位置は Flatten や並べ替えで変わる。辞書のキーと値は元の位置だけでは区別できない場合がある。
TryGetField は取得元のカタログ、元のパスとノードの役割を確認する。計算列の ID を解決しても、計算式が参照した入力の一覧は得られない。
