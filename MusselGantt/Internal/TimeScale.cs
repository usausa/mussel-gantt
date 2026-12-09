namespace MusselGantt.Internal;

using System.Globalization;

internal enum TimeUnit
{
    QuarterHour,
    Hour,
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

    public const double HourMaxDayWidth = 3456;

    public static IReadOnlyList<double> BandLimits { get; } = [20, 6, 1.5];

    public static IReadOnlyList<double> HourBandLimits { get; } = [2304, 576, 20, 6, 1.5];

    public static int Band(double dayWidth, double textSize, bool hourly) => Band(dayWidth * BaseTextSize / textSize, hourly);

    public static int Band(double dayWidth, bool hourly)
    {
        if (hourly)
        {
            if (dayWidth >= HourBandLimits[0])
            {
                return -2;
            }

            if (dayWidth >= HourBandLimits[1])
            {
                return -1;
            }
        }

        return Band(dayWidth);
    }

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

    public static TimeUnit Upper(int band) => band switch
    {
        <= -2 => TimeUnit.Hour,
        -1 => TimeUnit.Day,
        <= 1 => TimeUnit.YearMonth,
        _ => TimeUnit.Year
    };

    public static TimeUnit Lower(int band) => band switch
    {
        <= -2 => TimeUnit.QuarterHour,
        -1 => TimeUnit.Hour,
        0 => TimeUnit.Day,
        1 => TimeUnit.Week,
        2 => TimeUnit.Month,
        _ => TimeUnit.Quarter
    };

    public static DateOnly StartOf(TimeUnit unit, DateOnly date, DayOfWeek weekStart) => unit switch
    {
        TimeUnit.QuarterHour or TimeUnit.Hour or TimeUnit.Day => date,
        TimeUnit.Week => date.DayNumber < 7 ? DateOnly.MinValue : date.AddDays(-((7 + (int)date.DayOfWeek - (int)weekStart) % 7)),
        TimeUnit.Month or TimeUnit.YearMonth => new DateOnly(date.Year, date.Month, 1),
        TimeUnit.Quarter => new DateOnly(date.Year, (((date.Month - 1) / 3) * 3) + 1, 1),
        _ => new DateOnly(date.Year, 1, 1)
    };

    public static DateOnly? Next(TimeUnit unit, DateOnly start)
    {
        var days = unit switch
        {
            TimeUnit.QuarterHour or TimeUnit.Hour or TimeUnit.Day => 1,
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

    public static IEnumerable<(DateTime Start, DateTime? End)> TimeCells(TimeUnit unit, DateOnly first, DateOnly last, DayOfWeek weekStart)
    {
        if (unit is not (TimeUnit.Hour or TimeUnit.QuarterHour))
        {
            foreach (var (start, next) in Cells(unit, first, last, weekStart))
            {
                yield return (start.ToDateTime(TimeOnly.MinValue), next?.ToDateTime(TimeOnly.MinValue));
            }

            yield break;
        }

        var step = unit == TimeUnit.Hour ? TimeSpan.TicksPerHour : TimeSpan.TicksPerMinute * 15;
        var ticks = first.ToDateTime(TimeOnly.MinValue).Ticks;
        var end = last.DayNumber < DateOnly.MaxValue.DayNumber ? last.AddDays(1).ToDateTime(TimeOnly.MinValue).Ticks : DateTime.MaxValue.Ticks;
        for (; ticks < end; ticks += step)
        {
            yield return (new DateTime(ticks), ticks + step <= DateTime.MaxValue.Ticks ? new DateTime(ticks + step) : null);
        }
    }

    public static string TimeLabel(TimeUnit unit, DateTime start, GanttLanguage language) => unit switch
    {
        TimeUnit.QuarterHour => TextFormats.Fill(language.MinuteFormat, start.Minute, start.Minute.ToString("00", CultureInfo.InvariantCulture)),
        TimeUnit.Hour => TextFormats.Fill(language.HourFormat, start.Hour, start.Hour.ToString("00", CultureInfo.InvariantCulture)),
        _ => string.Empty
    };

    public static string DayLabel(DateOnly date, GanttLanguage language) =>
        TextFormats.Fill(language.DateWithDayFormat, date.ToString(language.MonthDayPattern, language.Culture), language.Culture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek));

    public static string HourHeading(DateTime start, GanttLanguage language) =>
        TextFormats.Fill(language.DateTimeFormat, DayLabel(Dates.Day(start), language), start.ToString("H:mm", CultureInfo.InvariantCulture));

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
