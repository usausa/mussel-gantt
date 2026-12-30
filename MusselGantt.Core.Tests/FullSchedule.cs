namespace MusselGantt;

using MusselGantt.Internal;

internal sealed class FullSchedule
{
    private readonly GanttSnapshot source;

    private readonly bool backward;

    private readonly Dictionary<string, GanttTask> tasks;

    private readonly Dictionary<string, GanttTask?> expected = new(StringComparer.Ordinal);

    private readonly HashSet<string> placed = new(StringComparer.Ordinal);

    private FullSchedule(GanttSnapshot source)
    {
        this.source = source;
        backward = source.SchedulingDirection == GanttSchedulingDirection.Backward;
        tasks = source.Tasks.ToDictionary(static x => x.Id, StringComparer.Ordinal);
    }

    public static ImmutableArray<GanttTask> Of(GanttSnapshot source)
    {
        var schedule = new FullSchedule(source);
        string[] leaves = [.. source.Tasks.Where(x => !source.HasChildren(x.Id)).Select(static x => x.Id)];
        foreach (var id in leaves.Where(x => !schedule.IsFollowing(x)))
        {
            schedule.Lead(id);
        }

        foreach (var id in leaves.Where(schedule.IsFollowing))
        {
            schedule.Follow(id);
        }

        return [.. source.Tasks.Select(x => source.HasChildren(x.Id) ? schedule.Group(x.Id, true) : schedule.tasks[x.Id])];
    }

    private static DateTime? Earlier(DateTime? x, DateTime? y) => (x is null) || (y < x) ? y : x;

    private bool IsFollowing(string id) =>
        source.Find(id) is { Progress: 0 } task &&
        (task.Mode == (backward ? GanttTaskMode.AsSoonAsPossible : GanttTaskMode.AsLateAsPossible)) &&
        (task.Constraint?.Type is not (GanttConstraintType.MustStartOn or GanttConstraintType.MustFinishOn));

    private string[] LeavesOf(string id) => source.HasChildren(id) ? [.. source.GetDescendants(id).Where(x => !source.HasChildren(x.Id)).Select(static x => x.Id)] : [id];

    private string[] Line(string id) => [id, .. source.GetAncestors(id).Select(static x => x.Id)];

    private void Lead(string id)
    {
        if (!placed.Add(id))
        {
            return;
        }

        foreach (var other in Line(id).SelectMany(x => backward ? source.GetSuccessors(x).Select(static y => y.SuccessorId) : source.GetPredecessors(x).Select(static y => y.PredecessorId)).SelectMany(LeavesOf))
        {
            if (!IsFollowing(other))
            {
                Lead(other);
            }
        }

        var task = tasks[id];
        if ((task.Mode != GanttTaskMode.Manual) && (task.Progress == 0))
        {
            tasks[id] = (backward ? Latest(task, true, task.Start) : Earliest(task, true, task.Start))!;
        }
    }

    private void Follow(string id)
    {
        if (!placed.Add(id))
        {
            return;
        }

        foreach (var other in Line(id).SelectMany(x => backward ? source.GetPredecessors(x).Select(static y => y.PredecessorId) : source.GetSuccessors(x).Select(static y => y.SuccessorId)).SelectMany(LeavesOf))
        {
            if (IsFollowing(other))
            {
                Follow(other);
            }
        }

        var task = tasks[id];
        var work = source.WorkOf(task);
        var moved = (backward ? Earliest(task, false, task.Start) : Latest(task, false, task.Start))!;
        tasks[id] = (Expected(id) is { } limit) && (backward ? work.Compare(moved.Start, limit.Start) > 0 : work.Compare(moved.Start, limit.Start) < 0) ? limit : moved;
    }

    private GanttTask? Expected(string id)
    {
        if (!expected.TryGetValue(id, out var result))
        {
            var task = tasks[id];
            result = backward ? Latest(task, true, null) : Earliest(task, true, null);
            expected[id] = result;
        }

        return result;
    }

    private GanttTask? Seen(string id, bool leading)
    {
        if (!leading || !IsFollowing(id))
        {
            if (leading)
            {
                Lead(id);
            }

            return tasks[id];
        }

        return Expected(id);
    }

    private GanttTask Moved(GanttTask task, DateTime target)
    {
        var (start, finish) = ScheduleRules.MoveTo(source.WorkOf(task), task, target);
        return task with { Start = start, Finish = finish };
    }

    private GanttTask Group(string id, bool progress)
    {
        GanttTask[] leaves = [.. LeavesOf(id).Select(x => tasks[x])];
        return tasks[id] with { Start = leaves.Min(static x => x.Start), Finish = leaves.Max(static x => x.Finish), Progress = progress ? ProgressOf(leaves) : 0 };
    }

    private int ProgressOf(GanttTask[] leaves)
    {
        long[] minutes = [.. leaves.Select(x => x.Kind == GanttTaskKind.Milestone ? 0 : source.WorkOf(x).WorkingTime(x.Start, x.Finish).Ticks / TimeSpan.TicksPerMinute)];
        return minutes.Sum() > 0
            ? (int)(leaves.Zip(minutes, static (x, y) => x.Progress * y).Sum() / minutes.Sum())
            : Array.TrueForAll(leaves, static x => x.Progress == 100) ? 100 : 0;
    }

    private DateTime? Anchor(GanttDependency dependency, bool leading)
    {
        GanttTask?[] leaves = [.. LeavesOf(dependency.PredecessorId).Select(x => Seen(x, leading))];
        return dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish
            ? leaves.Max(static x => x?.Finish)
            : Array.TrueForAll(leaves, static x => x is not null) ? leaves.Min(static x => x!.Start) : null;
    }

    private GanttLag LagOf(GanttDependency dependency, GanttTask? predecessor)
    {
        predecessor ??= source.HasChildren(dependency.PredecessorId) ? Group(dependency.PredecessorId, false) : tasks[dependency.PredecessorId];
        return source.CalendarIndex.LagOf(dependency.Lag, source.WorkOf(predecessor), predecessor);
    }

    private (GanttTaskEnd End, DateTime Bound) Bound(GanttDependency dependency, GanttLag lag, DateTime anchor, GanttTask successor) =>
        ScheduleRules.Bound(source.CalendarIndex.Of(successor.CalendarId), source.WorkOf(successor), dependency.Type, lag, anchor, successor);

    private GanttTask? Earliest(GanttTask task, bool leading, DateTime? none)
    {
        var work = source.WorkOf(task);
        if (ConstraintRules.FixedStart(work, task) is { } fixedStart)
        {
            return (none is not null) && (fixedStart == task.Start) ? task : Moved(task, fixedStart);
        }

        var (startBound, finishBound) = ConstraintRules.Lower(work, task);
        foreach (var dependency in Line(task.Id).SelectMany(x => source.GetPredecessors(x)))
        {
            if (Anchor(dependency, leading) is { } anchor)
            {
                var (end, bound) = Bound(dependency, LagOf(dependency, null), anchor, task);
                startBound = end == GanttTaskEnd.Start ? ScheduleRules.Max(startBound, bound) : startBound;
                finishBound = end == GanttTaskEnd.Finish ? ScheduleRules.Max(finishBound, bound) : finishBound;
            }
        }

        var earliest = ScheduleRules.EarliestStart(work, task, startBound, finishBound);
        var target = (earliest is { } start) && ((none is null) || (task.Mode == GanttTaskMode.AsSoonAsPossible) || (work.Compare(start, task.Start) > 0)) ? start : none;
        if (target is not { } value)
        {
            return null;
        }

        value = (ConstraintRules.LatestStart(work, task) is { } latest) && (work.Compare(value, latest) > 0) ? latest : value;
        return (none is not null) && (value == task.Start) ? task : Moved(task, value);
    }

    private GanttTask? Latest(GanttTask task, bool leading, DateTime? none)
    {
        var work = source.WorkOf(task);
        if (ConstraintRules.FixedStart(work, task) is { } fixedStart)
        {
            return (none is not null) && (fixedStart == task.Start) ? task : Moved(task, fixedStart);
        }

        var successors = Line(task.Id)
            .SelectMany(x => source.GetSuccessors(x).Where(y => (x == task.Id) || (y.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish) || (!backward && !leading)))
            .SelectMany(x => LeavesOf(x.SuccessorId).Select(y => (Dependency: x, Successor: Seen(y, leading))))
            .Where(static x => x.Successor is not null)
            .Select(static x => (x.Dependency, Successor: x.Successor!))
            .Where(x => (x.Dependency.PredecessorId == task.Id) || (x.Dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish) || !LeavesOf(x.Dependency.PredecessorId).Any(y => !IsFollowing(y) && Fits(tasks[y], [x])))
            .ToArray();
        var latest = successors.Length == 0 ? null : LastStart(work, task, successors);
        latest = Earlier(latest, ConstraintRules.LatestStart(work, task));
        var target = (latest is { } start) && ((none is null) || (task.Mode == GanttTaskMode.AsLateAsPossible) || !Fits(task, successors) || (work.Compare(start, task.Start) < 0)) ? start : none;
        var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
        if (target is not { } value)
        {
            return null;
        }

        value = (ScheduleRules.EarliestStart(work, task, lowerStart, lowerFinish) is { } earliest) && (work.Compare(value, earliest) < 0) ? earliest : value;
        return (none is not null) && (value == task.Start) && Fits(task, successors) ? task : Moved(task, value);
    }

    private DateTime? LastStart(WorkCalendar work, GanttTask task, (GanttDependency Dependency, GanttTask Successor)[] successors)
    {
        if ((work.Days(task.Start, task.Finish) == 0) && (task.Start != task.Finish))
        {
            return successors.Min(x => ScheduleRules.LatestStart(work, task, x.Dependency.Type, LastAnchor(x.Dependency, x.Successor)));
        }

        var low = work.Ticks(new DateTime(2025, 1, 1)) / TimeSpan.TicksPerMinute;
        var high = work.Ticks(new DateTime(2029, 1, 1)) / TimeSpan.TicksPerMinute;
        DateTime? found = null;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            TimeSide[] sides = task.Start == task.Finish ? [TimeSide.Finish] : [TimeSide.Start, TimeSide.Finish];
            DateTime[] starts = [.. sides.Select(x => work.At(middle * TimeSpan.TicksPerMinute, x)).Where(x => Fits(Moved(task, x), successors))];
            if (starts.Length > 0)
            {
                found = starts[0];
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return found;
    }

    private DateTime LastAnchor(GanttDependency dependency, GanttTask successor) => ScheduleRules.LatestAnchor(
        source.CalendarIndex.Of(successor.CalendarId),
        source.WorkOf(successor),
        dependency.Type,
        LagOf(dependency, null),
        successor.Kind == GanttTaskKind.Milestone,
        successor.Start,
        successor.Finish);

    private bool Fits(GanttTask task, (GanttDependency Dependency, GanttTask Successor)[] successors) =>
        Array.TrueForAll(successors, x =>
        {
            var own = x.Dependency.PredecessorId == task.Id;
            var anchor = x.Dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish ? task.Finish : task.Start;
            var (end, bound) = Bound(x.Dependency, LagOf(x.Dependency, own ? task : null), anchor, x.Successor);
            return source.WorkOf(x.Successor).Compare(end == GanttTaskEnd.Start ? x.Successor.Start : x.Successor.Finish, bound) >= 0;
        });
}

internal sealed class SchedulePaths
{
    private readonly Dictionary<string, List<string>> next = new(StringComparer.Ordinal);

    public SchedulePaths(GanttSnapshot snapshot, GanttDependencyKey? replacing, IReadOnlyCollection<string> detached)
    {
        foreach (var task in snapshot.Tasks)
        {
            if (!snapshot.GetChildren(task.Id).Any(x => !detached.Contains(x.Id)))
            {
                Add($"in {task.Id}", $"out {task.Id}");
            }

            if ((task.ParentId is { } parentId) && !detached.Contains(task.Id))
            {
                Add($"in {parentId}", $"in {task.Id}");
                Add($"out {task.Id}", $"out {parentId}");
            }
        }

        foreach (var dependency in snapshot.Dependencies.Where(x => x.Key != replacing))
        {
            Add($"out {dependency.PredecessorId}", $"in {dependency.SuccessorId}");
        }
    }

    public bool Reaches(string from, string to)
    {
        HashSet<string> seen = [from];
        var open = new Stack<string>(seen);
        while (open.TryPop(out var node))
        {
            foreach (var other in next.GetValueOrDefault(node) ?? [])
            {
                if (seen.Add(other))
                {
                    open.Push(other);
                }
            }
        }

        return seen.Contains(to);
    }

    private void Add(string from, string to)
    {
        if (!next.TryGetValue(from, out var list))
        {
            list = [];
            next[from] = list;
        }

        list.Add(to);
    }
}
