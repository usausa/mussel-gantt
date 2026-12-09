namespace MusselGantt.Internal;

internal static class Dates
{
    public const int MaxDuration = 9999;

    public const int MaxLag = 9999;

    public static int MaxDay { get; } = DateOnly.MaxValue.DayNumber;

    public static DateOnly AddDays(DateOnly date, long days)
    {
        var day = date.DayNumber + days;
        if ((day < 0) || (day > MaxDay))
        {
            throw OutOfRange();
        }

        return DateOnly.FromDayNumber((int)day);
    }

    public static int Weekday(int day) => (day + 1) % 7;

    public static DateOnly Day(DateTime time) => DateOnly.FromDateTime(time);

    public static DateOnly EndDay(DateTime time) => FinishDay(DateTime.MinValue, time);

    public static DateOnly StartDay(GanttTask task) => Day(task.Start);

    public static DateOnly FinishDay(GanttTask task) => FinishDay(task.Start, task.Finish);

    public static DateOnly ConstraintDay(GanttConstraint constraint) =>
        ConstraintRules.EndOf(constraint.Type) == GanttTaskEnd.Start ? Day(constraint.Date) : EndDay(constraint.Date);

    public static DateOnly FinishDay(DateTime start, DateTime finish) =>
        (finish > start) && (finish.TimeOfDay == TimeSpan.Zero) ? DateOnly.FromDateTime(finish).AddDays(-1) : DateOnly.FromDateTime(finish);

    public static DateTime Add(DateTime time, TimeSpan span)
    {
        var ticks = time.Ticks + span.Ticks;
        return (ticks < 0) || (ticks > DateTime.MaxValue.Ticks) ? throw OutOfRange() : new DateTime(ticks);
    }

    public static double MaxLagOf(GanttLagUnit unit) => unit switch
    {
        GanttLagUnit.WorkingHours => MaxLag * 24.0,
        GanttLagUnit.WorkingMinutes => MaxLag * 1440.0,
        _ => MaxLag
    };

    public static long TicksOf(GanttLag lag) => lag.Unit switch
    {
        GanttLagUnit.WorkingHours => (long)Math.Round(lag.Value * TimeSpan.TicksPerHour, MidpointRounding.AwayFromZero),
        _ => (long)Math.Round(lag.Value * TimeSpan.TicksPerMinute, MidpointRounding.AwayFromZero)
    };

    public static GanttException OutOfRange() => new("The date is out of the range of DateTime.");
}
