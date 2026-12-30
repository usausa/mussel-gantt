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
         SameCalendars(x, y) &&
         (x.StatusDate == y.StatusDate) &&
         (x.SchedulingDirection == y.SchedulingDirection));

    public static bool SameCalendars(GanttSnapshot x, GanttSnapshot y) =>
        ReferenceEquals(x.CalendarIndex, y.CalendarIndex) ||
        (SameItems(x.Calendars, y.Calendars, Same) && String.Equals(x.Calendar.Id, y.Calendar.Id, StringComparison.Ordinal));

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

        if (!String.Equals(x.Id, y.Id, StringComparison.Ordinal) ||
            !String.Equals(x.Name, y.Name, StringComparison.Ordinal) ||
            !String.Equals(x.BaseCalendarId, y.BaseCalendarId, StringComparison.Ordinal) ||
            !x.WorkingTimes.OrderBy(static time => time.Start).SequenceEqual(y.WorkingTimes.OrderBy(static time => time.Start)) ||
            (x.WeekDays.Length != y.WeekDays.Length) ||
            !x.WeekDays.OrderBy(static day => day.Day).SequenceEqual(y.WeekDays.OrderBy(static day => day.Day)) ||
            (x.Days.Length != y.Days.Length))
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

        if (!SameAssignments(x.Assignments, y.Assignments))
        {
            parts |= GanttChangeParts.Assignments;
        }

        if (!String.Equals(x.CalendarId, y.CalendarId, StringComparison.Ordinal) || (x.IgnoreResourceCalendars != y.IgnoreResourceCalendars))
        {
            parts |= GanttChangeParts.Calendar;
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

        if (!String.Equals(x.CalendarId, y.CalendarId, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Calendar;
        }

        if (x.MaxUnits != y.MaxUnits)
        {
            parts |= GanttChangeParts.Units;
        }

        if (!String.Equals(x.ParentId, y.ParentId, StringComparison.Ordinal))
        {
            parts |= GanttChangeParts.Parent;
        }

        return parts;
    }

    public static bool SameData(object? x, object? y) =>
        ReferenceEquals(x, y) || ((x is JsonElement a) && (y is JsonElement b) ? JsonElement.DeepEquals(a, b) : Equals(x, y));

    public static bool SameAssignments(ImmutableArray<GanttAssignment> x, ImmutableArray<GanttAssignment> y) =>
        (x == y) || (x.IsDefaultOrEmpty && y.IsDefaultOrEmpty) || (!x.IsDefault && !y.IsDefault && x.AsSpan().SequenceEqual(y.AsSpan()));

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
