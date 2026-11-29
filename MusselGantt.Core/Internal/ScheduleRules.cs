namespace MusselGantt.Internal;

internal static class ScheduleRules
{
    public static (GanttTaskEnd End, DateOnly Bound) Bound(WorkCalendar work, GanttDependency dependency, GanttTask predecessor, bool predecessorIsGroup, GanttTask successor)
    {
        var predecessorMilestone = (predecessor.Kind == GanttTaskKind.Milestone) && !predecessorIsGroup;
        var anchor = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish ? predecessor.Finish : predecessor.Start;
        var (offset, end) = successor.Kind == GanttTaskKind.Milestone
            ? (0, GanttTaskEnd.Start)
            : dependency.Type switch
            {
                GanttDependencyType.FinishToStart => (1, GanttTaskEnd.Start),
                GanttDependencyType.StartToStart => (predecessorMilestone ? 1 : 0, GanttTaskEnd.Start),
                GanttDependencyType.FinishToFinish => (0, GanttTaskEnd.Finish),
                _ => (predecessorMilestone ? 0 : -1, GanttTaskEnd.Finish)
            };
        var lag = dependency.Lag;
        var bound = lag.Unit == GanttLagUnit.CalendarDays
            ? work.Add(Dates.AddDays(anchor, lag.Value), offset)
            : work.Add(anchor, (long)lag.Value + offset);
        return (end, bound);
    }

    public static (DateOnly Start, DateOnly Finish) MoveTo(WorkCalendar work, GanttTask task, DateOnly start)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return (start, start);
        }

        var duration = work.Count(task.Start, task.Finish);
        return duration > 0
            ? (start, work.FinishOf(start, duration))
            : (start, Dates.AddDays(start, task.Finish.DayNumber - task.Start.DayNumber));
    }

    public static DateOnly? EarliestStart(WorkCalendar work, GanttTask task, DateOnly? startBound, DateOnly? finishBound)
    {
        if ((finishBound is not { } bound) || (task.Kind == GanttTaskKind.Milestone))
        {
            return Max(startBound, finishBound);
        }

        var duration = work.Count(task.Start, task.Finish);
        var fromFinish = duration > 0
            ? work.StartFor(bound, duration)
            : Dates.AddDays(bound, -(task.Finish.DayNumber - task.Start.DayNumber));
        return Max(startBound, fromFinish);
    }

    public static DateOnly? Max(DateOnly? x, DateOnly? y)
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

    public static int Progress(IEnumerable<(int Duration, int Progress)> leaves)
    {
        long weighted = 0;
        long total = 0;
        var any = false;
        var complete = true;
        foreach (var (duration, progress) in leaves)
        {
            any = true;
            weighted += (long)duration * progress;
            total += duration;
            complete &= progress == 100;
        }

        if (total > 0)
        {
            return (int)(weighted / total);
        }

        return any && complete ? 100 : 0;
    }
}
