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
#if SI_SCOPED_ROWS
        _ = Renamed.Fields.Name; // CS0117
        _ = rows.Area.Select(); // CS7036
        _ = rows.Area.Select(Sibling.Fields.Rows.ByKey(7)); // CS1503
        _ = rows.Where(Sibling.Fields.Rows.Area, value => value > 0m); // CS1503
        _ = rows.Area.Select(rows.All(), rows.All()); // CS1501
        _ = Experiment.Fields.Name.Select(rows.All()); // CS1501
#endif
#if SI_BOUND_ROWS
        _ = rows.ByKey(7).Aera; // CS1061
#endif
    }
}
