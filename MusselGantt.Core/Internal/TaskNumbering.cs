namespace MusselGantt.Internal;

using System.Globalization;

internal readonly record struct TaskNumbering(GanttNumbering Kind, GanttWbsFormat? Format = null)
{
    public static implicit operator TaskNumbering(GanttNumbering kind) => new(kind);

    public string NumberOf(GanttSnapshot snapshot, string id)
    {
        if (Kind == GanttNumbering.Row)
        {
            return snapshot.GetRowNumber(id).ToString(CultureInfo.InvariantCulture);
        }

        return (Format is { } format ? snapshot.GetWbsNumber(id, format) : snapshot.GetWbsNumber(id)) ?? string.Empty;
    }

    public GanttTask? Find(GanttSnapshot snapshot, string number)
    {
        if (Kind == GanttNumbering.Row)
        {
            return Int32.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var row) ? snapshot.FindByRowNumber(row) : null;
        }

        return Format is { } format ? snapshot.FindByWbsNumber(number, format) : snapshot.FindByWbsNumber(number);
    }
}
