namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class TaskPaths
{
    public static GanttTaskPath Find(GanttSnapshot snapshot, int row)
    {
        var count = snapshot.Tasks.Length;
        var self = new bool[count];
        var size = snapshot.SizeAt(row);
        var leaves = new List<int>();
        for (var i = row; i < row + size; i++)
        {
            self[i] = true;
            if (snapshot.SizeAt(i) == 1)
            {
                leaves.Add(i);
            }
        }

        for (var ancestor = snapshot.ParentAt(row); ancestor >= 0; ancestor = snapshot.ParentAt(ancestor))
        {
            self[ancestor] = true;
        }

        var links = new HashSet<GanttLink>();
        var before = Walk(snapshot, leaves, self, links, false);
        var after = Walk(snapshot, leaves, self, links, true);
        var tight = new HashSet<GanttLink>();
        var driving = Driving(snapshot, leaves, self, tight);
        var driven = Driven(snapshot, leaves, self, tight);
        return new GanttTaskPath
        {
            Predecessors = Tasks(snapshot, x => !self[x] && (before[2 * x] || before[(2 * x) + 1])),
            DrivingPredecessors = Tasks(snapshot, x => driving[x]),
            Successors = Tasks(snapshot, x => !self[x] && (after[2 * x] || after[(2 * x) + 1])),
            DrivenSuccessors = Tasks(snapshot, x => driven[x]),
            Dependencies = [.. links.OrderBy(static x => x.Order).Select(static x => x.Dependency)],
            DrivingDependencies = [.. links.Where(tight.Contains).OrderBy(static x => x.Order).Select(static x => x.Dependency)]
        };
    }

    public static bool[] Following(GanttSnapshot snapshot, List<int> leaves, bool forward)
    {
        var reached = Walk(snapshot, leaves, new bool[snapshot.Tasks.Length], [], forward);
        return [.. Enumerable.Range(0, snapshot.Tasks.Length).Select(x => reached[(2 * x) + (forward ? 0 : 1)])];
    }

    public static IEnumerable<int> Leaves(GanttSnapshot snapshot, int row)
    {
        var end = row + snapshot.SizeAt(row);
        for (var i = row; i < end; i++)
        {
            if (snapshot.SizeAt(i) == 1)
            {
                yield return i;
            }
        }
    }

    public static IEnumerable<int> Children(GanttSnapshot snapshot, int row)
    {
        var end = row + snapshot.SizeAt(row);
        for (var child = row + 1; child < end; child += snapshot.SizeAt(child))
        {
            yield return child;
        }
    }

    public static List<(GanttLink Link, GanttTaskEnd End, DateTime Bound)> DrivingLinks(GanttSnapshot snapshot, int leaf)
    {
        var links = new List<(GanttLink Link, GanttTaskEnd End, DateTime Bound)>();
        for (var node = leaf; node >= 0; node = snapshot.ParentAt(node))
        {
            foreach (var link in snapshot.IncomingAt(node))
            {
                if (TightBound(snapshot, link, leaf) is { } tight)
                {
                    links.Add((link, tight.End, tight.Bound));
                }
            }
        }

        return links;
    }

    public static List<(GanttLink Link, GanttTaskEnd End, DateTime Bound)> HoldingLinks(GanttSnapshot snapshot, int leaf)
    {
        var links = new List<(GanttLink Link, GanttTaskEnd End, DateTime Bound)>();
        var task = snapshot.Tasks[leaf];
        var starting = (snapshot.SchedulingDirection == GanttSchedulingDirection.Forward) && (task.Mode == GanttTaskMode.AsLateAsPossible);
        for (var node = leaf; node >= 0; node = snapshot.ParentAt(node))
        {
            foreach (var link in snapshot.OutgoingAt(node))
            {
                var fromFinish = ScheduleRules.IsFromFinish(link.Dependency.Type);
                if (((node == leaf) || fromFinish || starting) && Leaves(snapshot, snapshot.RowOf(link.To)).Any(x => IsHolding(snapshot, link, leaf, x)))
                {
                    links.Add((link, fromFinish ? GanttTaskEnd.Finish : GanttTaskEnd.Start, fromFinish ? task.Finish : task.Start));
                }
            }
        }

        return links;
    }

    private static bool IsHolding(GanttSnapshot snapshot, GanttLink link, int leaf, int follower)
    {
        var task = snapshot.Tasks[follower];
        var work = snapshot.WorkAt(leaf);
        try
        {
            var anchor = ScheduleRules.LatestAnchor(snapshot.LagWorkOf(task), snapshot.WorkAt(follower), link.Dependency.Type, snapshot.Index.LagOf(link), task.Kind == GanttTaskKind.Milestone, task.Start, task.Finish);
            return work.Compare(snapshot.Tasks[leaf].Start, ScheduleRules.LatestStart(work, snapshot.Tasks[leaf], link.Dependency.Type, anchor)) == 0;
        }
        catch (GanttException)
        {
            return false;
        }
    }

    private static ImmutableArray<GanttTask> Tasks(GanttSnapshot snapshot, Func<int, bool> include)
    {
        var builder = ImmutableArray.CreateBuilder<GanttTask>();
        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            if (include(row))
            {
                builder.Add(snapshot.Tasks[row]);
            }
        }

        return builder.ToImmutable();
    }

    private static bool[] Walk(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttLink> links, bool forward)
    {
        var reached = new bool[2 * snapshot.Tasks.Length];
        var queue = new Queue<int>();
        foreach (var leaf in leaves)
        {
            Visit(reached, queue, (2 * leaf) + (forward ? 1 : 0));
        }

        while (queue.TryDequeue(out var node))
        {
            var row = node / 2;
            var exit = (node % 2) == 1;
            if (exit == forward)
            {
                foreach (var link in forward ? snapshot.OutgoingAt(row) : snapshot.IncomingAt(row))
                {
                    var other = snapshot.RowOf(forward ? link.To : link.From);
                    if (!self[row] || !self[other])
                    {
                        links.Add(link);
                    }

                    Visit(reached, queue, (2 * other) + (forward ? 0 : 1));
                }

                var parent = snapshot.ParentAt(row);
                if (parent >= 0)
                {
                    Visit(reached, queue, (2 * parent) + (forward ? 1 : 0));
                }
            }
            else if (snapshot.SizeAt(row) == 1)
            {
                Visit(reached, queue, (2 * row) + (forward ? 1 : 0));
            }
            else
            {
                foreach (var child in Children(snapshot, row))
                {
                    Visit(reached, queue, (2 * child) + (forward ? 0 : 1));
                }
            }
        }

        return reached;
    }

    private static void Visit(bool[] reached, Queue<int> queue, int node)
    {
        if (!reached[node])
        {
            reached[node] = true;
            queue.Enqueue(node);
        }
    }

    private static bool[] Driving(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttLink> tight)
    {
        var marked = new bool[snapshot.Tasks.Length];
        var seen = new bool[snapshot.Tasks.Length];
        var queue = new Queue<int>();
        foreach (var leaf in leaves)
        {
            if (Movable(snapshot, leaf))
            {
                seen[leaf] = true;
                queue.Enqueue(leaf);
            }
        }

        while (queue.TryDequeue(out var leaf))
        {
            foreach (var (link, _, _) in DrivingLinks(snapshot, leaf))
            {
                var predecessor = snapshot.RowOf(link.From);
                tight.Add(link);
                Mark(marked, self, predecessor);
                foreach (var anchor in Leaves(snapshot, predecessor).Where(x => Anchors(snapshot, predecessor, x, link.Dependency.Type)))
                {
                    Mark(marked, self, anchor);
                    if (!seen[anchor] && Movable(snapshot, anchor))
                    {
                        seen[anchor] = true;
                        queue.Enqueue(anchor);
                    }
                }
            }
        }

        return marked;
    }

    private static bool[] Driven(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttLink> tight)
    {
        var marked = new bool[snapshot.Tasks.Length];
        var seen = new bool[snapshot.Tasks.Length];
        var queue = new Queue<int>();
        foreach (var leaf in leaves)
        {
            seen[leaf] = true;
            queue.Enqueue(leaf);
        }

        while (queue.TryDequeue(out var leaf))
        {
            for (var node = leaf; node >= 0; node = snapshot.ParentAt(node))
            {
                foreach (var link in snapshot.OutgoingAt(node))
                {
                    var successor = snapshot.RowOf(link.To);
                    if ((node != leaf) && !Anchors(snapshot, node, leaf, link.Dependency.Type))
                    {
                        continue;
                    }

                    foreach (var follower in Leaves(snapshot, successor))
                    {
                        if (!Movable(snapshot, follower) || (TightBound(snapshot, link, follower) is null))
                        {
                            continue;
                        }

                        tight.Add(link);
                        Mark(marked, self, follower);
                        Mark(marked, self, successor);
                        if (!seen[follower])
                        {
                            seen[follower] = true;
                            queue.Enqueue(follower);
                        }
                    }
                }
            }
        }

        return marked;
    }

    private static void Mark(bool[] marked, bool[] self, int row)
    {
        if (!self[row])
        {
            marked[row] = true;
        }
    }

    private static bool Movable(GanttSnapshot snapshot, int row)
    {
        var task = snapshot.Tasks[row];
        return (snapshot.SizeAt(row) == 1) && ConstraintRules.IsMoving(task);
    }

    private static bool Anchors(GanttSnapshot snapshot, int group, int leaf, GanttDependencyType type) =>
        type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish
            ? snapshot.Tasks[leaf].Finish == snapshot.Tasks[group].Finish
            : snapshot.Tasks[leaf].Start == snapshot.Tasks[group].Start;

    public static (GanttTaskEnd End, DateTime Bound)? TightBound(GanttSnapshot snapshot, GanttLink link, int leaf)
    {
        var task = snapshot.Tasks[leaf];
        try
        {
            var work = snapshot.WorkAt(leaf);
            var (end, bound) = ScheduleRules.Bound(snapshot.LagWorkOf(task), work, link.Dependency.Type, snapshot.Index.LagOf(link), snapshot.Index.Tasks[link.From].Task, task);
            return work.Compare(end == GanttTaskEnd.Start ? task.Start : task.Finish, bound) == 0 ? (end, bound) : null;
        }
        catch (GanttException)
        {
            return null;
        }
    }
}
