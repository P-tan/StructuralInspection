using StructuralInspection;

internal static class PeakSelection
{
    extension(FieldRow<Document.Fields.PeaksScope> peak)
    {
        public FieldSelection Area => Document.Fields.Peaks.Area.Select(peak);
    }
}
