using System.Globalization;
using StructuralInspection;

// 設定画面は送液ポンプの流量と送液量を同じグループに並べる。
// 旧版で保存した参照と期待値を利用側に固定し、新しい定義から作り直さない。
var id = new CatalogId("method");
var pump = new FieldReference(id, new("pump"));
var flow = new FieldReference(id, new("flow"));
var volume = new FieldReference(id, new("volume"));
var saved = new FieldSelectionSnapshot(1, [new(flow, []), new(volume, [])]);
var before = new Method(new Pump(2m, 5));
var after = new Method(new Pump(2m, 6));

// 元モデルで変わったのは運転時間。元の定義には計算列がない。
var original = Method.CreateFieldCatalog();
if (!original.TryGetField(flow, out var declared) || declared.Parent != pump ||
    original.TryGetField(volume, out _) || before.Compare(after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("元の構造が変わりました。");

// 1. 帳票の構造を自分で定義できる場合。入力の全項目を列挙する必要はない。
int calculations = 0;
var catalog = FieldCatalog<Method>.Define(id, fields =>
    fields.Group(pump.FieldId, method => method.Pump, group =>
    {
        group.Field(flow.FieldId, p => p!.FlowRate);
        group.Field(volume.FieldId, p =>
        {
            calculations++;
            return p!.FlowRate * p.Minutes;
        }, culture => culture.TwoLetterISOLanguageName == "ja" ? "送液量" : "Volume");
    }));

// 2. 旧設定と単位を含む既知の入出力を、アプリ側の互換性テストで確認する。
var view = catalog.Restore(saved);
if (!catalog.TryGetField(volume, out var definition) || definition.Parent != pump ||
    definition.ValueType != typeof(decimal) || calculations != 0)
    throw new InvalidOperationException("旧設定と現在の列が一致しません。");
if (view.Read(new Method(Pump: null)).Any(v => v is not FieldValue.NullAncestor) || calculations != 0)
    throw new InvalidOperationException("ポンプがない入力で値を計算しました。");

var comparison = view.Compare(before, after);
if (comparison.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 10m }, After: InspectionNode.Scalar { Value: 12m } })
    throw new InvalidOperationException("流量 2 mL/min で 5 分と 6 分の送液量が想定と異なります。");

// 3. 変更行をクリックして項目設定に戻る。この例に辞書や追加・削除はない。
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
var projected = comparison.Project();
var clicked = projected.EnumerateRows().Single(row => row.After?.DirectChange is Change.Modified).After!;
var html = projected.RenderHtml(context);
if (!html.Contains("12") || calculations != 2)
    throw new InvalidOperationException("投影や出力で計算を繰り返しました。");

// 個別値の画面で Read 済みならその値を再利用する。比較しかないときは別の評価が必要。
var values = view.Read(after);
var current = values.OfType<FieldValue.Present>().Single(v => v.Path.Equals(clicked.Origin.Path));
var selected = current.Selection.Reference;
if (selected != volume || !catalog.TryGetField(selected, out var field) || calculations != 3)
    throw new InvalidOperationException("変更された列を特定できません。");
Console.WriteLine($"{field.GetDisplayName(context)} → {selected.CatalogId.Value}/{selected.FieldId.Value}");

[GenerateInspection, GenerateFieldCatalog("method")]
public sealed partial record Method([property: FieldId("pump")] Pump? Pump);
public sealed record Pump([property: FieldId("flow")] decimal FlowRate, int Minutes);
