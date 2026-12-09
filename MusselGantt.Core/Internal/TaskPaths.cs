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

        var links = new HashSet<GanttDependencyKey>();
        var before = Walk(snapshot, leaves, self, links, false);
        var after = Walk(snapshot, leaves, self, links, true);
        var tight = new HashSet<GanttDependencyKey>();
        var driving = Driving(snapshot, leaves, self, tight);
        var driven = Driven(snapshot, leaves, self, tight);
        return new GanttTaskPath
        {
            Predecessors = Tasks(snapshot, x => !self[x] && (before[2 * x] || before[(2 * x) + 1])),
            DrivingPredecessors = Tasks(snapshot, x => driving[x]),
            Successors = Tasks(snapshot, x => !self[x] && (after[2 * x] || after[(2 * x) + 1])),
            DrivenSuccessors = Tasks(snapshot, x => driven[x]),
            Dependencies = [.. snapshot.Dependencies.Where(x => links.Contains(x.Key))],
            DrivingDependencies = [.. snapshot.Dependencies.Where(x => links.Contains(x.Key) && tight.Contains(x.Key))]
        };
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

    private static bool[] Walk(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttDependencyKey> links, bool forward)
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
                var id = snapshot.Tasks[row].Id;
                foreach (var dependency in forward ? snapshot.SuccessorsOf(id) : snapshot.PredecessorsOf(id))
                {
                    var other = snapshot.RowOf(forward ? dependency.SuccessorId : dependency.PredecessorId);
                    if (other < 0)
                    {
                        continue;
                    }

                    if (!self[row] || !self[other])
                    {
                        links.Add(dependency.Key);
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

    private static IEnumerable<int> Children(GanttSnapshot snapshot, int row)
    {
        var end = row + snapshot.SizeAt(row);
        for (var child = row + 1; child < end; child += snapshot.SizeAt(child))
        {
            yield return child;
        }
    }

    private static IEnumerable<int> Leaves(GanttSnapshot snapshot, int row)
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

    private static bool[] Driving(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttDependencyKey> tight)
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
            for (var node = leaf; node >= 0; node = snapshot.ParentAt(node))
            {
                foreach (var dependency in snapshot.PredecessorsOf(snapshot.Tasks[node].Id))
                {
                    var predecessor = snapshot.RowOf(dependency.PredecessorId);
                    if ((predecessor < 0) || !Tight(snapshot, dependency, predecessor, leaf))
                    {
                        continue;
                    }

                    tight.Add(dependency.Key);
                    Mark(marked, self, predecessor);
                    foreach (var anchor in Leaves(snapshot, predecessor).Where(x => Anchors(snapshot, predecessor, x, dependency.Type)))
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
        }

        return marked;
    }

    private static bool[] Driven(GanttSnapshot snapshot, List<int> leaves, bool[] self, HashSet<GanttDependencyKey> tight)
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
                foreach (var dependency in snapshot.SuccessorsOf(snapshot.Tasks[node].Id))
                {
                    var successor = snapshot.RowOf(dependency.SuccessorId);
                    if ((successor < 0) || ((node != leaf) && !Anchors(snapshot, node, leaf, dependency.Type)))
                    {
                        continue;
                    }

                    foreach (var follower in Leaves(snapshot, successor))
                    {
                        if (!Movable(snapshot, follower) || !Tight(snapshot, dependency, node, follower))
                        {
                            continue;
                        }

                        tight.Add(dependency.Key);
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

    private static bool Tight(GanttSnapshot snapshot, GanttDependency dependency, int predecessor, int leaf)
    {
        var task = snapshot.Tasks[leaf];
        try
        {
            var work = snapshot.WorkAt(leaf);
            var (end, bound) = ScheduleRules.Bound(snapshot.LagWorkOf(task), work, dependency, snapshot.Tasks[predecessor], task);
            return work.Compare(end == GanttTaskEnd.Start ? task.Start : task.Finish, bound) == 0;
        }
        catch (GanttException)
        {
            return false;
        }
    }
}
