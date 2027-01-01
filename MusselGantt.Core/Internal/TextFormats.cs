namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

internal static class TextFormats
{
    private const string WorkingDay = "d";

    private const string CalendarDay = "ed";

    private const string WorkingHour = "h";

    private const string WorkingMinute = "m";

    private const string WorkingWeek = "w";

    private const string WorkingMonth = "mo";

    private const string Percent = "%";

    private static readonly (string Name, GanttDependencyType Type)[] TypeNames =
    [
        ("FS", GanttDependencyType.FinishToStart),
        ("SS", GanttDependencyType.StartToStart),
        ("FF", GanttDependencyType.FinishToFinish),
        ("SF", GanttDependencyType.StartToFinish)
    ];

    public static string Duration(double days, GanttLanguage language) => Duration(days, GanttDurationUnit.WorkingDays, language);

    public static string Duration(double value, GanttDurationUnit unit, GanttLanguage language) => Number(value) + UnitText(unit, language);

    public static double DurationLimit(GanttDurationUnit unit) => unit switch
    {
        GanttDurationUnit.WorkingHours => Dates.MaxDuration * 24.0,
        GanttDurationUnit.WorkingMinutes => Dates.MaxDuration * 1440.0,
        _ => Dates.MaxDuration
    };

    public static string LateDays(double days, GanttLanguage language) =>
        (Math.Ceiling(Math.Round(days * 100) / 10) / 10).ToString("0.#", CultureInfo.InvariantCulture) + language.WorkingDayUnit;

    public static GanttReason? ReadDuration(string text, GanttLanguage language, GanttDurationUnit fallback, out double value, out GanttDurationUnit unit)
    {
        value = 0;
        unit = fallback;
        var normalized = TextReading.Normalize(text, language);
        var length = ReadNumber(normalized, 0, out var number);
        var suffix = normalized[length..].Trim();
        var known = suffix.Length == 0 ? fallback : ReadDurationUnit(suffix, language);
        if ((length == 0) || (known is not { } read))
        {
            return Reason(GanttReasonKind.Unreadable, normalized);
        }

        if (number > DurationLimit(read))
        {
            return Reason(GanttReasonKind.OutOfRange, normalized);
        }

        value = number;
        unit = read;
        return null;
    }

    public static string Variance(double days, GanttLanguage language) =>
        (Math.Round(days, 2) > 0 ? "+" : string.Empty) + Number(days) + language.WorkingDayUnit;

    public static string Lag(GanttLag lag, GanttLanguage language) =>
        (lag.Value < 0 ? "-" : "+") +
        Number(Math.Abs(lag.Value)) +
        lag.Unit switch
        {
            GanttLagUnit.CalendarDays => language.CalendarDayUnit,
            GanttLagUnit.WorkingHours => language.WorkingHourUnit,
            GanttLagUnit.WorkingMinutes => language.WorkingMinuteUnit,
            GanttLagUnit.WorkingWeeks => language.WorkingWeekUnit,
            GanttLagUnit.WorkingMonths => language.WorkingMonthUnit,
            GanttLagUnit.Percent => Percent,
            _ => language.WorkingDayUnit
        };

    public static string UnitText(GanttDurationUnit unit, GanttLanguage language) => unit switch
    {
        GanttDurationUnit.WorkingHours => language.WorkingHourUnit,
        GanttDurationUnit.WorkingMinutes => language.WorkingMinuteUnit,
        _ => language.WorkingDayUnit
    };

    public static string TypeName(GanttDependencyType type) => type switch
    {
        GanttDependencyType.StartToStart => "SS",
        GanttDependencyType.FinishToFinish => "FF",
        GanttDependencyType.StartToFinish => "SF",
        _ => "FS"
    };

    public static string Predecessors(GanttSnapshot snapshot, string taskId, TaskNumbering numbering, GanttLanguage language) =>
        Predecessors(snapshot, snapshot.GetPredecessors(taskId), numbering, language);

    public static string Predecessors(GanttSnapshot snapshot, IReadOnlyList<GanttDependency> list, TaskNumbering numbering, GanttLanguage language)
    {
        if (list.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        if (list.Count == 1)
        {
            AppendDependency(builder, snapshot, list[0], numbering, language);
            return builder.ToString();
        }

        var ordered = new GanttDependency[list.Count];
        var rows = new int[list.Count];
        for (var i = 0; i < list.Count; i++)
        {
            ordered[i] = list[i];
            rows[i] = snapshot.RowOf(list[i].PredecessorId);
        }

        Array.Sort(rows, ordered);
        foreach (var dependency in ordered)
        {
            if (builder.Length > 0)
            {
                builder.Append(language.ListSeparator);
            }

            AppendDependency(builder, snapshot, dependency, numbering, language);
        }

        return builder.ToString();
    }

    public static string Dependency(GanttSnapshot snapshot, GanttDependency dependency, TaskNumbering numbering, GanttLanguage language)
    {
        var builder = new StringBuilder();
        AppendDependency(builder, snapshot, dependency, numbering, language);
        return builder.ToString();
    }

    public static string Successor(GanttSnapshot snapshot, GanttDependency dependency, TaskNumbering numbering, GanttLanguage language) =>
        Number(snapshot, dependency.SuccessorId, numbering) + Relation(dependency, language);

    public static string Relation(GanttDependency dependency, GanttLanguage language)
    {
        if (dependency.Lag.Value != 0)
        {
            return TypeName(dependency.Type) + Lag(dependency.Lag, language);
        }

        return dependency.Type == GanttDependencyType.FinishToStart ? string.Empty : TypeName(dependency.Type);
    }

    public static string DateWithDay(DateOnly date, GanttLanguage language) =>
        Fill(language.DateWithDayFormat, date.ToString("d", language.Culture), language.Culture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek));

    public static string Resources(GanttSnapshot snapshot, GanttTask task, GanttLanguage language)
    {
        if (task.Assignments.IsEmpty)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var assignment in task.Assignments)
        {
            if (snapshot.FindResource(assignment.ResourceId) is not { } resource)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(language.ListSeparator);
            }

            builder.Append(resource.Name);
            if (assignment.Units != 100)
            {
                builder.Append('[').Append(assignment.Units.ToString(CultureInfo.InvariantCulture)).Append("%]");
            }
        }

        return builder.ToString();
    }

    public static string TimeLabel(string format, GanttLanguage language, int year, int month, int quarter, int week, DateOnly weekStart) =>
        Fill(
            format,
            year.ToString(CultureInfo.InvariantCulture),
            month.ToString(CultureInfo.InvariantCulture),
            language.Culture.DateTimeFormat.GetAbbreviatedMonthName(month),
            quarter.ToString(CultureInfo.InvariantCulture),
            week.ToString(CultureInfo.InvariantCulture),
            weekStart.ToString(language.MonthDayPattern, language.Culture));

    public static string Fill(string format, params object[] values)
    {
        try
        {
            return String.Format(CultureInfo.InvariantCulture, format, values);
        }
        catch (FormatException)
        {
            return String.Join(" ", values);
        }
    }

    public static (ImmutableArray<GanttDependency> Dependencies, GanttReason? Reason) ReadPredecessors(
        GanttSnapshot snapshot,
        string taskId,
        string text,
        TaskNumbering numbering,
        GanttLanguage language)
    {
        var builder = ImmutableArray.CreateBuilder<GanttDependency>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var reading = numbering.Format is { } format ? numbering with { Format = TextReading.Normalize(format, language) } : numbering;
        foreach (var item in Split(TextReading.Normalize(text, language), language.ListSeparators))
        {
            if (!TryReadItem(snapshot, item, reading, language, out var number, out var predecessor, out var type, out var lag))
            {
                return ([], Reason(GanttReasonKind.Unreadable, item));
            }

            if ((lag is { } value) && (Math.Abs(value.Value) > Dates.MaxLagOf(value.Unit)))
            {
                return ([], Reason(GanttReasonKind.OutOfRange, item));
            }

            if (predecessor is null)
            {
                return ([], Reason(GanttReasonKind.MissingTask, number));
            }

            if (String.Equals(predecessor.Id, taskId, StringComparison.Ordinal) ||
                snapshot.GetAncestors(taskId).Any(x => String.Equals(x.Id, predecessor.Id, StringComparison.Ordinal)) ||
                snapshot.GetAncestors(predecessor.Id).Any(x => String.Equals(x.Id, taskId, StringComparison.Ordinal)))
            {
                return ([], Reason(GanttReasonKind.SelfOrFamily, number));
            }

            if (!seen.Add(predecessor.Id))
            {
                return ([], Reason(GanttReasonKind.Duplicate, number));
            }

            if (snapshot.HasChildren(taskId) && (type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish))
            {
                return ([], Reason(GanttReasonKind.GroupSuccessor, item));
            }

            builder.Add(new GanttDependency { PredecessorId = predecessor.Id, SuccessorId = taskId, Type = type, Lag = KeepLag(lag ?? default, snapshot.FindDependency(predecessor.Id, taskId)) });
        }

        var dependencies = builder.ToImmutable();
        var editor = new SnapshotEditor(snapshot, null);
        try
        {
            editor.SetPredecessors(taskId, dependencies);
        }
        catch (GanttException)
        {
            return ([], new GanttReason(GanttReasonKind.Cycle));
        }

        return (dependencies, null);
    }

    public static GanttReason? ReadProgress(string text, GanttLanguage language, out int progress)
    {
        var value = TextReading.Normalize(text, language);
        if (!TryReadPercent(value, out progress))
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        return progress > 100 ? Reason(GanttReasonKind.OutOfRange, value) : null;
    }

    public static GanttReason? ReadUnits(string text, GanttLanguage language, out int units)
    {
        var value = TextReading.Normalize(text, language);
        return TryReadPercent(value, out units) ? null : Reason(GanttReasonKind.Unreadable, value);
    }

    public static GanttReason? ReadDate(string text, GanttLanguage language, DateOnly reference, out DateOnly date)
    {
        var value = TextReading.NormalizeDate(text, language);
        return TextReading.TryReadDate(value, language, reference, out date) || TextReading.TryReadDate(StripDayName(value, language.Culture), language, reference, out date)
            ? null
            : Reason(GanttReasonKind.Unreadable, text.Trim());
    }

    public static string EditDate(DateOnly date, GanttLanguage language) => date.ToString(language.EditDateFormat, language.Culture);

    public static string DateTimeWithDay(DateTime time, bool end, GanttLanguage language)
    {
        var (date, clock) = Clock(time, end);
        return Fill(language.DateTimeFormat, DateWithDay(date, language), clock);
    }

    public static string EditDateTime(DateTime time, bool end, GanttLanguage language)
    {
        var (date, clock) = Clock(time, end);
        return EditDate(date, language) + " " + clock;
    }

    public static string ClockText(DateTime time, bool end) => Clock(time, end).Text;

    public static GanttReason? ReadDateTime(string text, GanttLanguage language, DateOnly reference, out DateOnly date, out TimeSpan? time)
    {
        var value = TextReading.ToHalfwidth(text).Trim();
        time = null;
        var end = value.Length;
        var minute = end;
        while ((minute > 0) && Char.IsAsciiDigit(value[minute - 1]))
        {
            minute--;
        }

        if ((end - minute == 2) && (minute > 1) && (value[minute - 1] == ':'))
        {
            var colon = minute - 1;
            var hour = colon;
            while ((hour > 0) && Char.IsAsciiDigit(value[hour - 1]) && (colon - hour < 2))
            {
                hour--;
            }

            if (hour < colon)
            {
                var hours = TextReading.Number(value.AsSpan(hour, colon - hour));
                var minutes = TextReading.Number(value.AsSpan(minute));
                if ((minutes > 59) || (hours > 24) || ((hours == 24) && (minutes > 0)))
                {
                    date = reference;
                    return Reason(GanttReasonKind.Unreadable, text.Trim());
                }

                time = new TimeSpan(hours, minutes, 0);
                value = value[..hour].TrimEnd();
                if (value.Length == 0)
                {
                    date = reference;
                    return null;
                }
            }
        }

        return ReadDate(value, language, reference, out date) is null ? null : Reason(GanttReasonKind.Unreadable, text.Trim());
    }

    private static (DateOnly Date, string Text) Clock(DateTime time, bool end)
    {
        var date = Dates.Day(time);
        if (end && (time.TimeOfDay == TimeSpan.Zero) && (date > DateOnly.MinValue))
        {
            return (date.AddDays(-1), "24:00");
        }

        return (date, time.ToString("H:mm", CultureInfo.InvariantCulture));
    }

    public static GanttLag KeepLag(GanttLag lag, GanttDependency? current) =>
        (current is not null) && (lag.Unit == current.Lag.Unit) && IsShownAs(current.Lag.Value, lag.Value) ? current.Lag : lag;

    public static bool IsShownAs(double value, double shown) => Rounded(value).Equals(shown);

    public static GanttReason? ReadLag(string text, GanttLanguage language, out GanttLag lag)
    {
        lag = default;
        var value = TextReading.Normalize(text, language);
        if (value.Length == 0)
        {
            return null;
        }

        var index = value[0] is '+' or '-' ? 1 : 0;
        var length = ReadNumber(value, index, out var amount);
        if (length == 0)
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        var unit = value[(index + length)..].Trim();
        var lagUnit = unit.Length == 0 ? GanttLagUnit.WorkingDays : ReadUnit(unit, language);
        if (lagUnit is not { } known)
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        if (amount > Dates.MaxLagOf(known))
        {
            return Reason(GanttReasonKind.OutOfRange, value);
        }

        lag = new GanttLag(value[0] == '-' ? -amount : amount, known);
        return null;
    }

    public static string Number(GanttSnapshot snapshot, string id, TaskNumbering numbering) => numbering.NumberOf(snapshot, id);

    private static void AppendDependency(StringBuilder builder, GanttSnapshot snapshot, GanttDependency dependency, TaskNumbering numbering, GanttLanguage language)
    {
        builder.Append(Number(snapshot, dependency.PredecessorId, numbering)).Append(Relation(dependency, language));
    }

    private static GanttReason Reason(GanttReasonKind kind, string argument) => new(kind) { Arguments = [argument] };

    private static bool TryReadPercent(string value, out int number)
    {
        var digits = (value.Length > 0) && (value[^1] == '%') ? value[..^1].TrimEnd() : value;
        number = 0;
        return (digits.Length > 0) && Int32.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static IEnumerable<string> Split(string text, IEnumerable<string> separators)
    {
        var parts = new List<string> { text };
        foreach (var separator in separators)
        {
            parts = [.. parts.SelectMany(x => x.Split(separator))];
        }

        return parts.Select(static x => x.Trim()).Where(static x => x.Length > 0);
    }

    private static string StripDayName(string text, CultureInfo culture)
    {
        var format = culture.DateTimeFormat;
        var english = CultureInfo.InvariantCulture.DateTimeFormat;
        var names = format.AbbreviatedDayNames.Concat(format.DayNames).Concat(english.AbbreviatedDayNames).Concat(english.DayNames)
            .Where(static x => x.Length > 0)
            .OrderByDescending(static x => x.Length)
            .ToArray();
        var value = text;
        foreach (var name in names)
        {
            if (value.EndsWith($"({name})", StringComparison.OrdinalIgnoreCase))
            {
                value = value[..^(name.Length + 2)].TrimEnd();
                break;
            }

            if (value.EndsWith(name, StringComparison.OrdinalIgnoreCase) && (value.Length > name.Length) && !Char.IsLetter(value[^(name.Length + 1)]))
            {
                value = value[..^name.Length].TrimEnd(' ', ',');
                break;
            }
        }

        foreach (var name in names)
        {
            if (value.StartsWith($"({name})", StringComparison.OrdinalIgnoreCase))
            {
                return value[(name.Length + 2)..].TrimStart();
            }

            if (value.StartsWith(name, StringComparison.OrdinalIgnoreCase) && (value.Length > name.Length) && !Char.IsLetter(value[name.Length]))
            {
                return value[name.Length..].TrimStart(' ', ',');
            }
        }

        return value;
    }

    private static int CountDigits(string text, int start)
    {
        var index = start;
        while ((index < text.Length) && Char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return index - start;
    }

    private static bool TryReadItem(GanttSnapshot snapshot, string item, TaskNumbering numbering, GanttLanguage language, out string number, out GanttTask? predecessor, out GanttDependencyType type, out GanttLag? lag)
    {
        predecessor = null;
        if ((numbering.Kind == GanttNumbering.Row) || (numbering.Format is not { } format))
        {
            number = item[..NumberLength(item, numbering.Kind)];
            if ((number.Length == 0) || !TryReadRelation(item[number.Length..], language, out type, out lag))
            {
                type = default;
                lag = null;
                return false;
            }

            predecessor = numbering.Find(snapshot, number);
            return true;
        }

        var prefix = item.StartsWith(format.Prefix, StringComparison.OrdinalIgnoreCase) ? format.Prefix.Length : 0;
        (number, predecessor, type, lag) = ReadCode(snapshot, item, prefix, string.Empty, numbering, format, language);
        if ((predecessor is null) && (format.Prefix.Length > 0) && (ReadCode(snapshot, item, 0, format.Prefix, numbering, format, language) is { Predecessor: not null } omitted))
        {
            (number, predecessor, type, lag) = omitted;
        }

        return number.Length > 0;
    }

    private static (string Number, GanttTask? Predecessor, GanttDependencyType Type, GanttLag? Lag) ReadCode(GanttSnapshot snapshot, string item, int start, string omitted, TaskNumbering numbering, GanttWbsFormat format, GanttLanguage language)
    {
        (string Number, GanttTask? Predecessor, GanttDependencyType Type, GanttLag? Lag) result = (string.Empty, null, default, null);
        for (var length = item.Length; length > start; length--)
        {
            if (((length < item.Length) && format.Levels.Any(x => x.Separator.Contains(item[length], StringComparison.Ordinal))) || !TryReadRelation(item[length..], language, out var type, out var lag))
            {
                continue;
            }

            result = (item[..length], numbering.Find(snapshot, omitted + item[..length]), type, lag);
            if (result.Predecessor is not null)
            {
                break;
            }
        }

        return result;
    }

    private static int NumberLength(string item, GanttNumbering numbering)
    {
        var index = 0;
        while (true)
        {
            var digits = CountDigits(item, index);
            if (digits == 0)
            {
                return 0;
            }

            index += digits;
            if ((numbering == GanttNumbering.Wbs) && (index < item.Length - 1) && (item[index] == '.') && Char.IsAsciiDigit(item[index + 1]))
            {
                index++;
                continue;
            }

            return index;
        }
    }

    private static bool TryReadRelation(string item, GanttLanguage language, out GanttDependencyType type, out GanttLag? lag)
    {
        type = GanttDependencyType.FinishToStart;
        lag = null;
        var index = 0;
        foreach (var (name, value) in TypeNames)
        {
            if (item.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                type = value;
                index = name.Length;
                break;
            }
        }

        if (index == item.Length)
        {
            return true;
        }

        var sign = item[index] switch
        {
            '+' => 1,
            '-' => -1,
            _ => 0
        };
        if (sign == 0)
        {
            return false;
        }

        index++;
        var lagLength = ReadNumber(item, index, out var lagValue);
        if (lagLength == 0)
        {
            return false;
        }

        var amount = sign * lagValue;
        var unit = item[(index + lagLength)..];
        var lagUnit = unit.Length == 0 ? GanttLagUnit.WorkingDays : ReadUnit(unit, language);
        if (lagUnit is not { } known)
        {
            return false;
        }

        lag = new GanttLag(amount, known);
        return true;
    }

    private static GanttLagUnit? ReadUnit(string unit, GanttLanguage language)
    {
        if (String.Equals(unit, CalendarDay, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.CalendarDayUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttLagUnit.CalendarDays;
        }

        if (String.Equals(unit, WorkingWeek, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingWeekUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttLagUnit.WorkingWeeks;
        }

        if (String.Equals(unit, WorkingMonth, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingMonthUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttLagUnit.WorkingMonths;
        }

        if (String.Equals(unit, Percent, StringComparison.Ordinal))
        {
            return GanttLagUnit.Percent;
        }

        return ReadDurationUnit(unit, language) switch
        {
            GanttDurationUnit.WorkingDays => GanttLagUnit.WorkingDays,
            GanttDurationUnit.WorkingHours => GanttLagUnit.WorkingHours,
            GanttDurationUnit.WorkingMinutes => GanttLagUnit.WorkingMinutes,
            _ => null
        };
    }

    private static GanttDurationUnit? ReadDurationUnit(string unit, GanttLanguage language)
    {
        if (String.Equals(unit, WorkingDay, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingDayUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttDurationUnit.WorkingDays;
        }

        if (String.Equals(unit, WorkingHour, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingHourUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttDurationUnit.WorkingHours;
        }

        if (String.Equals(unit, WorkingMinute, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingMinuteUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttDurationUnit.WorkingMinutes;
        }

        return null;
    }

    private static double Rounded(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Number(double value)
    {
        var rounded = Rounded(value);
        return (rounded == 0 ? 0 : rounded).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static int ReadNumber(string text, int start, out double value)
    {
        value = 0;
        var whole = CountDigits(text, start);
        var end = start + whole;
        var fraction = 0;
        if ((end < text.Length) && (text[end] == '.'))
        {
            fraction = CountDigits(text, end + 1);
            end += fraction + 1;
        }

        if (((whole == 0) && (fraction == 0)) || (whole > 9) || (fraction > 9))
        {
            return 0;
        }

        value = Double.Parse(text.AsSpan(start, end - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        return end - start;
    }
}
