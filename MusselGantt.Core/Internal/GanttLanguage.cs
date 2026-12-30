namespace MusselGantt.Internal;

using System.Globalization;

internal sealed record GanttLanguage(string WorkingDayUnit, string CalendarDayUnit, string ListSeparator, IReadOnlyList<string> ListSeparators)
{
    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;

    public string WorkingHourUnit { get; init; } = "h";

    public string WorkingMinuteUnit { get; init; } = "m";

    public string WorkingWeekUnit { get; init; } = "w";

    public string WorkingMonthUnit { get; init; } = "mo";

    public string MonthDayPattern { get; init; } = "M/d";

    public string DateWithDayFormat { get; init; } = "{0}";

    public string YearFormat { get; init; } = "{0}";

    public string FiscalYearFormat { get; init; } = "{0}";

    public string YearMonthFormat { get; init; } = "{0}";

    public string MonthFormat { get; init; } = "{1}";

    public string QuarterFormat { get; init; } = "{3}";

    public string WeekFormat { get; init; } = "{4}";

    public string HourFormat { get; init; } = "{0}";

    public string MinuteFormat { get; init; } = "{1}";

    public string DateTimeFormat { get; init; } = "{0} {1}";

    public DateRules Dates { get; init; } = DateRules.None;

    public DateOrder DateOrder { get; init; }

    public string EditDateFormat { get; init; } = "yyyy'/'MM'/'dd";

    public GanttCharacterMap? Readings { get; init; }

    public GanttCharacterMap? DateReadings { get; init; }
}
