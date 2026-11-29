namespace MusselGantt.Internal;

internal static class Dates
{
    public const int MaxDuration = 9999;

    public const int MaxLag = 9999;

    public const int SearchDays = 3660;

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

    public static GanttException OutOfRange() => new("The date is out of the range of DateOnly.");

    public static GanttException NoWorkingDay() => new($"No working day was found within {SearchDays} days.");
}
