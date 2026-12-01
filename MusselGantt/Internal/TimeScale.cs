namespace MusselGantt.Internal;

using System.Globalization;

internal enum TimeUnit
{
    Day,
    Week,
    Month,
    Quarter,
    Year,
    YearMonth
}

internal static class TimeScale
{
    public const double BaseTextSize = 12;

    public static IReadOnlyList<double> BandLimits { get; } = [20, 6, 1.5];

    public static int Band(double dayWidth, double textSize) => Band(dayWidth * BaseTextSize / textSize);

    public static int Band(double dayWidth)
    {
        for (var i = 0; i < BandLimits.Count; i++)
        {
            if (dayWidth >= BandLimits[i])
            {
                return i;
            }
        }

        return BandLimits.Count;
    }

    public static TimeUnit Upper(int band) => band <= 1 ? TimeUnit.YearMonth : TimeUnit.Year;

    public static TimeUnit Lower(int band) => band switch
    {
        0 => TimeUnit.Day,
        1 => TimeUnit.Week,
        2 => TimeUnit.Month,
        _ => TimeUnit.Quarter
    };

    public static DateOnly StartOf(TimeUnit unit, DateOnly date, DayOfWeek weekStart) => unit switch
    {
        TimeUnit.Day => date,
        TimeUnit.Week => date.DayNumber < 7 ? DateOnly.MinValue : date.AddDays(-((7 + (int)date.DayOfWeek - (int)weekStart) % 7)),
        TimeUnit.Month or TimeUnit.YearMonth => new DateOnly(date.Year, date.Month, 1),
        TimeUnit.Quarter => new DateOnly(date.Year, (((date.Month - 1) / 3) * 3) + 1, 1),
        _ => new DateOnly(date.Year, 1, 1)
    };

    public static DateOnly? Next(TimeUnit unit, DateOnly start)
    {
        var days = unit switch
        {
            TimeUnit.Day => 1,
            TimeUnit.Week => 7,
            _ => 0
        };
        if (days > 0)
        {
            return start.DayNumber + days <= DateOnly.MaxValue.DayNumber ? start.AddDays(days) : null;
        }

        var months = unit switch
        {
            TimeUnit.Month or TimeUnit.YearMonth => 1,
            TimeUnit.Quarter => 3,
            _ => 12
        };
        return (start.Year < 9999) || (start.Month + months <= 12) ? start.AddMonths(months) : null;
    }

    public static IEnumerable<(DateOnly Start, DateOnly? End)> Cells(TimeUnit unit, DateOnly first, DateOnly last, DayOfWeek weekStart)
    {
        DateOnly? start = StartOf(unit, first, weekStart);
        while ((start is { } current) && (current <= last))
        {
            var next = Next(unit, current);
            yield return (current, next);
            start = next;
        }
    }

    public static int WeekNumber(DateOnly start, DayOfWeek weekStart)
    {
        if (weekStart == DayOfWeek.Monday)
        {
            return ISOWeek.GetWeekOfYear(start.ToDateTime(TimeOnly.MinValue));
        }

        var year = start.DayNumber + 6 <= DateOnly.MaxValue.DayNumber ? start.AddDays(6).Year : start.Year;
        var first = StartOf(TimeUnit.Week, new DateOnly(year, 1, 1), weekStart);
        return ((start.DayNumber - first.DayNumber) / 7) + 1;
    }

    public static int WeekYear(DateOnly start, DayOfWeek weekStart)
    {
        if (weekStart == DayOfWeek.Monday)
        {
            return ISOWeek.GetYear(start.ToDateTime(TimeOnly.MinValue));
        }

        return start.DayNumber + 6 <= DateOnly.MaxValue.DayNumber ? start.AddDays(6).Year : start.Year;
    }

    public static double TextWidth(string text, double size)
    {
        var width = 0d;
        foreach (var c in text)
        {
            width += c < 0x2E80 ? 0.6 : 1;
        }

        return width * size;
    }

    public static string Fit(TimeUnit unit, DateOnly start, double width, double size, GanttLanguage language, DayOfWeek weekStart)
    {
        var label = Label(unit, start, language, weekStart);
        return (unit == TimeUnit.Week) && (TextWidth(label, size) > width - 6) ? start.ToString(language.MonthDayPattern, language.Culture) : label;
    }

    public static string Label(TimeUnit unit, DateOnly start, GanttLanguage language, DayOfWeek weekStart)
    {
        var quarter = ((start.Month - 1) / 3) + 1;
        return unit switch
        {
            TimeUnit.Day => start.Day.ToString(CultureInfo.InvariantCulture),
            TimeUnit.Week => TextFormats.TimeLabel(language.WeekFormat, language, WeekYear(start, weekStart), start.Month, quarter, WeekNumber(start, weekStart), start),
            TimeUnit.Month => TextFormats.TimeLabel(language.MonthFormat, language, start.Year, start.Month, quarter, 0, start),
            TimeUnit.Quarter => TextFormats.TimeLabel(language.QuarterFormat, language, start.Year, start.Month, quarter, 0, start),
            TimeUnit.Year => TextFormats.TimeLabel(language.YearFormat, language, start.Year, start.Month, quarter, 0, start),
            _ => TextFormats.TimeLabel(language.YearMonthFormat, language, start.Year, start.Month, quarter, 0, start)
        };
    }
}
