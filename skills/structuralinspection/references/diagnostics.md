# 診断・実装の検証

## 診断と検証

SI001: 非対応の構造。宣言型、アクセス可能なメンバー、非対応コレクションを確認。明示 Atomic は型の等価性が用途に合う場合に限る。
SI002: 表示リソース型・キー設定を確認。SI003: 登録したリソース定義を確認。部分翻訳や外部アセンブリも考慮する。
SI005: Formatter の型・Target・アクセス可能性・IPresentationFormatter<T> の実装を確認。
診断メッセージの詳細に従い、警告抑制や暗黙の Reflection フォールバックで回避しない。

Generator の実際のコンパイル、既定・設定付き・Reflection（対象環境のみ）の意味論、直接 CompareStructure と取得済み snapshot の CompareStructure を検証する。空コレクション・null・NaN・キー重複・並べ替え・非表示差分・複合キー・カルチャ・表示衝突・HasChanges の短絡を必要に応じてカバー。Native AOT は生成経路で実際に publish/run する。


## 実装レビューのチェック

- 固定のルールを属性で宣言できないか最初に確認したか。Builderで属性の内容を二重管理していないか。Source Generatorを優先し、属性なしのReflectionを安易に選択していないか。

- 比較対象を隠したいだけなのに InspectionIgnore を使っていないか。変更なし判定に投影結果の行数を使用していないか。
- キーの安定性・一意性・非null、Comparer の等価性とハッシュの整合、宣言型の一致を確認したか。
- Reordered を追加/削除のパッチとして扱っていないか。表示位置と元位置・元Pathを混同していないか。
- 元の Scalar(null) とノード不在を区別したか。表示文字列を元の値や Identity として扱っていないか。
- 適切なカルチャと型付きFormatterを使い、衝突を通知しているか。設定変更時に再Inspect/CompareStructureしていないか。
- 実パッケージでコンパイルし、用途に対応する期待差分、境界値、表示結果のアサーションをテストしたか。Native AOT 対象なら Reflection を使用せず生成経路で publish/run したか。

