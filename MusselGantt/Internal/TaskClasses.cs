namespace MusselGantt.Internal;

using System.Text;

internal static class TaskClasses
{
    private const string Reserved = "mussel-gantt-";

    public static string Join(string? custom, int progress, GanttScheduleState? schedule, bool critical)
    {
        var builder = new StringBuilder(progress >= 100 ? "mussel-gantt-is-complete" : progress > 0 ? "mussel-gantt-is-in-progress" : "mussel-gantt-is-not-started");
        if (schedule == GanttScheduleState.Late)
        {
            builder.Append(" mussel-gantt-is-late");
        }
        else if (schedule == GanttScheduleState.Ahead)
        {
            builder.Append(" mussel-gantt-is-ahead");
        }

        if (critical)
        {
            builder.Append(" mussel-gantt-is-critical");
        }

        foreach (var name in NamesIn(custom))
        {
            builder.Append(' ').Append(name);
        }

        return builder.ToString();
    }

    public static string? Names(string? custom) => String.Join(' ', NamesIn(custom)) is { Length: > 0 } names ? names : null;

    private static IEnumerable<string> NamesIn(string? custom) =>
        custom is null ? [] : custom.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(static x => IsName(x) && !x.StartsWith(Reserved, StringComparison.OrdinalIgnoreCase));

    private static bool IsName(string name)
    {
        var start = name[0] == '-' ? 1 : 0;
        if ((start >= name.Length) || !IsStart(name[start]))
        {
            return false;
        }

        for (var i = start + 1; i < name.Length; i++)
        {
            if (!IsStart(name[i]) && !Char.IsAsciiDigit(name[i]) && (name[i] != '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsStart(char c) => Char.IsAsciiLetter(c) || (c == '_');
}
