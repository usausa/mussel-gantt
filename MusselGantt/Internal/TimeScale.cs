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

internal readonly record struct ScaleRules(DayOfWeek WeekStart, int YearStart = 1, GanttFiscalYearNaming Naming = GanttFiscalYearNaming.EndYear)
{
    public bool IsFiscal => YearStart != 1;

    public int YearOf(DateOnly date) => IsFiscal ? date.Year + (Naming == GanttFiscalYearNaming.EndYear ? 1 : 0) - (date.Month < YearStart ? 1 : 0) : date.Year;

    public int QuarterOf(DateOnly date) => (((date.Month - YearStart + 12) % 12) / 3) + 1;
}

internal static class TimeScale
{
    public const double BaseTextSize = 12;

    public const double HourMaxDayWidth = 3456;

    public static IReadOnlyList<double> BandLimits { get; } = [20, 6, 1.5];

    public static IReadOnlyList<double> HourBandLimits { get; } = [2304, 576, 20, 6, 1.5];

    public static int Band(double dayWidth, double textSize, bool hourly, int weekDays = 7) => Band(dayWidth * BaseTextSize / textSize, hourly, weekDays);

    public static int Band(double dayWidth, bool hourly, int weekDays = 7)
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

        return Band(dayWidth, weekDays);
    }

    public static int Band(double dayWidth, int weekDays = 7)
    {
        for (var i = 0; i < BandLimits.Count; i++)
        {
            if ((i == 0 ? dayWidth : dayWidth * weekDays / 7) >= BandLimits[i])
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

    public static DateOnly StartOf(TimeUnit unit, DateOnly date, ScaleRules rules) => unit switch
    {
        TimeUnit.QuarterHour or TimeUnit.Hour or TimeUnit.Day => date,
        TimeUnit.Week => date.DayNumber < 7 ? DateOnly.MinValue : date.AddDays(-((7 + (int)date.DayOfWeek - (int)rules.WeekStart) % 7)),
        TimeUnit.Month or TimeUnit.YearMonth => new DateOnly(date.Year, date.Month, 1),
        TimeUnit.Quarter => MonthsBefore(date, (date.Month - rules.YearStart + 12) % 3),
        _ => MonthsBefore(date, (date.Month - rules.YearStart + 12) % 12)
    };

    public static DateOnly? Next(TimeUnit unit, DateOnly start, ScaleRules rules)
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
        return (start.Year < 9999) || (start.Month + months <= 12) ? StartOf(unit, start.AddMonths(months), rules) : null;
    }

    private static DateOnly MonthsBefore(DateOnly date, int months) =>
        (date.Year == 1) && (date.Month <= months) ? DateOnly.MinValue : new DateOnly(date.Year, date.Month, 1).AddMonths(-months);

    public static IEnumerable<(DateOnly Start, DateOnly? End)> Cells(TimeUnit unit, DateOnly first, DateOnly last, ScaleRules rules)
    {
        DateOnly? start = StartOf(unit, first, rules);
        while ((start is { } current) && (current <= last))
        {
            var next = Next(unit, current, rules);
            yield return (current, next);
            start = next;
        }
    }

    public static IEnumerable<(DateTime Start, DateTime? End)> TimeCells(TimeUnit unit, DateOnly first, DateOnly last, ScaleRules rules, WorkCalendar? shown = null)
    {
        if (unit is not (TimeUnit.Hour or TimeUnit.QuarterHour))
        {
            foreach (var (start, next) in Cells(unit, first, last, rules))
            {
                if ((shown is null) || (shown.Count(start, next?.AddDays(-1) ?? DateOnly.MaxValue) > 0))
                {
                    yield return (start.ToDateTime(TimeOnly.MinValue), next?.ToDateTime(TimeOnly.MinValue));
                }
            }

            yield break;
        }

        var step = unit == TimeUnit.Hour ? TimeSpan.TicksPerHour : TimeSpan.TicksPerMinute * 15;
        var ticks = first.ToDateTime(TimeOnly.MinValue).Ticks;
        var end = last.DayNumber < DateOnly.MaxValue.DayNumber ? last.AddDays(1).ToDateTime(TimeOnly.MinValue).Ticks : DateTime.MaxValue.Ticks;
        for (; ticks < end; ticks += step)
        {
            if ((shown is not null) && !shown.IsWorking(Dates.Day(new DateTime(ticks))))
            {
                ticks += TimeSpan.TicksPerDay - step;
                continue;
            }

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
        var first = StartOf(TimeUnit.Week, new DateOnly(year, 1, 1), new ScaleRules(weekStart));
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

    public static string Fit(TimeUnit unit, DateOnly start, double width, double size, GanttLanguage language, ScaleRules rules)
    {
        var label = Label(unit, start, language, rules);
        return (unit == TimeUnit.Week) && (TextWidth(label, size) > width - 6) ? start.ToString(language.MonthDayPattern, language.Culture) : label;
    }

    public static string Label(TimeUnit unit, DateOnly start, GanttLanguage language, ScaleRules rules)
    {
        var quarter = rules.QuarterOf(start);
        return unit switch
        {
            TimeUnit.Day => start.Day.ToString(CultureInfo.InvariantCulture),
            TimeUnit.Week => TextFormats.TimeLabel(language.WeekFormat, language, WeekYear(start, rules.WeekStart), start.Month, quarter, WeekNumber(start, rules.WeekStart), start),
            TimeUnit.Month => TextFormats.TimeLabel(language.MonthFormat, language, start.Year, start.Month, quarter, 0, start),
            TimeUnit.Quarter => TextFormats.TimeLabel(language.QuarterFormat, language, rules.YearOf(start), start.Month, quarter, 0, start),
            TimeUnit.Year => TextFormats.TimeLabel(rules.IsFiscal ? language.FiscalYearFormat : language.YearFormat, language, rules.YearOf(start), start.Month, quarter, 0, start),
            _ => TextFormats.TimeLabel(language.YearMonthFormat, language, start.Year, start.Month, quarter, 0, start)
        };
    }
}
