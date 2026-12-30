namespace MusselGantt.Internal;

internal static class ModeMarks
{
    private const string Pin = "M5 1h6l-1 5 3 3v1H9v5l-1 1-1-1v-5H3V9l3-3z";

    private const string Asap = "M2 2h2v12H2zM5 8l5-5 1.4 1.4L8.8 7H15v2H8.8l2.6 2.6L10 13z";

    private const string Alap = "M14 2h-2v12h2zM11 8L6 3 4.6 4.4 7.2 7H1v2h6.2l-2.6 2.6L6 13z";

    public static string? Of(GanttTaskMode mode) => mode switch
    {
        GanttTaskMode.Manual => Pin,
        GanttTaskMode.AsSoonAsPossible => Asap,
        GanttTaskMode.AsLateAsPossible => Alap,
        _ => null
    };
}
