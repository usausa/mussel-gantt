namespace MusselGantt.Internal;

using System.Globalization;

internal readonly record struct TimeAxis(DateOnly Origin, int DayCount, double DayWidth, WorkCalendar? Shown = null)
{
    private readonly int first = Shown?.DaysBefore(Origin.DayNumber) ?? Origin.DayNumber;

    public int ShownCount => Shown is null ? DayCount : Math.Max(1, IndexOf(Origin.DayNumber + DayCount));

    public int WeekDays => Shown?.DaysPerWeek ?? 7;

    public double Width => ShownCount * DayWidth;

    public bool Hides(DateOnly date) => (Shown is not null) && !Shown.IsWorking(date);

    public int DayOf(DateOnly date) => IndexOf(date.DayNumber);

    public double X(DateOnly date) => DayOf(date) * DayWidth;

    public double X(DateOnly date, double fraction) => X(date) + (Hides(date) ? 0 : fraction * DayWidth);

    public double X(DateTime time) => Shown is null
        ? (time.Ticks - (Origin.DayNumber * TimeSpan.TicksPerDay)) / (double)TimeSpan.TicksPerDay * DayWidth
        : X(Dates.Day(time), time.TimeOfDay.TotalDays);

    public double XEnd(DateOnly date) => IndexOf(date.DayNumber + 1) * DayWidth;

    public DateOnly DateAt(int day) => Shown?.DayAt(first + day) ?? DateOnly.FromDayNumber(Math.Clamp(first + day, 0, DateOnly.MaxValue.DayNumber));

    public DateOnly FirstDateAt(int day) => Shown is null ? DateAt(day) : day <= 0 ? Origin : DateAt(day - 1).AddDays(1);

    public DateOnly LastDateAt(int day) => Shown is null ? DateAt(day) : day >= ShownCount - 1 ? Origin.AddDays(DayCount - 1) : DateAt(day + 1).AddDays(-1);

    private int IndexOf(int day) => (Shown?.DaysBefore(day) ?? day) - first;
}

internal readonly record struct TimePlace(TimeAxis Axis, bool Hourly)
{
    public const double HiddenHalf = 1;

    public static long Minutes(DateTime time) => time.Ticks / TimeSpan.TicksPerMinute;

    public static double Days(DateTime time) => time.Ticks / (double)TimeSpan.TicksPerDay;

    public double Start(DateTime time, bool end = false) => Hourly ? Axis.X(time) : Axis.X(Dates.Day(time, end));

    public double Finish(DateTime start, DateTime finish) => Hourly ? Axis.X(finish) : Axis.XEnd(Dates.FinishDay(start, finish));

    public double End(DateTime time) => Hourly ? Axis.X(time) : Axis.XEnd(Dates.EndDay(time));

    public double StartDay(DateTime time) => Hourly ? Days(time) : Dates.Day(time).DayNumber;

    public double EndDay(DateTime time) => Hourly ? Days(time) : Dates.EndDay(time).DayNumber + 1;

    public double Point(DateTime time, bool end = false) => Hourly ? Axis.X(time) : Center(Dates.Day(time, end));

    public double Center(DateOnly date) => Axis.X(date, 0.5);

    public (double Left, double Right) Span(DateTime start, DateTime finish)
    {
        var left = Start(start);
        var right = Finish(start, finish);
        return (Axis.Shown is null) || (right > left) ? (left, right) : (left - HiddenHalf, left + HiddenHalf);
    }

    public double Point(GanttTask task) => Point(task.Start, task.Kind == GanttTaskKind.Milestone);

    public long StartValue(DateTime time) => Hourly ? Minutes(time) : Dates.Day(time).DayNumber;

    public long StartValue(GanttTask task) => Hourly ? Minutes(task.Start) : Dates.StartDay(task).DayNumber;

    public long FinishValue(DateTime start, DateTime finish) => Hourly ? Minutes(finish) : Dates.FinishDay(start, finish).DayNumber;

    public long FinishValue(GanttTask task) => Hourly ? Minutes(task.Finish) : Dates.FinishDay(task).DayNumber;

    public bool SameSlot(DateTime start, DateTime finish) => (Hourly ? start == finish : Dates.Day(start) == Dates.FinishDay(start, finish)) && !Axis.Hides(Dates.Day(start));
}

internal static class Geometry
{
    public const double LineOut = 12;

    public const double BarHeight = 0.6;

    public const double DeadlineHalf = 4;

    public const double ConstraintTick = 4;

    public const double ConstraintInset = 3;

    public const double LabelRatio = 10 / 12.0;

    public const double LabelPadding = 2;

    public static double MarkHalf(double rowHeight, double barHeight) => rowHeight * barHeight / 2;

    public static bool MarkerShown(GanttMarker marker, DateOnly first, DateOnly last)
    {
        var finish = marker.Finish ?? marker.Start;
        return (finish >= marker.Start) && (Dates.FinishDay(marker.Start, finish) >= first) && (Dates.Day(marker.Start) <= last);
    }

    public static string? MarkerStyle(GanttMarker marker) =>
        (marker.Color is { } color) && ColorValues.IsColor(color) ? $"--mussel-gantt-mark:{color}" : null;

    public static double DoneRight(WorkCalendar work, GanttTask task, double duration, double left, double right, TimePlace place) =>
        DoneRight(work, task.Start, task.Progress, duration, left, right, place);

    public static double DoneRight(WorkCalendar work, DateTime start, int progress, double duration, double left, double right, TimePlace place)
    {
        if (progress <= 0)
        {
            return left;
        }

        if (progress >= 100)
        {
            return right;
        }

        if (duration <= 0)
        {
            return left + ((right - left) * progress / 100);
        }

        var done = work.Days(start) + (duration * progress / 100);
        var fraction = done - Math.Floor(done);
        var time = work.AtDays(done, TimeSide.Finish);
        var axis = place.Axis;
        var edge = place.Hourly ? axis.X(time) : fraction < 1e-9 ? axis.XEnd(Dates.EndDay(time)) : axis.X(Dates.Day(time), fraction);
        return Math.Clamp(edge, left, right);
    }

    public static string Route(double x1, double y1, bool exitRight, double x2, double y2, bool enterLeft, double rowHeight)
    {
        var (exit, entry, middle) = Bends(x1, exitRight, x2, enterLeft);
        if (middle is { } x)
        {
            return $"M{Svg.Number(x1)} {Svg.Number(y1)}H{Svg.Number(x)}V{Svg.Number(y2)}H{Svg.Number(x2)}";
        }

        return $"M{Svg.Number(x1)} {Svg.Number(y1)}H{Svg.Number(exit)}V{Svg.Number(Boundary(y1, y2, rowHeight))}H{Svg.Number(entry)}V{Svg.Number(y2)}H{Svg.Number(x2)}";
    }

    public static (double X, double Y) LabelAt(double x1, double y1, bool exitRight, double x2, double y2, bool enterLeft, double rowHeight)
    {
        var (exit, entry, middle) = Bends(x1, exitRight, x2, enterLeft);
        return (middle ?? ((exit + entry) / 2), Boundary(y1, y2, rowHeight));
    }

    private static double Boundary(double y1, double y2, double rowHeight) => y2 > y1 ? y2 - (rowHeight / 2) : y2 + (rowHeight / 2);

    private static (double Exit, double Entry, double? Middle) Bends(double x1, bool exitRight, double x2, bool enterLeft)
    {
        var exit = exitRight ? x1 + LineOut : x1 - LineOut;
        var entry = enterLeft ? x2 - LineOut : x2 + LineOut;
        return (exit, entry, (exitRight, enterLeft) switch
        {
            (true, true) => exit <= entry ? exit : null,
            (true, false) => Math.Max(exit, entry),
            (false, true) => Math.Min(exit, entry),
            _ => entry <= exit ? exit : null
        });
    }
}

internal static class Svg
{
    public static string Number(double value)
    {
        var rounded = Math.Round(value, 2);
        if (Math.Abs(rounded) < 0.005)
        {
            return "0";
        }

        return Double.IsInteger(rounded) && (Math.Abs(rounded) < Int32.MaxValue)
            ? ((int)rounded).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString(CultureInfo.InvariantCulture);
    }
}
