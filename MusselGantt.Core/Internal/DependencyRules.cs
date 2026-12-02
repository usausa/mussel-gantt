namespace MusselGantt.Internal;

internal static class DependencyRules
{
    public static GanttReason? Check(GanttSnapshot snapshot, GanttDependency candidate, GanttDependencyKey? replacing, Func<string, string> number)
    {
        var predecessor = candidate.PredecessorId;
        var successor = candidate.SuccessorId;
        if (!snapshot.Contains(predecessor))
        {
            return Reason(GanttReasonKind.MissingTask, predecessor);
        }

        if (!snapshot.Contains(successor))
        {
            return Reason(GanttReasonKind.MissingTask, successor);
        }

        if (IsFamily(snapshot, predecessor, successor))
        {
            return Reason(GanttReasonKind.SelfOrFamily, number(successor));
        }

        if (Joined(snapshot, predecessor, successor, replacing))
        {
            return Reason(GanttReasonKind.Duplicate, number(successor));
        }

        if (snapshot.HasChildren(successor) && (candidate.Type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish))
        {
            return new GanttReason(GanttReasonKind.GroupSuccessor);
        }

        var graph = Graph(snapshot, replacing);
        return graph.Reaches(graph.Index[successor], graph.Out(graph.Index[predecessor])) ? new GanttReason(GanttReasonKind.Cycle) : null;
    }

    public static Dictionary<string, GanttReasonKind> Unconnectable(GanttSnapshot snapshot, string fixedId, bool fixedIsPredecessor, GanttDependencyKey? replacing)
    {
        var result = new Dictionary<string, GanttReasonKind>(StringComparer.Ordinal);
        if (!snapshot.Contains(fixedId))
        {
            return result;
        }

        result[fixedId] = GanttReasonKind.SelfOrFamily;
        foreach (var ancestor in snapshot.GetAncestors(fixedId))
        {
            result[ancestor.Id] = GanttReasonKind.SelfOrFamily;
        }

        foreach (var descendant in snapshot.GetDescendants(fixedId))
        {
            result[descendant.Id] = GanttReasonKind.SelfOrFamily;
        }

        foreach (var dependency in snapshot.PredecessorsOf(fixedId))
        {
            if (dependency.Key != replacing)
            {
                result.TryAdd(dependency.PredecessorId, GanttReasonKind.Duplicate);
            }
        }

        foreach (var dependency in snapshot.GetSuccessors(fixedId))
        {
            if (dependency.Key != replacing)
            {
                result.TryAdd(dependency.SuccessorId, GanttReasonKind.Duplicate);
            }
        }

        var graph = Graph(snapshot, replacing);
        var task = graph.Index[fixedId];
        var reached = fixedIsPredecessor ? Reaching(graph, [graph.Out(task)]) : Reachable(graph, [task]);
        for (var i = 0; i < graph.Ids.Length; i++)
        {
            var node = fixedIsPredecessor ? i : graph.Out(i);
            if (reached[node])
            {
                result.TryAdd(graph.Ids[i], GanttReasonKind.Cycle);
            }
        }

        return result;
    }

    private static bool IsFamily(GanttSnapshot snapshot, string first, string second) =>
        String.Equals(first, second, StringComparison.Ordinal) || IsAncestor(snapshot, first, second) || IsAncestor(snapshot, second, first);

    private static bool IsAncestor(GanttSnapshot snapshot, string ancestor, string id)
    {
        for (var current = snapshot.Find(id)?.ParentId; current is not null; current = snapshot.Find(current)?.ParentId)
        {
            if (String.Equals(current, ancestor, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Joined(GanttSnapshot snapshot, string first, string second, GanttDependencyKey? replacing)
    {
        var forward = new GanttDependencyKey(first, second);
        var backward = new GanttDependencyKey(second, first);
        return ((forward != replacing) && (snapshot.FindDependency(first, second) is not null)) ||
            ((backward != replacing) && (snapshot.FindDependency(second, first) is not null));
    }

    internal static ScheduleGraph Graph(GanttSnapshot snapshot, GanttDependencyKey? replacing, IReadOnlySet<string>? detached = null)
    {
        var tasks = new Dictionary<string, GanttTask>(snapshot.Tasks.Length, StringComparer.Ordinal);
        var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var task in snapshot.Tasks)
        {
            var loose = (detached is not null) && detached.Contains(task.Id);
            tasks[task.Id] = loose ? task with { ParentId = null } : task;
            if (!loose && (task.ParentId is { } parentId))
            {
                if (!children.TryGetValue(parentId, out var list))
                {
                    list = [];
                    children[parentId] = list;
                }

                list.Add(task.Id);
            }
        }

        return new ScheduleGraph(tasks, children, replacing is { } key ? snapshot.Dependencies.Where(x => x.Key != key) : snapshot.Dependencies);
    }

    internal static bool[] Reachable(ScheduleGraph graph, IEnumerable<int> starts)
    {
        var seen = new bool[graph.NodeCount];
        var stack = new Stack<int>();
        foreach (var start in starts)
        {
            if (!seen[start])
            {
                seen[start] = true;
                stack.Push(start);
            }
        }

        while (stack.Count > 0)
        {
            foreach (var next in graph.Next(stack.Pop()))
            {
                if (!seen[next])
                {
                    seen[next] = true;
                    stack.Push(next);
                }
            }
        }

        return seen;
    }

    internal static bool[] Reaching(ScheduleGraph graph, IEnumerable<int> targets)
    {
        var reverse = new List<int>?[graph.NodeCount];
        for (var node = 0; node < graph.NodeCount; node++)
        {
            foreach (var next in graph.Next(node))
            {
                (reverse[next] ??= []).Add(node);
            }
        }

        var seen = new bool[graph.NodeCount];
        var stack = new Stack<int>();
        foreach (var target in targets)
        {
            if (!seen[target])
            {
                seen[target] = true;
                stack.Push(target);
            }
        }

        while (stack.Count > 0)
        {
            var list = reverse[stack.Pop()];
            if (list is null)
            {
                continue;
            }

            foreach (var previous in list)
            {
                if (!seen[previous])
                {
                    seen[previous] = true;
                    stack.Push(previous);
                }
            }
        }

        return seen;
    }

    private static GanttReason Reason(GanttReasonKind kind, string argument) => new(kind) { Arguments = [argument] };
}
