namespace MusselGantt.Internal;

internal sealed class TaskBounds(TaskTable tasks, CalendarIndex calendars, Func<int, WorkCalendar> workAt, bool backward)
{
    private Dictionary<int, (DateTime Start, DateTime Finish)?> ExpectedDates => field ??= [];

    private Dictionary<int, (DateTime? Start, DateTime? Finish)> Spans => field ??= [];

    private Dictionary<GanttLink, DateTime?> Anchors => field ??= [];

    public bool IsFollowing(int slot) =>
        tasks[slot] is { IsGroup: false } node && ConstraintRules.IsFollowing(node.Task, backward ? GanttTaskMode.AsSoonAsPossible : GanttTaskMode.AsLateAsPossible);

    public bool HasFollowing(int slot) => tasks[slot].Totals.Following(backward) > 0;

    public (DateTime? Start, DateTime? Finish) Lower(int slot)
    {
        var task = tasks[slot].Task;
        var work = workAt(slot);
        var lagWork = calendars.Of(task.CalendarId);
        DateTime? start = null;
        DateTime? finish = null;
        for (var current = slot; current != TaskTable.Root; current = tasks[current].Parent)
        {
            foreach (var link in tasks[current].Incoming.Items)
            {
                if (AnchorOf(link) is not { } anchor)
                {
                    continue;
                }

                var (end, bound) = ScheduleRules.Bound(lagWork, work, link.Dependency.Type, LagOf(link), anchor, task);
                if (end == GanttTaskEnd.Start)
                {
                    start = ScheduleRules.Max(start, bound);
                }
                else
                {
                    finish = ScheduleRules.Max(finish, bound);
                }
            }
        }

        return (start, finish);
    }

    public (DateTime? Start, bool IsPassed) Upper(int slot)
    {
        var task = tasks[slot].Task;
        var work = workAt(slot);
        DateTime? start = null;
        var passed = false;
        for (var current = slot; current != TaskTable.Root; current = tasks[current].Parent)
        {
            foreach (var link in tasks[current].Outgoing.Items)
            {
                var type = link.Dependency.Type;
                if (!IsHeldBy(link, slot) || (LatestAnchorOf(link) is not { } anchor) || IsStartedByOther(link, slot, anchor))
                {
                    continue;
                }

                start = ScheduleRules.Min(start, ScheduleRules.LatestStart(work, task, type, anchor));
                passed |= (ScheduleRules.IsFromFinish(type) ? task.Finish : task.Start) > anchor;
            }
        }

        return (start, passed);
    }

    public DateTime? AnchorOf(GanttLink link)
    {
        var node = tasks[link.From];
        var fromFinish = ScheduleRules.IsFromFinish(link.Dependency.Type);
        if (backward || !HasFollowing(link.From))
        {
            return fromFinish ? node.Task.Finish : node.Task.Start;
        }

        var (start, finish) = node.IsGroup ? SpanOf(link.From) : (Expected(link.From)?.Start, Expected(link.From)?.Finish);
        return fromFinish ? finish : start;
    }

    public DateTime? LatestAnchorOf(GanttLink link)
    {
        if (Anchors.TryGetValue(link, out var known))
        {
            return known;
        }

        DateTime? result = null;
        var lag = LagOf(link);
        foreach (var leaf in tasks.Leaves(link.To))
        {
            var task = tasks[leaf].Task;
            if (DatesOf(leaf) is var (start, finish))
            {
                result = ScheduleRules.Min(result, ScheduleRules.LatestAnchor(calendars.Of(task.CalendarId), workAt(leaf), link.Dependency.Type, lag, task.Kind == GanttTaskKind.Milestone, start, finish));
            }
        }

        Anchors[link] = result;
        return result;
    }

    private (DateTime Start, DateTime Finish)? DatesOf(int leaf) =>
        backward && IsFollowing(leaf) ? Expected(leaf) : (tasks[leaf].Task.Start, tasks[leaf].Task.Finish);

    public (DateTime Start, DateTime Finish)? Expected(int slot)
    {
        if (ExpectedDates.TryGetValue(slot, out var known))
        {
            return known;
        }

        var open = new Stack<int>([slot]);
        while (open.TryPeek(out var current))
        {
            var count = open.Count;
            if (!ExpectedDates.ContainsKey(current))
            {
                foreach (var other in Sources(current))
                {
                    if (!ExpectedDates.ContainsKey(other))
                    {
                        open.Push(other);
                    }
                }
            }

            if (open.Count == count)
            {
                open.Pop();
                ExpectedDates.TryAdd(current, Expect(current));
            }
        }

        return ExpectedDates[slot];
    }

    private bool IsHeldBy(GanttLink link, int slot) => (link.From == slot) || ScheduleRules.IsFromFinish(link.Dependency.Type) || (!backward && IsFollowing(slot));

    private bool IsStartedByOther(GanttLink link, int slot, DateTime anchor) =>
        (link.From != slot) && !ScheduleRules.IsFromFinish(link.Dependency.Type) && tasks.Leaves(link.From).Any(x => !IsFollowing(x) && (tasks[x].Task.Start <= anchor));

    private GanttLag LagOf(GanttLink link) => calendars.LagOf(link.Dependency.Lag, workAt(link.From), tasks[link.From].Task);

    private IEnumerable<int> Sources(int slot)
    {
        for (var current = slot; current != TaskTable.Root; current = tasks[current].Parent)
        {
            var links = backward ? tasks[current].Outgoing : tasks[current].Incoming;
            for (var i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (backward ? Anchors.ContainsKey(link) || !IsHeldBy(link, slot) : Spans.ContainsKey(link.From))
                {
                    continue;
                }

                foreach (var leaf in FollowingLeaves(backward ? link.To : link.From))
                {
                    yield return leaf;
                }
            }
        }
    }

    private (DateTime Start, DateTime Finish)? Expect(int slot)
    {
        var task = tasks[slot].Task;
        var work = workAt(slot);
        var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
        var latest = ConstraintRules.LatestStart(work, task);
        DateTime start;
        if (backward)
        {
            if (ScheduleRules.Min(Upper(slot).Start, latest) is not { } upper)
            {
                return null;
            }

            start = upper;
            if ((ScheduleRules.EarliestStart(work, task, lowerStart, lowerFinish) is { } earliest) && (work.Compare(start, earliest) < 0))
            {
                start = earliest;
            }
        }
        else
        {
            var (linkStart, linkFinish) = Lower(slot);
            if (ScheduleRules.EarliestStart(work, task, ScheduleRules.Max(linkStart, lowerStart), ScheduleRules.Max(linkFinish, lowerFinish)) is not { } earliest)
            {
                return null;
            }

            start = (latest is { } limit) && (work.Compare(earliest, limit) > 0) ? limit : earliest;
        }

        return ScheduleRules.MoveTo(work, task, start);
    }

    private (DateTime? Start, DateTime? Finish) SpanOf(int group)
    {
        if (Spans.TryGetValue(group, out var known))
        {
            return known;
        }

        DateTime? start = DateTime.MaxValue;
        DateTime? finish = null;
        foreach (var leaf in tasks.Leaves(group))
        {
            if (!IsFollowing(leaf))
            {
                start = start is null ? null : ScheduleRules.Min(start, tasks[leaf].Task.Start);
                finish = ScheduleRules.Max(finish, tasks[leaf].Task.Finish);
            }
            else if (Expected(leaf) is var (leafStart, leafFinish))
            {
                start = start is null ? null : ScheduleRules.Min(start, leafStart);
                finish = ScheduleRules.Max(finish, leafFinish);
            }
            else
            {
                start = null;
            }
        }

        Spans[group] = (start, finish);
        return (start, finish);
    }

    private IEnumerable<int> FollowingLeaves(int slot)
    {
        var open = new Stack<int>([slot]);
        while (open.TryPop(out var current))
        {
            if (!HasFollowing(current))
            {
                continue;
            }

            if (!tasks[current].IsGroup)
            {
                yield return current;
                continue;
            }

            for (var i = 0; i < tasks[current].Children.Count; i++)
            {
                open.Push(tasks[current].Children[i]);
            }
        }
    }
}
