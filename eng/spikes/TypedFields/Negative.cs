using TypedSpike;

internal static class Negative
{
    internal static void Compile()
    {
        var rows = Experiment.Fields.Rows;
        _ = rows.ByKey("7"); // CS1503
        _ = rows.ByIndex(1); // CS1061
        _ = Experiment.Fields.Others.ByKey(7); // CS1061
        _ = rows.Aera; // CS1061
        _ = rows.Area.Format((value, context) => value.Length.ToString()); // CS1061
        _ = rows.Area.WithComparer(Experiment.CreateFieldCatalog(), StringComparer.Ordinal); // CS1503
        _ = rows.Where(rows.Area, value => value.Contains("x")); // CS1929
        _ = rows.Note.Format((value, context) => value.Trim()); // CS8602
#if SI_BOUND_ROWS
        _ = rows.ByKey(7).Aera; // CS1061
#endif
    }
}
