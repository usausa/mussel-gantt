namespace MusselGantt.Internal;

internal static class ScheduleRules
{
    public static GanttScheduleStatus OnSchedule { get; } = new(GanttScheduleState.OnSchedule, 0, 0);

    public static GanttScheduleStatus Schedule(WorkCalendar work, DateOnly start, DateOnly finish, int duration, bool milestone, int progress, DateOnly asOf)
    {
        int expected;
        int ceiling;
        if (duration > 0)
        {
            var done = Math.Min(work.Count(start, asOf), duration);
            expected = (int)(100L * done / duration);
            ceiling = (int)(((100L * done) + duration - 1) / duration);
        }
        else
        {
            expected = finish <= asOf ? 100 : 0;
            ceiling = expected;
        }

        if ((progress >= expected) && (progress <= ceiling))
        {
            return new GanttScheduleStatus(GanttScheduleState.OnSchedule, expected, 0);
        }

        var point = milestone ? 100L * work.Count(start, start) : (long)duration * progress;
        var now = asOf >= start ? 100L * work.Count(start, asOf) : -100L * work.Count(asOf.AddDays(1), start.AddDays(-1));
        if (progress > ceiling)
        {
            return new GanttScheduleStatus(GanttScheduleState.Ahead, expected, Math.Max(0, point - now) / 100.0);
        }

        var reason = (finish <= asOf, progress) switch
        {
            (true, _) => GanttLateReason.Finish,
            (_, 0) => GanttLateReason.Start,
            _ => GanttLateReason.Progress
        };
        return new GanttScheduleStatus(GanttScheduleState.Late, expected, Math.Max(0, now - point) / 100.0, reason);
    }

    public static (GanttTaskEnd End, DateOnly Bound) Bound(WorkCalendar work, GanttDependency dependency, GanttTask predecessor, bool predecessorIsGroup, GanttTask successor)
    {
        var anchor = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish ? predecessor.Finish : predecessor.Start;
        var (offset, end) = Target(dependency, (predecessor.Kind == GanttTaskKind.Milestone) && !predecessorIsGroup, successor.Kind == GanttTaskKind.Milestone);
        return (end, BoundFrom(work, dependency.Lag, anchor, offset));
    }

    public static (int Offset, GanttTaskEnd End) Target(GanttDependency dependency, bool predecessorMilestone, bool successorMilestone) =>
        successorMilestone
            ? (0, GanttTaskEnd.Start)
            : dependency.Type switch
            {
                GanttDependencyType.FinishToStart => (1, GanttTaskEnd.Start),
                GanttDependencyType.StartToStart => (predecessorMilestone ? 1 : 0, GanttTaskEnd.Start),
                GanttDependencyType.FinishToFinish => (0, GanttTaskEnd.Finish),
                _ => (predecessorMilestone ? 0 : -1, GanttTaskEnd.Finish)
            };

    public static DateOnly BoundFrom(WorkCalendar work, GanttLag lag, DateOnly anchor, int offset) =>
        lag.Unit == GanttLagUnit.CalendarDays
            ? work.Add(Dates.AddDays(anchor, lag.Value), offset)
            : work.Add(anchor, (long)lag.Value + offset);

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

        return Max(startBound, StartFor(work, task, bound));
    }

    public static DateOnly StartFor(WorkCalendar work, GanttTask task, DateOnly finish)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return finish;
        }

        var duration = work.Count(task.Start, task.Finish);
        return duration > 0
            ? work.StartFor(finish, duration)
            : Dates.AddDays(finish, -(task.Finish.DayNumber - task.Start.DayNumber));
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
