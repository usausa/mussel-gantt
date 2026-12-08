namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text.Json;

internal static class SnapshotContent
{
    public static bool Same(GanttSnapshot x, GanttSnapshot y) =>
        ReferenceEquals(x, y) ||
        (SameItems(x.Tasks, y.Tasks, Same) &&
         SameItems(x.Dependencies, y.Dependencies, Same) &&
         SameItems(x.Resources, y.Resources, Same) &&
         Same(x.Calendar, y.Calendar) &&
         (x.StatusDate == y.StatusDate));

    public static bool Same(GanttTask x, GanttTask y) =>
        ReferenceEquals(x, y) || ((PartsOf(x, y) == GanttChangeParts.None) && String.Equals(x.Id, y.Id, StringComparison.Ordinal));

    public static bool Same(GanttDependency x, GanttDependency y) =>
        ReferenceEquals(x, y) || ((x.Key == y.Key) && (PartsOf(x, y) == GanttChangeParts.None));

    public static bool Same(GanttResource x, GanttResource y) =>
        ReferenceEquals(x, y) || (String.Equals(x.Id, y.Id, StringComparison.Ordinal) && (PartsOf(x, y) == GanttChangeParts.None));

    public static bool Same(GanttCalendar x, GanttCalendar y)
    {
        if (ReferenceEquals(x, y))
        {
            return true;
        }

        if (!x.NonWorkingDays.ToHashSet().SetEquals(y.NonWorkingDays) || (x.Days.Length != y.Days.Length))
        {
            return false;
        }

        var days = x.Days.ToDictionary(static day => day.Date);
        foreach (var day in y.Days)
        {
            if (!days.TryGetValue(day.Date, out var other) || (other != day))
            {
                return false;
            }
        }

        return true;
    }

    public static GanttChangeParts PartsOf(GanttTask x, GanttTask y)
    {
        var parts = GanttChangeParts.None;
        if ((x.Start != y.Start) || (x.Finish != y.Finish))
        {
            parts |= GanttChangeParts.Dates;
        }

        if (x.Deadline != y.Deadline)
        {
            parts |= GanttChangeParts.Deadline;
        }

        if (x.Progress != y.Progress)
        {
            parts |= GanttChangeParts.Progress;
        }

        if (!String.Equals(x.Name, y.Name, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Name;
        }

        if (x.Kind != y.Kind)
        {
            parts |= GanttChangeParts.Kind;
        }

        if (x.Mode != y.Mode)
        {
            parts |= GanttChangeParts.Mode;
        }

        if (x.Constraint != y.Constraint)
        {
            parts |= GanttChangeParts.Constraint;
        }

        if (!String.Equals(x.ParentId, y.ParentId, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Parent;
        }

        if (!String.Equals(x.Notes, y.Notes, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Notes;
        }

        if (!String.Equals(x.Color, y.Color, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Color;
        }

        if (!SameIds(x.ResourceIds, y.ResourceIds))
        {
            parts |= GanttChangeParts.Assignments;
        }

        if (!SameData(x.Data, y.Data))
        {
            parts |= GanttChangeParts.Data;
        }

        return parts;
    }

    public static GanttChangeParts PartsOf(GanttDependency x, GanttDependency y)
    {
        var parts = GanttChangeParts.None;
        if (x.Type != y.Type)
        {
            parts |= GanttChangeParts.Type;
        }

        if (x.Lag != y.Lag)
        {
            parts |= GanttChangeParts.Lag;
        }

        return parts;
    }

    public static GanttChangeParts PartsOf(GanttResource x, GanttResource y)
    {
        var parts = GanttChangeParts.None;
        if (!String.Equals(x.Name, y.Name, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Name;
        }

        if (!String.Equals(x.Color, y.Color, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Color;
        }

        return parts;
    }

    public static bool SameData(object? x, object? y) =>
        ReferenceEquals(x, y) || ((x is JsonElement a) && (y is JsonElement b) ? JsonElement.DeepEquals(a, b) : Equals(x, y));

    public static bool SameIds(ImmutableArray<string> x, ImmutableArray<string> y) =>
        (x == y) || (x.IsDefaultOrEmpty && y.IsDefaultOrEmpty) || (!x.IsDefault && !y.IsDefault && x.SequenceEqual(y, StringComparer.Ordinal));

    private static bool SameItems<T>(ImmutableArray<T> x, ImmutableArray<T> y, Func<T, T, bool> same)
    {
        if (x == y)
        {
            return true;
        }

        if (x.Length != y.Length)
        {
            return false;
        }

        for (var i = 0; i < x.Length; i++)
        {
            if (!same(x[i], y[i]))
            {
                return false;
            }
        }

        return true;
    }
}
