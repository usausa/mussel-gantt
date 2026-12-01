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

        if (custom is not null)
        {
            foreach (var name in custom.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (IsName(name) && !name.StartsWith(Reserved, StringComparison.OrdinalIgnoreCase))
                {
                    builder.Append(' ').Append(name);
                }
            }
        }

        return builder.ToString();
    }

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
