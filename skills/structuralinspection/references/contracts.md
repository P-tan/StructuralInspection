# API利用契約（v3）

## 比較と結果

宣言型に基づく構造展開。入力は不変・非循環で Getter、Comparer、キーセレクターが安定し副作用がないこと。任意の実行時派生型や未知の比較ポリシーは推測しない。値の比較と表示は独立。

- `InspectionNode.Scalar` は Value / DeclaredType、`InspectionNode.Group` は Kind / KeyType / Children。InspectionArray<T> は読み取り専用・順序付き値等価、default は空。直接生成や変更は不要。
- PathSegment.Root / Member(Id) / Key(Value, KeyType) / Index(Position) は比較用の同一性。InspectionPath.Root は空。パスの通常列挙は root-first。GetChildren / EnumerateNodes / EnumerateScalars / TryGetNode は元スナップショット用。部分木を起点とした列挙の Path は相対パス。null Scalar と欠損を区別する。
- Change.Added / Removed / Modified / Reordered はパターンマッチで処理。Reordered は残存キーの相対順序の変化であってパッチ操作ではない。等価キーの実表記は左右で異なり得る。Change.Path は比較用アドレス。GroupKind の Object / Map / Set は順序に依存しない（OrderedDictionary の順序付き Map では相対順序も比較される）。
- 対応 BCL 辞書・集合の有効比較ポリシーは保持する。未知の辞書・集合のポリシーを仮定しない。シーケンスは宣言型の既定等価性、明示 Equality を使える。

## 設定

`InspectionOptions.CreateBuilder()` で比較の対象・展開・等価性・キーを設定し Build。For<T>() / Member(x=>x.Property) / Elements<T>()。Key は直接メンバー、KeyBy は型付き計算キー（タプル等）。キーは安定、非null、一意。Comparer の等価性・ハッシュは整合させる。メンバー設定 > 型設定 > メンバー属性 > 型属性 > 既定。要素キーはコレクションメンバーの Elements 設定 > 要素型設定 > InspectionKey > 位置。InspectionIgnore は元データから除外する。非表示だけなら ProjectionIgnore を選ぶ。

`ProjectionOptions.CreateBuilder()` は Ignore/Include、Order(int?)、Flatten(bool enabled=true,bool composeName=false,string separator=".")、AsList、AsEntries、OriginalShape、DisplayKey(DisplayKeyKind, memberId)、ResetDisplayKey。For<T>(), Member, At(元Path)。属性 ProjectionIgnore / ProjectionFlatten / ProjectionAsList / Display.Order も使用できる。Flatten は Object の直下の Object を展開、null は省略、空 Object は保持。表示用キーは元 Identity・元位置・投影位置・元メンバーID のいずれか。表示キーは照合に影響させない。AsEntries は合成 MapEntry / MapKey / 値を表示し、新規 Change を作らない。

ProjectedComparison.Before / After は nullable、Changes は元の Change と Visibility の全組。Hidden / PartiallyVisible / Visible を区別。ProjectedNode.Origin は片側の元ノード・元Path・元位置、Index は投影位置。Source は左右の元 Node/Path/Index、DirectChange、RelatedChange、IsBoundary を保持し、同じ投影内の対応する行は共有 Source で照合する。子列は IEnumerable<ProjectedNode>。再列挙時の行参照や内部実体化方式を仮定しない。

`PresentationOptions.CreateBuilder()` は For<T>() / Member / At(元Path) の DisplayName / Label / Formatter、コレクションメンバーの Elements<T>() / Keys<T>() の Formatter。型付きスコープでは Formatter の型を固定する。型スコープの Formatter は同じ宣言型の値・キーに適用。元Pathの At(path) だけは Formatter<T> / KeyFormatter<T> / UseDefaultKeyFormatter を提供する。指定した宣言型が対象の元ノード・キーと一致する必要がある。該当ノードがない場合、誤った型設定が未検証になる。Projection と Presentation は元Path > メンバー > 型 > 属性 > 既定を軸別に適用。コレクションスコープは直下の元要素・キーに限定される。同一軸の競合は避ける。UseDefaults(false) は宣言的既定の無効化。個別の UseDefaultLabel / UseDefaultFormatter / UseDefaultKeyFormatter も使える。

Culture は数値・日時等、UICulture はリソースの選択。PresentationContext.ForCulture は両方を設定する。Display / DisplayFormat / PresentationFormatter / IPresentationFormatter<T> / PresentationResource / PresentationResourceKey を使用可能。PresentationFormatTarget は Value / Element / Key。既定の数値表示は精度を保持する。書式で同じ文字列になっても値や差分を変更しない。GetChangeDisplay の HasDisplayCollision を利用側で扱い、自動的に異なる書式へ変更しない。

## 診断と検証

SI001: 非対応の構造。宣言型、アクセス可能なメンバー、非対応コレクションを確認。明示 Atomic は型の等価性が用途に合う場合に限る。
SI002: 表示リソース型・キー設定を確認。SI003: 登録したリソース定義を確認。部分翻訳や外部アセンブリも考慮する。
SI005: Formatter の型・Target・アクセス可能性・IPresentationFormatter<T> の実装を確認。
診断メッセージの詳細に従い、警告抑制や暗黙の Reflection フォールバックで回避しない。

Generator の実際のコンパイル、既定・設定付き・Reflection（対象環境のみ）の意味論、直接 Diff と取得済み snapshot の Diff を検証する。空コレクション・null・NaN・キー重複・並べ替え・非表示差分・複合キー・カルチャ・表示衝突・Any の短絡を必要に応じてカバー。Native AOT は生成経路で実際に publish/run する。本体は ValueCollections に依存しない。Private NuGet の取得権限は利用者の環境に従い、秘密情報をコードやログに含めない。
