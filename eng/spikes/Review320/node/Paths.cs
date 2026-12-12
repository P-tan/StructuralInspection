using StructuralInspection;

// 手書きした生成コード案。例のメンバー名はすべて ASCII、ID は既定。
static class Paths
{
    public static BranchFields<Pair> Left => new("auto:m:Left/");
    public static BranchFields<Pair> Right => new("auto:m:Right/");
}

sealed class BranchFields<TPath>(string prefix)
{
    public ScalarField<string> Name => new(new(new("pair"), new(prefix + "m:Name")));
    public Rows<TPath> Rows => new(prefix + "m:Rows");
}

sealed class Rows<TPath>(string path)
{
    public FieldReference Reference => new(new("pair"), new(path));
    public FieldColumn<Rows<TPath>, double> Area => new(new(new("pair"), new(path + "/e/m:Area")));
    public RowSelection All() => new(FieldSelection.From(Area, [ElementSelector.All(Reference)]));
    public RowSelection Where<T>(FieldColumn<Rows<TPath>, T> column, Func<T, bool> predicate) =>
        new(FieldSelection.From(Area, [ElementSelector.Where(Reference, column.Reference, predicate)]));
}

readonly record struct RowSelection(FieldSelection Area);

// 経路を型引数にも残す案。親型に対する各辺のタグを再利用する。
sealed class LeftEdge<TParent>;
sealed class RightEdge<TParent>;

// 再帰型では、親と子を同じ型で表して選択済みの範囲だけを保持する。
sealed class TreePath(string prefix, ElementSelector[] selectors)
{
    public FieldReference Children => new(new("tree"), new(prefix + "m:Children"));
    public TreePath AllChildren() =>
        new(prefix + "m:Children/e/", [.. selectors, ElementSelector.All(Children)]);
    public FieldSelection Value => new(new FieldReference(new("tree"), new(prefix + "m:Value")), selectors);
}
