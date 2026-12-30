namespace MusselGantt.Internal;

internal static class ScheduleRules
{
    private const double Tolerance = 1e-9;

    public static GanttScheduleStatus OnSchedule { get; } = new(GanttScheduleState.OnSchedule, 0, 0);

    public static double Duration(WorkCalendar work, GanttTask task) => task.Kind == GanttTaskKind.Milestone ? 0 : work.Days(task.Start, task.Finish);

    public static GanttScheduleStatus Schedule(WorkCalendar work, DateTime start, DateTime finish, double duration, bool milestone, int progress, DateTime asOf)
    {
        int expected;
        int ceiling;
        var finished = work.Compare(finish, asOf) <= 0;
        if (duration > 0)
        {
            var ratio = 100 * Math.Clamp(work.Days(start, asOf), 0, duration) / duration;
            expected = (int)Math.Floor(ratio + Tolerance);
            ceiling = (int)Math.Ceiling(ratio - Tolerance);
        }
        else
        {
            expected = finished ? 100 : 0;
            ceiling = expected;
        }

        if ((progress >= expected) && (progress <= ceiling))
        {
            return new GanttScheduleStatus(GanttScheduleState.OnSchedule, expected, 0);
        }

        var point = milestone ? 0 : duration * progress / 100;
        var now = work.Days(start, asOf);
        if (progress > ceiling)
        {
            return new GanttScheduleStatus(GanttScheduleState.Ahead, expected, Round(Math.Max(0, point - now)));
        }

        var reason = (finished, progress) switch
        {
            (true, _) => GanttLateReason.Finish,
            (_, 0) => GanttLateReason.Start,
            _ => GanttLateReason.Progress
        };
        return new GanttScheduleStatus(GanttScheduleState.Late, expected, Round(Math.Max(0, now - point)), reason);
    }

    public static (GanttTaskEnd End, DateTime Bound) Bound(WorkCalendar lagWork, WorkCalendar work, GanttDependencyType type, GanttLag lag, GanttTask predecessor, GanttTask successor) =>
        Bound(lagWork, work, type, lag, IsFromFinish(type) ? predecessor.Finish : predecessor.Start, successor);

    public static (GanttTaskEnd End, DateTime Bound) Bound(WorkCalendar lagWork, WorkCalendar work, GanttDependencyType type, GanttLag lag, DateTime anchor, GanttTask successor)
    {
        var milestone = successor.Kind == GanttTaskKind.Milestone;
        var end = Target(type, milestone);
        var side = SideOf(end, milestone);
        var bound = Advance(lagWork, anchor, lag, side);
        return (end, ReferenceEquals(lagWork, work) ? bound : work.Snap(bound, side));
    }

    public static DateTime LatestAnchor(WorkCalendar lagWork, WorkCalendar work, GanttDependencyType type, GanttLag lag, bool milestone, DateTime start, DateTime finish)
    {
        var end = Target(type, milestone);
        var limit = work.At(work.Ticks(end == GanttTaskEnd.Start ? start : finish), TimeSide.Start);
        if (lag.Value == 0)
        {
            return limit;
        }

        switch (lag.Unit)
        {
            case GanttLagUnit.CalendarDays:
                return Dates.AddElapsed(limit, -lag.Value);
            case GanttLagUnit.WorkingHours or GanttLagUnit.WorkingMinutes:
                return lagWork.At(lagWork.Ticks(limit) - Dates.TicksOf(lag), TimeSide.Start);
        }

        var side = SideOf(end, milestone);
        var anchor = lagWork.AtDays(lagWork.Days(limit) - lag.Value, TimeSide.Start);
        while (Advance(lagWork, anchor, lag, side) > limit)
        {
            anchor = lagWork.AddTime(anchor, -TimeSpan.TicksPerMinute, TimeSide.Start);
        }

        var next = lagWork.AddTime(anchor, TimeSpan.TicksPerMinute, TimeSide.Start);
        return Advance(lagWork, next, lag, side) <= limit ? next : anchor;
    }

    public static bool IsFromFinish(GanttDependencyType type) => type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish;

    public static GanttTaskEnd Target(GanttDependencyType type, bool successorMilestone) =>
        successorMilestone || (type is GanttDependencyType.FinishToStart or GanttDependencyType.StartToStart) ? GanttTaskEnd.Start : GanttTaskEnd.Finish;

    public static TimeSide SideOf(GanttTaskEnd end, bool milestone) => milestone ? TimeSide.Point : end == GanttTaskEnd.Start ? TimeSide.Start : TimeSide.Finish;

    public static DateTime Advance(WorkCalendar work, DateTime anchor, GanttLag lag, TimeSide side) => lag.Unit switch
    {
        GanttLagUnit.CalendarDays => work.AddElapsed(anchor, lag.Value, side),
        GanttLagUnit.WorkingHours or GanttLagUnit.WorkingMinutes => work.AddTime(anchor, Dates.TicksOf(lag), side),
        _ => work.AddDays(anchor, lag.Value, side)
    };

    public static (DateTime Start, DateTime Finish) MoveTo(WorkCalendar work, GanttTask task, DateTime start)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return (start, start);
        }

        var duration = work.Days(task.Start, task.Finish);
        return duration > 0
            ? (start, FinishFrom(work, start, duration))
            : (start, Dates.Add(start, task.Finish - task.Start));
    }

    public static DateTime FinishFrom(WorkCalendar work, DateTime start, double duration)
    {
        var finish = work.AddDays(start, duration, TimeSide.Finish);
        return finish < start ? start : finish;
    }

    public static DateTime? EarliestStart(WorkCalendar work, GanttTask task, DateTime? startBound, DateTime? finishBound)
    {
        if ((finishBound is not { } bound) || (task.Kind == GanttTaskKind.Milestone))
        {
            return Max(startBound, finishBound);
        }

        return Max(startBound, StartFor(work, task, bound, true));
    }

    public static DateTime StartFor(WorkCalendar work, GanttTask task, DateTime finish, bool reach)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return finish;
        }

        var duration = work.Days(task.Start, task.Finish);
        return duration > 0 ? StartFrom(work, finish, duration, reach) : Dates.Add(finish, task.Start - task.Finish);
    }

    public static DateTime StartFrom(WorkCalendar work, DateTime finish, double duration, bool reach)
    {
        var start = work.AddDays(finish, -duration, TimeSide.Start);
        if (start > finish)
        {
            return finish;
        }

        var order = work.Compare(FinishFrom(work, start, duration), finish);
        if (order == 0)
        {
            return start;
        }

        if (order > 0)
        {
            return reach ? start : work.AddTime(start, -TimeSpan.TicksPerMinute, TimeSide.Start);
        }

        var next = work.AddTime(start, TimeSpan.TicksPerMinute, TimeSide.Start);
        return reach || (work.Compare(FinishFrom(work, next, duration), finish) <= 0) ? next : start;
    }

    public static DateTime LatestStart(WorkCalendar work, GanttTask task, GanttDependencyType type, DateTime anchor)
    {
        if (IsFromFinish(type))
        {
            return StartFor(work, task, work.Snap(anchor, TimeSide.Finish), false);
        }

        var start = work.Snap(anchor, TimeSide.Start);
        return (task.Start == task.Finish) || (start > anchor) ? work.Snap(anchor, TimeSide.Finish) : start;
    }

    public static DateTime? Min(DateTime? x, DateTime? y)
    {
        if (x is not { } first)
        {
            return y;
        }

        if (y is not { } second)
        {
            return x;
        }

        return first < second ? first : second;
    }

    public static DateTime? Max(DateTime? x, DateTime? y)
    {
        if (x is not { } first)
        {
            return y;
        }

        if (y is not { } second)
        {
            return x;
        }

        return first > second ? first : second;
    }

    private static double Round(double days) => Math.Round(days, 9);
}
