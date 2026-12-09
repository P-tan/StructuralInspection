# StructuralInspection 2.0 — 統合設計仕様

> 履歴資料：v2開発時の判断・検証記録。v3の現行利用契約ではありません。現行の利用方法は [利用ガイド](usage.md) を参照してください。

状態：v2.0.0安定版の対応境界と性能・検証上の制限を2026-12-08に承認済み。v1.1設計案を置き換えるv2の統合設計である。公開済みv1のリリースは変更しない。APIの具体的な契約は現行仕様と実装に従う。設計判断：[Issue #29](https://github.com/P-tan/StructuralInspection/issues/29)、実装管理：[Issue #36](https://github.com/P-tan/StructuralInspection/issues/36)。実装済みの範囲は[現行仕様](design.md)を参照する。

## 1. 目的・対象範囲・法則

Inspectは安定したスナップショットを不変の型付きValueTreeへ投影する。Diffは遅延評価のIEnumerable<Change>のみを返す。明示的なGenerator経路、ReflectionInspection経路、ValueTree間のDiffを提供し、暗黙のReflectionフォールバックは行わない。汎用シリアライザー、パッチエンジン、可変オブジェクトの履歴管理、GUI・帳票レンダラー、実行時派生型への暗黙の展開、任意のIEnumerableの走査は対象外。

入力、キー、Atomic値、Comparer・デリゲートの意味論は安定し、副作用がないこと。保持される生の値を呼び出し側で変更しない。同一の宣言スキーマ・解決済み設定における妥当な入力x、yについて、Inspect(x).Equals(Inspect(y))とDiff(x,y)の完全列挙が空であることは同値。等価性は反射律・対称律・推移律を満たし、ハッシュと整合する。逆方向のDiffは意味的な変更を反転する（出力順序まで同一とは限らない）。共通の対象領域においてGenerator・Reflection・Tree Diffが一致する。表示は等価性・同一性に影響しない。短絡列挙は入力全体の妥当性検証ではない。

## 2. 独立した5つの軸

- Projection：投影対象メンバーの選択。IncludeはIgnoreの解除であり、ホワイトリストではない。
- Decomposition：Atomic、構造展開、既知コレクションの解釈。
- Identity：メンバー・要素の照合。
- Equality：Scalar値と再帰的構造の比較。
- Presentation：ラベル、書式、カルチャの解決。

各軸を独立して解決し、矛盾する組み合わせは別の軸を暗黙に変更せず拒否する。Ignoreは投影対象からの除外であり、明示的なIdentityアクセスを除外するものではない。キーGetterは実行され、その値がパスに現れる場合がある。それ以外の除外メンバーのGetterは実行しない。Ignoreは機密保持機能ではない。

## 3. 型分類・メンバースキーマ

宣言型と有効なDecompositionを用い、record構文や実行時派生型に依存しない。優先順位は明示的Decomposition、既知Scalar、Flags enum、既知コレクション、構造オブジェクト。Structuralは通常構造型のAtomic指定を解除してObjectとして展開するための指定とし、既知Scalar・Flags・コレクション等の非Object形状を通常Objectに強制展開することは意図的に非対応とする（2026-12-08ユーザー承認）。非対応形状は診断する。Nullableはnullまたは基底形状であり、宣言比較ドメインを一貫して保持する。

既知ScalarはCLR数値基本型（Half、decimalを含む）、BigInteger、Complex、bool、char、string、日付・時刻型、Guid、通常のenum。native整数・128bit整数を含めて厳密な型リストをテストする。Flagsは符号付き表現や未定義ビットも含め、型のビット幅に正規化した個別ビットの集合として展開する。Atomicはこれを上書きする。

ValueTuple、通常のclass/struct、recordは構造展開する。publicの読み取り可能なインスタンスプロパティ・インスタンスフィールドを対象とし、static、非public、Indexer、メソッド、イベントは除外する。非sealedクラスやインターフェースも宣言型投影で対応する。overrideを一つのスロットにまとめ、派生型のnewメンバーを優先する。曖昧な継承は推測せず診断する。ローカルメンバーIDの既定値は名前。InspectionIdによる明示的IDは安定したスキーマメタデータで、各オブジェクト内で一意。宣言型・実メンバーの同一性と出力IDは分離する。

適格メンバーが存在しない型は非対応だが、適格メンバーを明示的にすべて除外した空Objectは妥当。暗黙のScalarフォールバックは禁止する。ref-like型・ポインター等の表現不能型、曖昧なコレクションインターフェースを拒否し、ジェネリックスキーマの有限性と安全な深度制限を確保する。多次元配列は将来対応とし、対応時にrank、下限、長さ、多次元indexを保持する。両バックエンドでアクティブパス上の循環を検出し、共有参照は許容する。遅延Diffで未訪問の分岐まで検証する必要はない。

## 4. EqualityとIdentity

Scalar比較には型付きEqualityComparer<T>.Defaultまたは解決済みの型付きComparerを用い、暗黙の型変換・丸めは行わない。型・ポリシーをノードの等価性とハッシュに保持する。nullは明示的に扱い、NaN・符号付きゼロは.NET既定Comparerに従う。構造値はドメイン型のEqualsではなく投影された子を比較する。明示的Atomicなしに構造値へScalar Comparerを指定することは不正。

ネイティブコレクションのIdentity Comparerは照合を制御し、値を暗黙にAtomicにしない。互換性のあるネイティブ値ComparerはScalarの既定ポリシーになり得る。SetのIdentity Comparerは自動的にScalar Equality Comparerにはならない。大文字小文字を無視するSetではabcとABCが照合されても、ordinalの値比較によりModifiedが生じ得る。MapのキーはIdentityのみであり、同値なキーの表現変更だけではMapを変更しない。

キーは型付きComparerと型付きパスドメインを持つ。ポリシーの同一性は既知標準ID、明示的な型付き意味論ID（呼び出し側が等価性・ハッシュ整合を保証）、それ以外は参照同一性。空Groupでも保持対象となる有効な意味論ポリシーの差を観測可能とする。ただし元の宣言型を完全に復元することは目的としない。空MultiMapの存在しない内部Setの既定要素型を識別するためだけのメタデータは追加せず、Map of Setへの正規化を維持する（ユーザー承認済み）。投影済みValueTreeは異なる元スキーマから生成されても構造・値・保持されたポリシーが等しければ等価になり得る。推移律を満たさない近似的な数値許容差はEquals/hashの対象外。将来の差分フィルターとしては検討可能。

SequenceのIdentityは位置または明示的な単一・複数の順序付きキー成分。明示的キー・成分のnull、重複を拒否する。キー変更は削除・追加として扱う。複合キーは型付きValueTupleまたは同等の型付き機構を用いる。v2.0ではOptionsの単一・2成分キー、属性の単一キーを対象とし、3成分以上と属性複合キーはv2.1以降の候補（2026-12-08承認）。キー付きSequenceと非既定のネイティブ要素Comparerの併用は非対応とし、明示キー自体のComparerは対応する。単一キーの高速経路を維持し、組み合わせ爆発する生成コードやobject[]変換を回避する。属性指定のカスタムComparerにはバックエンド間の整合性のため明示的ポリシーIDを用いる。順序とIdentityの整合を検証し、任意Comparerの型が同じだけで等価と仮定しない。

## 5. コレクション意味論

5種類の意味論的GroupKind：Object（順序なしローカルメンバーID）、Sequence（順序付き位置）、KeyedSequence（順序付きキー）、Map（順序なしキー）、Set（順序なし要素Identity）。

List/array/stack/queue/dequeはSequence、キー付きリストとordered mapはKeyedSequence、mapはMap、setとflagsはSet、multimapはMap of Set、priority queueはデキュー順のSequence of Object（Element/Priority）に正規化する。具体的なコレクション型は任意の非意味論メタデータとし、実装上の区別ではなく実際の意味論ポリシーを保持する。

既知の宣言インターフェースを分類に用い、必要に応じて実行時コレクションの意味論・Comparerを調べる。実行時派生型のメンバーは展開しない。未知・曖昧なドメインやComparerには明示設定または対応アダプターが必要であり、privateフィールド探索や推測は禁止する。任意のIEnumerableは暗黙には対応しない。

位置比較はindexによる比較で、LCS・編集距離は用いない。Reorderedは残存キーの相対順序が変化した場合に限り、追加・削除から独立する。個々のMovedは推論しない。要素型の明示的キーはSequenceに適用し、Map/Setには暗黙に適用しない。コレクション単位の上書きとPositionalによる無効化を提供する。キー照合は期待O(n+m)時間・O(n+m)補助インデックス、位置照合は線形時間・O(1)照合メモリ（再帰走査、結果、循環状態を除く）。

## 6. 設定

可変Builderから独立して共有可能な不変InspectionOptionsスナップショットを構築する。Comparer・Formatter自体も必要に応じて安定性・スレッドセーフ性を満たす。型付きfluent API For<T>().Member(x => x.Member)で直接のプロパティ・フィールドを指定し、任意の計算やネストパスは許可しない。

型付きEquality・Formatter、型・メンバーのAtomic/Structural、Ignore/Include、要素型のKey、Elements<T>()等によるコレクション上書き、Positional、キーComparer、DisplayNameを提供する。実メンバーのIdentityと表示・出力IDは独立に解決する。型設定は厳密な宣言型を対象とし、継承先への暗黙の伝播は行わない。各軸で「メンバーOptions > 型Options > メンバー属性 > 型属性 > 既定値」。より具体的なコレクション設定は要素型の既定を上書きする。同一優先順位の矛盾はエラーで、登録順序に依存させない。

InspectionIgnore/Atomic/Structural/Key/Equality/Id/Formatter、Display/DisplayFormat、GenerateInspection（生成専用）を用いる。InspectionIdとGenerateInspectionは静的設定とする。直接セレクター、矛盾、適用可能な形状・型、生成済み機能の有無を可能な限りGetter実行前に検証する。不在型への未使用設定は許容する。除外された非対応メンバーは既定生成を失敗させず、明示Include時に明確に拒否する。暗黙のReflectionは禁止。Optionsによって非対応機能を利用可能にはできないため、各バックエンドの対応境界を文書化する。APIの詳細シグネチャは技術検証に従い確定する。

## 7. 結果モデル

不変Scalar（生の型付き値をobject?で公開、宣言比較型、意味論ポリシー）とGroup（kind、不変ValueArray<NamedValue>、有効ポリシー）。Groupの子は非nullかつ一意。ObjectはMember、Sequenceは0始まりの連続Index、KeyedSequence/Map/SetはElementを用いる。Object/Map/Setの等価性は順序に依存しない。順序付きGroupは順序を保持する。Member.Idはローカルの安定ID。宣言型・具体コレクション種別・表示メタデータは等価性から除外する。Elementは型付きキー・ドメイン・有効Identityポリシーを保持し、Indexは非負。永続的な葉側先頭ValueStack<PathSegment>を維持し、空パスはルート、RootFirstは表示順。可変Setterや不変条件を壊すwithを禁止する。Scalar(null)は存在するnull値、空Groupは別物、不在はnullツリーではなくChangeの種類で表現する。

Changeの種類はAdded(Path, After, optional AfterIndex)、Removed(Path, Before, optional BeforeIndex)、Modified(Path, Before, After)、Reordered(Path, BeforeOrder, AfterOrder)。Reorderedは残存キーの型付きElement列を保持する。index、非nullノード、並べ替えのメンバー集合・順序・一意性、ポリシー、形状を検証する。Scalar・メンバー差分は葉で報告し、追加・削除は部分木を保持、null・形状・有効ポリシーの変更ではノード全体のModifiedとする。ポリシー変更の詳細を公開する。

Object DiffはordinalメンバーID順、位置比較はindex昇順、キー付き比較はbefore順の削除、after順の変更・追加、その後Reordered。順序なしMap/Setは入力の列挙順に従い、キーのソート可能性を要求しない。意味論的等価性と表現・表示を区別する。逆方向Diffでは等価な別のキー表現を使用し得る。妥当な同一スキーマ・Optionsの入力でTree Diffと直接Diffが一致すること。Tree Diffは独立参照モデルの代替ではない。

## 8. Presentation

表示名・書式は意味論的な値、Identity、Decompositionと独立する。UI・帳票のレンダリングは行わない。既定書式は浮動小数点R、decimal・整数G、日付・時刻O、TimeSpan c、Guid D、stringは生文字列、enumは翻訳名またはフォールバック、その他はIFormattable、続いてToString。単射性は保証しない。

型付き静的属性Formatterと型付きOptionsデリゲートを用いる。null戻り値は既定表示を要求し、例外は伝播する。Scalar・メンバー・キー・index・Groupのラベルを対象とするが、初版で任意のGroup全体レンダラーは提供せず、表示だけを理由にAtomicを要求しない。

PresentationContextでCultureとUICultureを分離し、表示要求時にアンビエントの既定を取得する。スレッドのカルチャは変更しない。優先順位はOptions > メンバーの明示表示 > 宣言型の既定リソース > 宣言アセンブリの既定リソース > 元の名前。InspectionResourceのKeyPattern既定は{Type}_{Member}とし、固定トークンでカスタマイズ可能。InspectionResourceKeyは明示キー・型指定。Generatorでは解決した型安全なアクセサを必須検証し、任意登録の同一アセンブリのニュートラルresxのみ追加検証する。翻訳欠落は許容しResourceManagerのフォールバックに委譲する。詳細は現行設計仕様・利用ガイド。

異なる2つのScalarを持つ真のModified（ポリシーのみの変更を含む）についてScalarChangeDisplay(Before, After)を返し、HasDisplayCollision = StringComparer.Ordinal.Equals(Before, After)で通知する。衝突を理由とするフォールバックや冗長な状態を持たない。要求された表示文字列と生の値を保持し、他のキー・ラベル衝突もIdentityを変更しない。表示文字列の一意性を強制しない。

## 9. 実行アーキテクチャ

不変Schema Descriptor（宣言型、メンバー、属性、Accessor）、解決済みPlan、共通の意味論的実行処理を分離する。Generator既定の型付き直接高速経路、Generator設定付き型付きAccessor経路、明示Reflection経路の3つを提供する。暗黙フォールバックは禁止し、既定経路をobjectディスパッチに強制するのではなくアルゴリズムを共有する。

型付きメンバーアクセス・比較を用いて等しい値のボックス化を最小化する。異種結果のボックス化、Reflectionのフォールバックは許容する。互換性があればCreateDelegateを優先し、その他はPropertyInfo/FieldInfoによるアクセス。動的コード生成は計測・承認を経た場合のみ採用する。

可能な限り呼び出し時にスキーマ・Optionsを解決・検証し、Diff列挙開始までGetterを実行しない。各列挙は独立し、早期終了・例外時も確実に解放する。キーのインデックス構築は初回yield前でもよく、Formatterは表示時に実行する。参照同一の不変スナップショットは短絡する。未訪問の循環検証は保証しない。アクティブパスの循環状態は各比較対象・走査で分離し、静的省略は妥当性を証明できる場合のみ許す。循環検出と独立した安全な深度制限を設ける。

静的生成Descriptor、アンロード安全な弱参照型キャッシュ、根拠がある場合はOptions所有のアンロード安全なPlanキャッシュを用いる。任意Optionsを無制限に保持するキャッシュ、Getter・スナップショット・結果のグローバルキャッシュは禁止。Generator既定のNative AOTは実際の利用パッケージでの検証を条件に対応、Generator動的OptionsのAOTも目標とする。ReflectionのNative AOTは保証対象外（2026-12-07ユーザー判断）で、trimming・動的コード要件を注釈する。コンパイル・publish・実行を検証するまでは対応を主張しない。

## 10. 検証とリリース

型付き不変条件、照合コードと独立した参照モデル、有限領域の全列挙、固定seedの再現可能な性質テスト、4経路の適合性、等価性・ハッシュ・空Diff・逆方向の意味論的変更、不正設定・Identity・ドメイン、除外Getterの実行回数、循環とDAG、遅延解放、Optionsスナップショット・並行性、collectible LoadContext、カルチャ・衝突、診断、実パッケージConsumerを検証する。対応を掲げるすべてのNative AOT経路を実証する。

v1.0を基準に新経路のcold/warm、変更なし、Any/全列挙、深い構造、位置・キー・複合キー、割り当て、循環・Optionsのオーバーヘッドを計測する。実行時間を正しさのゲートにはしない。性能劣化の理由と未解決事項を記録する。動的複合キー・AOT・型付きAccessor・キャッシュの採用前に技術的実現性を検証し、範囲縮小をレビュー対象とする。

[AGENTS.md](../AGENTS.md)に従い、警告エラー扱い、決定的Harness、build/test/pack、実パッケージConsumer、履歴と現行仕様の分離、チェック通過後のPRマージを維持する。v2.0.0-alpha.1は破壊的プレリリースとしてCI Artifactのみで検証した。v2.0.0は2026-12-08の明示承認に基づく初回安定版であり、以後は同一majorのApiCompatを適用する。既存のゲートを弱めない。v1のタグ・パッケージを削除・上書きしない。

## 11. 技術検証事項（意味論変更の許可ではない）

- 動的型付きキーの構築とAOT：限定した型付きセレクター、実際のAOT Consumerによる実証。非対応の変種は明示的に拒否または延期する。
- メタデータ・Planの寿命、再帰制限、安全な公開、collectibleアセンブリへの対応。
- 詳細シグネチャ、フレームワーク型のStructural上書き、Nullable比較ドメイン、継承インターフェースの曖昧性、ネイティブコレクションアダプター・Comparer、表示スコープと明示カルチャのリソースフォールバック。
- ポリシーIDと異なるスキーマ間比較の適合性。同一IDのComparerは宣言ドメインの契約を満たし、非互換型間に暗黙の等価性を付与しない。
- 単一キー基準・コードサイズを含む性能トレードオフ。複合キー採用の評価に用いる。

これらは実装・検証事項である。意味論や対応範囲の重要な変更はユーザーレビューを要する。
