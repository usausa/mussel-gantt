namespace MusselGantt.Internal;

internal sealed class BaselineUpdate
{
    private readonly GanttSnapshot current;

    private readonly GanttSnapshot previous;

    private readonly HashSet<string> selected = new(StringComparer.Ordinal);

    private readonly Dictionary<string, GanttTask> tasks = new(StringComparer.Ordinal);

    private BaselineUpdate(GanttSnapshot current, GanttSnapshot previous, IEnumerable<string> taskIds)
    {
        this.current = current;
        this.previous = previous;
        foreach (var id in taskIds)
        {
            if ((current.Find(id) is { } task) && selected.Add(id))
            {
                tasks[id] = task;
                foreach (var member in current.GetDescendants(id))
                {
                    selected.Add(member.Id);
                    tasks[member.Id] = member;
                }
            }
        }
    }

    public static GanttSnapshot Apply(GanttSnapshot current, GanttSnapshot? baseline, IEnumerable<string> taskIds)
    {
        var update = new BaselineUpdate(current, baseline ?? new GanttSnapshot(0, [], [], current.Resources, current.CalendarIndex, current.StatusDate, current.SchedulingDirection), taskIds);
        return update.selected.Count == 0 ? update.previous : update.Build();
    }

    private GanttSnapshot Build()
    {
        PlaceTasks();
        var source = new GanttSnapshot(0, [], [], [.. previous.Resources, .. current.Resources.Where(x => previous.FindResource(x.Id) is null)], CalendarsOf(), previous.StatusDate, previous.SchedulingDirection);
        var editor = new SnapshotEditor(source, null) { Patching = true };
        AddTasks(editor);
        AddDependencies(editor);
        editor.Complete();
        return editor.Build(current.Version);
    }

    private void PlaceTasks()
    {
        var moved = new HashSet<string>(selected, StringComparer.Ordinal);
        foreach (var task in previous.Tasks)
        {
            if (selected.Contains(task.Id))
            {
                continue;
            }

            if ((task.ParentId is not { } parentId) || (tasks.ContainsKey(parentId) && !selected.Contains(parentId)))
            {
                tasks[task.Id] = task;
            }
            else if (current.Contains(task.Id))
            {
                tasks[task.Id] = task;
                moved.Add(task.Id);
            }
        }

        foreach (var id in moved)
        {
            tasks[id] = tasks[id] with { ParentId = null };
        }

        foreach (var task in current.Tasks)
        {
            if (moved.Contains(task.Id) && (ParentOf(task) is { } parentId))
            {
                tasks[task.Id] = tasks[task.Id] with { ParentId = parentId };
            }
        }
    }

    private string? ParentOf(GanttTask task)
    {
        for (var parent = current.GetParent(task.Id); parent is not null; parent = current.GetParent(parent.Id))
        {
            if (tasks.TryGetValue(parent.Id, out var found) && (found.Kind != GanttTaskKind.Milestone) && !IsWithin(parent.Id, task.Id))
            {
                return parent.Id;
            }
        }

        return null;
    }

    private bool IsWithin(string id, string ancestor)
    {
        for (var next = id; next is not null; next = tasks[next].ParentId)
        {
            if (String.Equals(next, ancestor, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private CalendarIndex CalendarsOf()
    {
        GanttCalendar[] added =
        [
            .. current.Calendars
                .Where(x => previous.FindCalendar(x.Id) is null)
                .Select(x => CalendarRules.Flatten(x, x.BaseCalendarId is { } baseId ? current.FindCalendar(baseId) : null))
        ];
        return added.Length > 0 ? new CalendarIndex([.. previous.Calendars, .. added], previous.CalendarIndex.ProjectId, previous.CalendarIndex) : previous.CalendarIndex;
    }

    private void AddTasks(SnapshotEditor editor)
    {
        var places = new Dictionary<string, (int Row, int Order)>(tasks.Count, StringComparer.Ordinal);
        for (var row = 0; row < current.Tasks.Length; row++)
        {
            places[current.Tasks[row].Id] = (row, 0);
        }

        var above = -1;
        for (var row = 0; row < previous.Tasks.Length; row++)
        {
            var id = previous.Tasks[row].Id;
            if (!places.TryAdd(id, (above, row + 1)))
            {
                above = places[id].Row;
            }
        }

        var children = tasks.Values.OrderByDescending(x => places[x.Id]).ToLookup(static x => x.ParentId, StringComparer.Ordinal);
        var stack = new Stack<GanttTask>(children[null]);
        while (stack.TryPop(out var task))
        {
            editor.AddTask(task, null);
            foreach (var child in children[task.Id])
            {
                stack.Push(child);
            }
        }
    }

    private void AddDependencies(SnapshotEditor editor)
    {
        GanttDependency[] candidates =
        [
            .. previous.Dependencies.Where(x => !IsSelected(x) && CanTake(editor, x)),
            .. current.Dependencies.Where(x => IsSelected(x) && CanTake(editor, x))
        ];
        var guard = editor.CreateCycleGuard(candidates);
        foreach (var dependency in candidates)
        {
            if (guard.TryAccept(dependency))
            {
                editor.AddCheckedDependency(dependency);
            }
        }
    }

    private bool IsSelected(GanttDependency dependency) => selected.Contains(dependency.PredecessorId) || selected.Contains(dependency.SuccessorId);

    private bool CanTake(SnapshotEditor editor, GanttDependency dependency) =>
        tasks.ContainsKey(dependency.PredecessorId) && tasks.ContainsKey(dependency.SuccessorId) &&
        !IsWithin(dependency.PredecessorId, dependency.SuccessorId) && !IsWithin(dependency.SuccessorId, dependency.PredecessorId) &&
        !(SnapshotEditor.IsFinishBound(dependency.Type) && editor.IsGroup(dependency.SuccessorId));
}
