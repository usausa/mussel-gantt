namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

internal static class TextFormats
{
    private const string WorkingDay = "d";

    private const string CalendarDay = "ed";

    private static readonly (string Name, GanttDependencyType Type)[] TypeNames =
    [
        ("FS", GanttDependencyType.FinishToStart),
        ("SS", GanttDependencyType.StartToStart),
        ("FF", GanttDependencyType.FinishToFinish),
        ("SF", GanttDependencyType.StartToFinish)
    ];

    public static string Duration(int days, GanttLanguage language) => days.ToString(CultureInfo.InvariantCulture) + language.WorkingDayUnit;

    public static GanttReason? ReadDuration(string text, GanttLanguage language, out int days)
    {
        days = 0;
        var value = text.Trim();
        var digits = CountDigits(value, 0);
        var unit = value[digits..];
        if ((digits == 0) || ((unit.Length > 0) && !String.Equals(unit, WorkingDay, StringComparison.OrdinalIgnoreCase) && !String.Equals(unit, language.WorkingDayUnit, StringComparison.OrdinalIgnoreCase)))
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        if (digits > 4)
        {
            return Reason(GanttReasonKind.OutOfRange, value);
        }

        days = Int32.Parse(value.AsSpan(0, digits), NumberStyles.None, CultureInfo.InvariantCulture);
        return null;
    }

    public static string Lag(GanttLag lag, GanttLanguage language) =>
        (lag.Value < 0 ? "-" : "+") +
        Math.Abs((long)lag.Value).ToString(CultureInfo.InvariantCulture) +
        (lag.Unit == GanttLagUnit.CalendarDays ? language.CalendarDayUnit : language.WorkingDayUnit);

    public static string TypeName(GanttDependencyType type) => type switch
    {
        GanttDependencyType.StartToStart => "SS",
        GanttDependencyType.FinishToFinish => "FF",
        GanttDependencyType.StartToFinish => "SF",
        _ => "FS"
    };

    public static string Predecessors(GanttSnapshot snapshot, string taskId, GanttNumbering numbering, GanttLanguage language)
    {
        var list = snapshot.PredecessorsOf(taskId);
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

    public static string Dependency(GanttSnapshot snapshot, GanttDependency dependency, GanttNumbering numbering, GanttLanguage language)
    {
        var builder = new StringBuilder();
        AppendDependency(builder, snapshot, dependency, numbering, language);
        return builder.ToString();
    }

    public static string DateWithDay(DateOnly date, GanttLanguage language) =>
        Fill(language.DateWithDayFormat, date.ToString("d", language.Culture), language.Culture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek));

    public static string Resources(GanttSnapshot snapshot, GanttTask task, GanttLanguage language)
    {
        if (task.ResourceIds.IsEmpty)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var resourceId in task.ResourceIds)
        {
            if (snapshot.FindResource(resourceId) is not { } resource)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(language.ListSeparator);
            }

            builder.Append(resource.Name);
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
        GanttNumbering numbering,
        GanttLanguage language)
    {
        var builder = ImmutableArray.CreateBuilder<GanttDependency>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in Split(text, language.ListSeparators))
        {
            if (!TryReadItem(item, numbering, language, out var number, out var type, out var lag))
            {
                return ([], Reason(GanttReasonKind.Unreadable, item));
            }

            if ((lag is { } value) && (value.Value is < -Dates.MaxLag or > Dates.MaxLag))
            {
                return ([], Reason(GanttReasonKind.OutOfRange, item));
            }

            var predecessor = numbering == GanttNumbering.Wbs ? snapshot.FindByWbsNumber(number) : FindByRow(snapshot, number);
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

            builder.Add(new GanttDependency { PredecessorId = predecessor.Id, SuccessorId = taskId, Type = type, Lag = lag ?? default });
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

    public static IEnumerable<string> SplitList(string text, GanttLanguage language) => Split(text, language.ListSeparators);

    public static string FoldWidth(string text)
    {
        if (!text.AsSpan().ContainsAnyInRange('\u3000', '\uFF5E'))
        {
            return text;
        }

        return String.Create(text.Length, text, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                var c = source[i];
                span[i] = c switch
                {
                    '\u3000' => ' ',
                    >= '\uFF01' and <= '\uFF5E' => (char)(c - 0xFEE0),
                    _ => c
                };
            }
        });
    }

    public static GanttReason? ReadProgress(string text, out int progress)
    {
        progress = 0;
        var value = FoldWidth(text).Trim();
        var number = (value.Length > 0) && (value[^1] == '%') ? value[..^1].TrimEnd() : value;
        if ((number.Length == 0) || !Int32.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out progress))
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        return progress > 100 ? Reason(GanttReasonKind.OutOfRange, value) : null;
    }

    public static GanttReason? ReadDate(string text, GanttLanguage language, DateOnly reference, out DateOnly date)
    {
        var value = StripDayName(FoldWidth(text).Trim(), language.Culture);
        if (!DateOnly.TryParse(value, language.Culture, DateTimeStyles.AllowWhiteSpaces, out date))
        {
            return Reason(GanttReasonKind.Unreadable, text.Trim());
        }

        if ((CountNumbers(value) == 2) && (NearestYear(date.Month, date.Day, reference) is { } nearest))
        {
            date = nearest;
        }

        return null;
    }

    public static GanttReason? ReadLag(string text, GanttLanguage language, out GanttLag lag)
    {
        lag = default;
        var value = text.Trim();
        if (value.Length == 0)
        {
            return null;
        }

        var index = value[0] is '+' or '-' ? 1 : 0;
        var digits = CountDigits(value, index);
        if ((digits == 0) || (digits > 9))
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        var amount = Int32.Parse(value.AsSpan(index, digits), NumberStyles.None, CultureInfo.InvariantCulture);
        var unit = value[(index + digits)..].Trim();
        var lagUnit = unit.Length == 0 ? GanttLagUnit.WorkingDays : ReadUnit(unit, language);
        if (lagUnit is not { } known)
        {
            return Reason(GanttReasonKind.Unreadable, value);
        }

        if (amount > Dates.MaxLag)
        {
            return Reason(GanttReasonKind.OutOfRange, value);
        }

        lag = new GanttLag(value[0] == '-' ? -amount : amount, known);
        return null;
    }

    public static DateOnly? NearestYear(int month, int day, DateOnly reference)
    {
        DateOnly? best = null;
        for (var year = reference.Year - 1; year <= reference.Year + 1; year++)
        {
            if ((year < 1) || (year > 9999) || (month < 1) || (month > 12) || (day < 1) || (day > DateTime.DaysInMonth(year, month)))
            {
                continue;
            }

            var candidate = new DateOnly(year, month, day);
            if ((best is not { } chosen) || (Math.Abs(candidate.DayNumber - reference.DayNumber) < Math.Abs(chosen.DayNumber - reference.DayNumber)))
            {
                best = candidate;
            }
        }

        return best;
    }

    public static string Number(GanttSnapshot snapshot, string id, GanttNumbering numbering) =>
        numbering == GanttNumbering.Wbs
            ? snapshot.GetWbsNumber(id) ?? string.Empty
            : snapshot.GetRowNumber(id).ToString(CultureInfo.InvariantCulture);

    private static void AppendDependency(StringBuilder builder, GanttSnapshot snapshot, GanttDependency dependency, GanttNumbering numbering, GanttLanguage language)
    {
        builder.Append(Number(snapshot, dependency.PredecessorId, numbering));
        if ((dependency.Type != GanttDependencyType.FinishToStart) || (dependency.Lag.Value != 0))
        {
            builder.Append(TypeName(dependency.Type));
            if (dependency.Lag.Value != 0)
            {
                builder.Append(Lag(dependency.Lag, language));
            }
        }
    }

    private static GanttTask? FindByRow(GanttSnapshot snapshot, string number) =>
        Int32.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var row) ? snapshot.FindByRowNumber(row) : null;

    private static GanttReason Reason(GanttReasonKind kind, string argument) => new(kind) { Arguments = [argument] };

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

    private static int CountNumbers(string text)
    {
        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (Char.IsAsciiDigit(text[i]) && ((i == 0) || !Char.IsAsciiDigit(text[i - 1])))
            {
                count++;
            }
        }

        return count;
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

    private static bool TryReadItem(string item, GanttNumbering numbering, GanttLanguage language, out string number, out GanttDependencyType type, out GanttLag? lag)
    {
        number = string.Empty;
        type = GanttDependencyType.FinishToStart;
        lag = null;
        var index = 0;
        while (true)
        {
            var digits = CountDigits(item, index);
            if (digits == 0)
            {
                return false;
            }

            index += digits;
            if ((numbering == GanttNumbering.Wbs) && (index < item.Length - 1) && (item[index] == '.') && Char.IsAsciiDigit(item[index + 1]))
            {
                index++;
                continue;
            }

            break;
        }

        number = item[..index];
        if (index + 2 <= item.Length)
        {
            foreach (var (name, value) in TypeNames)
            {
                if (String.Compare(item, index, name, 0, 2, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    type = value;
                    index += 2;
                    break;
                }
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
        var lagDigits = CountDigits(item, index);
        if ((lagDigits == 0) || (lagDigits > 9))
        {
            return false;
        }

        var amount = sign * Int32.Parse(item.AsSpan(index, lagDigits), NumberStyles.None, CultureInfo.InvariantCulture);
        var unit = item[(index + lagDigits)..];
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

        if (String.Equals(unit, WorkingDay, StringComparison.OrdinalIgnoreCase) || String.Equals(unit, language.WorkingDayUnit, StringComparison.OrdinalIgnoreCase))
        {
            return GanttLagUnit.WorkingDays;
        }

        return null;
    }
}
