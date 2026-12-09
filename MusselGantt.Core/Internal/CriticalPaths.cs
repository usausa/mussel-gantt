namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class CriticalPaths
{
    private const double Tolerance = 1e-9;

    public static GanttCriticalPath Find(GanttSnapshot snapshot, int slackLimit, bool multiple)
    {
        if (snapshot.Finish is not { } finish)
        {
            return GanttCriticalPath.Empty;
        }

        var slack = new double?[snapshot.Tasks.Length];
        var latest = new Dictionary<GanttDependencyKey, DateTime?>();
        foreach (var row in Leaves(snapshot))
        {
            var task = snapshot.Tasks[row];
            var work = snapshot.WorkAt(row);
            double? value = multiple ? null : work.Days(task.Finish, finish);
            for (var node = row; node >= 0; node = snapshot.ParentAt(node))
            {
                var owner = snapshot.Tasks[node];
                foreach (var dependency in snapshot.SuccessorsOf(owner.Id))
                {
                    var starts = dependency.Type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish;
                    if ((node != row) && starts && (task.Start != owner.Start))
                    {
                        continue;
                    }

                    if (Latest(snapshot, dependency, slack, latest) is { } anchor)
                    {
                        var limit = work.Days(starts ? task.Start : task.Finish, anchor);
                        value = value is { } current ? Math.Min(current, limit) : limit;
                    }
                }
            }

            var days = value ?? 0;
            if (LatestFinish(snapshot, work, row) is { } latestFinish)
            {
                days = Math.Min(days, work.Days(task.Finish, latestFinish));
            }

            slack[row] = Math.Round(days, 9);
        }

        return Result(snapshot, slack, slackLimit);
    }

    private static DateTime? LatestFinish(GanttSnapshot snapshot, WorkCalendar work, int row)
    {
        DateTime? latest;
        try
        {
            latest = ConstraintRules.LatestFinish(work, snapshot.Tasks[row]);
        }
        catch (GanttException)
        {
            latest = null;
        }

        for (var node = row; node >= 0; node = snapshot.ParentAt(node))
        {
            if (snapshot.Tasks[node].Deadline is { } deadline)
            {
                latest = (latest is { } current) && (current <= deadline) ? current : deadline;
            }
        }

        return latest;
    }

    private static GanttCriticalPath Result(GanttSnapshot snapshot, double?[] slack, int slackLimit)
    {
        var count = snapshot.Tasks.Length;
        var shown = new double?[count];
        var late = new DateTime?[count];
        var critical = new bool[count];
        var project = snapshot.Work;
        for (var row = count - 1; row >= 0; row--)
        {
            var task = snapshot.Tasks[row];
            var outer = shown[row];
            if ((snapshot.SizeAt(row) == 1) && (task.Progress < 100))
            {
                var days = slack[row] ?? 0;
                var work = snapshot.WorkAt(row);
                var finish = Shift(work, task, days);
                shown[row] = days;
                late[row] = finish;
                critical[row] = days <= slackLimit + Tolerance;
                outer = ReferenceEquals(work, project) || (finish is not { } time) ? days : Math.Round(project.Days(task.Finish, time), 9);
            }

            var parent = snapshot.ParentAt(row);
            if (parent < 0)
            {
                continue;
            }

            if (outer is { } value)
            {
                shown[parent] = shown[parent] is { } current ? Math.Min(current, value) : value;
            }

            critical[parent] |= critical[row];
        }

        var tasks = ImmutableArray.CreateBuilder<GanttTask>();
        for (var row = 0; row < count; row++)
        {
            if (critical[row])
            {
                tasks.Add(snapshot.Tasks[row]);
            }
        }

        var dependencies = ImmutableArray.CreateBuilder<GanttDependency>();
        foreach (var dependency in snapshot.Dependencies)
        {
            var predecessor = snapshot.RowOf(dependency.PredecessorId);
            var successor = snapshot.RowOf(dependency.SuccessorId);
            if ((predecessor >= 0) && (successor >= 0) && critical[predecessor] && critical[successor] && Tight(snapshot, dependency, predecessor, successor, critical))
            {
                dependencies.Add(dependency);
            }
        }

        return new GanttCriticalPath
        {
            Tasks = tasks.ToImmutable(),
            Dependencies = dependencies.ToImmutable(),
            Snapshot = snapshot,
            Slack = [.. shown],
            LateFinish = [.. late]
        };
    }

    private static List<int> Leaves(GanttSnapshot snapshot)
    {
        var count = snapshot.Tasks.Length;
        var next = new List<int>?[2 * count];
        var degree = new int[2 * count];
        for (var row = 0; row < count; row++)
        {
            var parent = snapshot.ParentAt(row);
            if (parent >= 0)
            {
                Edge(next, degree, Out(snapshot, row), count + parent);
            }

            var end = row + snapshot.SizeAt(row);
            for (var child = row + 1; child < end; child += snapshot.SizeAt(child))
            {
                Edge(next, degree, row, child);
            }
        }

        foreach (var dependency in snapshot.Dependencies)
        {
            var predecessor = snapshot.RowOf(dependency.PredecessorId);
            var successor = snapshot.RowOf(dependency.SuccessorId);
            if ((predecessor >= 0) && (successor >= 0))
            {
                Edge(next, degree, Out(snapshot, predecessor), successor);
            }
        }

        var ready = new Queue<int>();
        for (var node = 0; node < 2 * count; node++)
        {
            if (((node < count) || (snapshot.SizeAt(node - count) > 1)) && (degree[node] == 0))
            {
                ready.Enqueue(node);
            }
        }

        var leaves = new List<int>(count);
        while (ready.TryDequeue(out var node))
        {
            if ((node < count) && (snapshot.SizeAt(node) == 1))
            {
                leaves.Add(node);
            }

            if (next[node] is not { } targets)
            {
                continue;
            }

            foreach (var target in targets)
            {
                if (--degree[target] == 0)
                {
                    ready.Enqueue(target);
                }
            }
        }

        leaves.Reverse();
        return leaves;
    }

    private static int Out(GanttSnapshot snapshot, int row) => snapshot.SizeAt(row) > 1 ? snapshot.Tasks.Length + row : row;

    private static void Edge(List<int>?[] next, int[] degree, int from, int to)
    {
        (next[from] ??= []).Add(to);
        degree[to]++;
    }

    private static DateTime? Latest(GanttSnapshot snapshot, GanttDependency dependency, double?[] slack, Dictionary<GanttDependencyKey, DateTime?> cache)
    {
        if (cache.TryGetValue(dependency.Key, out var cached))
        {
            return cached;
        }

        DateTime? result = null;
        var predecessor = snapshot.RowOf(dependency.PredecessorId);
        var successor = snapshot.RowOf(dependency.SuccessorId);
        if ((predecessor >= 0) && (successor >= 0))
        {
            var end = successor + snapshot.SizeAt(successor);
            for (var leaf = successor; leaf < end; leaf++)
            {
                var task = snapshot.Tasks[leaf];
                if ((snapshot.SizeAt(leaf) == 1) && (slack[leaf] is { } days) && (LatestAnchor(snapshot.LagWorkOf(task), snapshot.WorkAt(leaf), dependency, task, days) is { } anchor))
                {
                    result = (result is { } current) && (current <= anchor) ? current : anchor;
                }
            }
        }

        cache[dependency.Key] = result;
        return result;
    }

    private static DateTime? LatestAnchor(WorkCalendar lagWork, WorkCalendar work, GanttDependency dependency, GanttTask successor, double days)
    {
        try
        {
            var milestone = successor.Kind == GanttTaskKind.Milestone;
            var end = ScheduleRules.Target(dependency.Type, milestone);
            var point = end == GanttTaskEnd.Start ? successor.Start : successor.Finish;
            var late = days == 0 ? point : work.AddDays(point, days, ScheduleRules.SideOf(end, milestone));
            var lag = dependency.Lag;
            return lag.Unit switch
            {
                GanttLagUnit.CalendarDays => lagWork.AddElapsed(lagWork.At(lagWork.Ticks(late), TimeSide.Start), -lag.Value, TimeSide.Point),
                GanttLagUnit.WorkingHours or GanttLagUnit.WorkingMinutes => lagWork.At(lagWork.Ticks(late) - Dates.TicksOf(lag), TimeSide.Start),
                _ => lagWork.AtDays(lagWork.Days(late) - lag.Value, TimeSide.Start)
            };
        }
        catch (GanttException)
        {
            return null;
        }
    }

    private static bool Tight(GanttSnapshot snapshot, GanttDependency dependency, int predecessor, int successor, bool[] critical)
    {
        var end = successor + snapshot.SizeAt(successor);
        for (var leaf = successor; leaf < end; leaf++)
        {
            if ((snapshot.SizeAt(leaf) == 1) && critical[leaf] && Reaches(snapshot, dependency, snapshot.Tasks[predecessor], leaf))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Reaches(GanttSnapshot snapshot, GanttDependency dependency, GanttTask predecessor, int leaf)
    {
        var successor = snapshot.Tasks[leaf];
        var work = snapshot.WorkAt(leaf);
        try
        {
            var (end, bound) = ScheduleRules.Bound(snapshot.LagWorkOf(successor), work, dependency, predecessor, successor);
            return work.Compare(end == GanttTaskEnd.Start ? successor.Start : successor.Finish, bound) <= 0;
        }
        catch (GanttException)
        {
            return false;
        }
    }

    private static DateTime? Shift(WorkCalendar work, GanttTask task, double days)
    {
        try
        {
            return days == 0 ? task.Finish : work.AddDays(task.Finish, days, ScheduleRules.SideOf(GanttTaskEnd.Finish, task.Kind == GanttTaskKind.Milestone));
        }
        catch (GanttException)
        {
            return null;
        }
    }
}
