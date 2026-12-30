namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;

using MusselGantt.Internal;
using MusselGantt.Languages.Japanese;

public sealed class MusselGanttOptions
{
    public IDictionary<string, GanttTexts> Cultures { get; } = new Dictionary<string, GanttTexts>(StringComparer.OrdinalIgnoreCase)
    {
        [string.Empty] = GanttTexts.English,
        ["ja"] = JapaneseTexts.Default
    };

    public GanttMenuOptions Menu { get; } = new();

    internal static MusselGanttOptions Default { get; } = new();

    internal string? Reason(GanttReasonKind kind, ImmutableArray<string> arguments) =>
        Find(CultureInfo.CurrentUICulture, static x => x.Reasons, kind) is { } text ? Format(text, arguments) ?? text : null;

    internal string Issue(GanttIssueKind kind, ImmutableArray<string> arguments) =>
        Format(Find(CultureInfo.CurrentUICulture, static x => x.Issues, kind) ?? "{0}", arguments) ??
        Format(GanttTexts.English.Issues.GetValueOrDefault(kind) ?? "{0}", arguments) ??
        String.Join(", ", arguments);

    internal GanttReason Localize(GanttReason reason) => reason.Message is null ? reason with { Message = Reason(reason.Kind, reason.Arguments) } : reason;

    internal GanttIssue Localize(GanttIssue issue) => issue.Message is null ? issue with { Message = Issue(issue.Kind, issue.Arguments) } : issue;

    internal GanttLanguage LanguageFor(CultureInfo culture)
    {
        var gregorian = DateTexts.Gregorian(culture);
        return new GanttLanguage(
            Find(culture, static x => x.WorkingDayUnit) ?? "d",
            Find(culture, static x => x.CalendarDayUnit) ?? "ed",
            Find(culture, static x => x.ListSeparator) ?? ",",
            Find(culture, static x => x.ListSeparators is { Count: > 0 } separators ? separators : null) ?? [","])
        {
            Culture = gregorian,
            WorkingHourUnit = Find(culture, static x => x.WorkingHourUnit) ?? "h",
            WorkingMinuteUnit = Find(culture, static x => x.WorkingMinuteUnit) ?? "m",
            WorkingWeekUnit = Find(culture, static x => x.WorkingWeekUnit) ?? "w",
            WorkingMonthUnit = Find(culture, static x => x.WorkingMonthUnit) ?? "mo",
            MonthDayPattern = DateTexts.MonthDayPattern(gregorian),
            DateWithDayFormat = Find(culture, static x => x.DateWithDayFormat) ?? "{0}",
            YearFormat = Find(culture, static x => x.YearFormat) ?? "{0}",
            FiscalYearFormat = Find(culture, static x => x.FiscalYearFormat) ?? "{0}",
            YearMonthFormat = Find(culture, static x => x.YearMonthFormat) ?? "{0}",
            MonthFormat = Find(culture, static x => x.MonthFormat) ?? "{1}",
            QuarterFormat = Find(culture, static x => x.QuarterFormat) ?? "{3}",
            WeekFormat = Find(culture, static x => x.WeekFormat) ?? "{4}",
            HourFormat = Find(culture, static x => x.HourFormat) ?? "{0}",
            MinuteFormat = Find(culture, static x => x.MinuteFormat) ?? "{1}",
            DateTimeFormat = Find(culture, static x => x.DateTimeFormat) ?? "{0} {1}",
            Dates = new DateRules(
                Find(culture, static x => x.Eras is { Count: > 0 } eras ? eras : null) ?? [],
                Find(culture, static x => x.EraFirstYear),
                Find(culture, static x => x.DateForms is { Count: > 0 } forms ? forms : null) ?? []),
            DateOrder = DateTexts.OrderOf(gregorian),
            EditDateFormat = DateTexts.EditFormat(gregorian),
            Readings = Find(culture, static x => x.Readings),
            DateReadings = Find(culture, static x => x.DateReadings)
        };
    }

    internal string ColumnName(GanttColumnKind kind, CultureInfo culture) => Find(culture, static x => x.Columns, kind) ?? string.Empty;

    internal string? ViolationText(GanttTaskEnd end, CultureInfo culture) => Find(culture, static x => x.Violations, end);

    internal string? ConstraintViolationText(GanttConstraintType type, CultureInfo culture) => Find(culture, static x => x.ConstraintViolations, type);

    internal string ConstraintTypeName(GanttConstraintType type, CultureInfo culture) => Find(culture, static x => x.ConstraintTypes, type) ?? type.ToString();

    internal string LateText(GanttScheduleStatus status, GanttLanguage language, CultureInfo culture)
    {
        var name = status.Reason is { } reason ? Find(culture, static x => x.LateReasons, reason) ?? reason.ToString() : string.Empty;
        return status.Days > 0 ? TextFormats.Fill(Find(culture, static x => x.LateFormat) ?? "{0} ({1})", name, TextFormats.LateDays(status.Days, language)) : name;
    }

    internal string TotalRowName(CultureInfo culture) => Find(culture, static x => x.TotalRowName) ?? string.Empty;

    internal string UnassignedRowName(CultureInfo culture) => Find(culture, static x => x.UnassignedRowName) ?? string.Empty;

    internal string UngroupedRowName(CultureInfo culture) => Find(culture, static x => x.UngroupedRowName) ?? string.Empty;

    internal string CommandName(string name, CultureInfo culture) => Find(culture, static x => x.Commands, name) ?? name;

    internal string DependencyTypeName(GanttDependencyType type, CultureInfo culture) => Find(culture, static x => x.DependencyTypes, type) ?? type.ToString();

    internal string ModeName(GanttTaskMode mode, CultureInfo culture) => Find(culture, static x => x.Modes, mode) ?? mode.ToString();

    internal string ReasonTemplate(GanttReasonKind kind, CultureInfo culture) => Find(culture, static x => x.Reasons, kind) ?? "{0}";

    internal string Text(CultureInfo culture, Func<GanttTexts, string?> pick) => Find(culture, pick) ?? string.Empty;

    internal static string Fill(string format, string argument) => Format(format, [argument]) ?? argument;

    private static string? Format(string text, ImmutableArray<string> arguments)
    {
        try
        {
            return String.Format(CultureInfo.InvariantCulture, text, [.. arguments]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private string? Find<TKey>(CultureInfo culture, Func<GanttTexts, IReadOnlyDictionary<TKey, string>> pick, TKey key)
        where TKey : notnull
    {
        for (var current = culture; ; current = current.Parent)
        {
            if (Cultures.TryGetValue(current.Name, out var texts) && pick(texts).TryGetValue(key, out var value) && (value.Length > 0))
            {
                return value;
            }

            if (current.Name.Length == 0)
            {
                return pick(GanttTexts.English).GetValueOrDefault(key);
            }
        }
    }

    private T? Find<T>(CultureInfo culture, Func<GanttTexts, T?> pick)
        where T : class
    {
        for (var current = culture; ; current = current.Parent)
        {
            if (Cultures.TryGetValue(current.Name, out var texts) && (pick(texts) is { } value) && ((value is not string text) || (text.Length > 0)))
            {
                return value;
            }

            if (current.Name.Length == 0)
            {
                return pick(GanttTexts.English);
            }
        }
    }
}
