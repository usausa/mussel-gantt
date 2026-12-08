namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

internal sealed class SnapshotEditor
{
    private const GanttChangeParts PushParts =
        GanttChangeParts.Dates | GanttChangeParts.Progress | GanttChangeParts.Mode | GanttChangeParts.Kind | GanttChangeParts.Parent | GanttChangeParts.Constraint;

    private readonly Dictionary<string, GanttTask> tasks;

    private readonly Dictionary<string, List<string>> children = new(StringComparer.Ordinal);

    private readonly List<string> roots = [];

    private readonly List<GanttDependency> dependencies;

    private readonly Dictionary<GanttDependencyKey, GanttDependency> dependencyByKey;

    private readonly List<GanttResource> resources;

    private readonly Dictionary<string, GanttResource> resourceById;

    private readonly HashSet<string> pushFrom = new(StringComparer.Ordinal);

    private readonly HashSet<string> regroup = new(StringComparer.Ordinal);

    private readonly HashSet<string> pushed = new(StringComparer.Ordinal);

    private readonly Dictionary<string, (GanttTask Original, GanttTask Written)> written = new(StringComparer.Ordinal);

    private readonly HashSet<string> compacted = new(StringComparer.Ordinal);

    private readonly JsonTypeInfo? dataType;

    private GanttCalendar calendar;

    private DateOnly? statusDate;

    private bool pushAll;

    public SnapshotEditor(GanttSnapshot source, JsonTypeInfo? dataType)
    {
        this.dataType = dataType;
        tasks = new Dictionary<string, GanttTask>(source.Tasks.Length, StringComparer.Ordinal);
        foreach (var task in source.Tasks)
        {
            tasks[task.Id] = task;
            ChildrenOf(task.ParentId).Add(task.Id);
        }

        dependencies = [.. source.Dependencies];
        dependencyByKey = dependencies.ToDictionary(static x => x.Key);
        resources = [.. source.Resources];
        resourceById = resources.ToDictionary(static x => x.Id, StringComparer.Ordinal);
        calendar = source.Calendar;
        statusDate = source.StatusDate;
    }

    public ChangeSet Changes { get; } = new();

    public bool Patching { get; init; }

    private WorkCalendar Work => WorkCalendar.For(calendar);

    public GanttTask? Find(string id) => tasks.GetValueOrDefault(id);

    public bool HasResource(string id) => resourceById.ContainsKey(id);

    public GanttResource? FindResource(string id) => resourceById.GetValueOrDefault(id);

    public GanttDependency? FindDependency(GanttDependencyKey key) => dependencyByKey.GetValueOrDefault(key);

    public bool IsGroup(string id) => children.TryGetValue(id, out var list) && (list.Count > 0);

    public IReadOnlyList<string> ChildIds(string? parentId) => ChildrenOf(parentId);

    public void AddTask(GanttTask task, string? beforeId)
    {
        task = Normalize(task);
        if (String.IsNullOrEmpty(task.Id))
        {
            throw new GanttException("The ID of a task is empty.");
        }

        if (tasks.ContainsKey(task.Id))
        {
            throw new GanttException($"The task '{task.Id}' already exists.");
        }

        if (task.ParentId is { } parentId)
        {
            var parent = Require(parentId);
            if (parent.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }

            if (dependencies.Any(x => String.Equals(x.SuccessorId, parentId, StringComparison.Ordinal) && IsFinishBound(x.Type)))
            {
                throw GroupSuccessor(parentId);
            }
        }

        CheckTask(task, false);
        var siblings = ChildrenOf(task.ParentId);
        siblings.Insert(PositionOf(siblings, beforeId), task.Id);
        tasks[task.Id] = task;
        Changes.Tasks.MarkAdded(task.Id);
        Changes.Targets.Add(task.Id);
        pushFrom.Add(task.Id);
    }

    public void ReplaceTask(GanttTask task)
    {
        task = Normalize(task);
        var original = Require(task.Id);
        var group = IsGroup(task.Id);
        if (group && ((task.Start != original.Start) || (task.Finish != original.Finish) || (task.Progress != original.Progress)))
        {
            throw GroupValues(task.Id);
        }

        if (group && (task.Kind == GanttTaskKind.Milestone))
        {
            throw MilestoneParent(task.Id);
        }

        if (group && (task.Constraint is not null) && (task.Constraint != original.Constraint))
        {
            throw GroupConstraint(task.Id);
        }

        CheckTask(task, group);
        var moved = !String.Equals(task.ParentId, original.ParentId, StringComparison.Ordinal) && Relocate(task.Id, task.ParentId, null);
        var parts = SnapshotContent.PartsOf(original, task) | (moved ? GanttChangeParts.Order : GanttChangeParts.None);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        if (!group && ((parts & GanttChangeParts.Dates) != GanttChangeParts.None))
        {
            Remember(original, task);
        }

        tasks[task.Id] = task;
        Changes.Tasks.MarkUpdated(task.Id, parts);
        Changes.Targets.Add(task.Id);
        if ((parts & PushParts) != GanttChangeParts.None)
        {
            pushFrom.Add(task.Id);
        }
    }

    public void DeleteTasks(IEnumerable<string> ids)
    {
        var removed = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var id in ids)
        {
            Require(id);
            Changes.Targets.Add(id);
            if (removed.Add(id))
            {
                order.Add(id);
                foreach (var descendant in DescendantsOf(id))
                {
                    if (removed.Add(descendant))
                    {
                        order.Add(descendant);
                    }
                }
            }
        }

        foreach (var id in order)
        {
            var parentId = tasks[id].ParentId;
            if ((parentId is null) || !removed.Contains(parentId))
            {
                ChildrenOf(parentId).Remove(id);
                if (parentId is not null)
                {
                    regroup.Add(parentId);
                }
            }
        }

        foreach (var id in order)
        {
            tasks.Remove(id);
            children.Remove(id);
            Changes.Tasks.MarkDeleted(id);
        }

        foreach (var dependency in dependencies.Where(x => removed.Contains(x.PredecessorId) || removed.Contains(x.SuccessorId)).ToArray())
        {
            dependencies.Remove(dependency);
            dependencyByKey.Remove(dependency.Key);
            Changes.Dependencies.MarkDeleted(dependency.Key);
            if (!removed.Contains(dependency.SuccessorId))
            {
                pushFrom.Add(dependency.SuccessorId);
            }
        }
    }

    public void MoveTask(string id, string? parentId, string? beforeId)
    {
        var original = Require(id);
        if (!Relocate(id, parentId, beforeId))
        {
            return;
        }

        var parentChanged = !String.Equals(original.ParentId, parentId, StringComparison.Ordinal);
        Changes.Tasks.MarkUpdated(id, parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
        Changes.Targets.Add(id);
    }

    public void MoveTasks(IReadOnlyList<string> ids, string? parentId, string? beforeId)
    {
        var moved = new List<(GanttTask Task, int Index)>(ids.Count);
        try
        {
            foreach (var id in ids)
            {
                var original = Require(id);
                var index = ChildrenOf(original.ParentId).IndexOf(id);
                if (Relocate(id, parentId, beforeId, false))
                {
                    moved.Add((original, index));
                }
            }

            if (moved.Exists(x => !String.Equals(x.Task.ParentId, parentId, StringComparison.Ordinal)))
            {
                CheckFamily();
            }
        }
        catch (GanttException)
        {
            for (var i = moved.Count - 1; i >= 0; i--)
            {
                var (task, index) = moved[i];
                ChildrenOf(parentId).Remove(task.Id);
                ChildrenOf(task.ParentId).Insert(index, task.Id);
                tasks[task.Id] = task;
            }

            throw;
        }

        foreach (var (task, _) in moved)
        {
            var parentChanged = !String.Equals(task.ParentId, parentId, StringComparison.Ordinal);
            if (parentChanged)
            {
                MarkParentChange(task.Id, task.ParentId);
            }

            Changes.Tasks.MarkUpdated(task.Id, parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
            Changes.Targets.Add(task.Id);
        }
    }

    public void Indent(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' has no sibling above it.");
        }

        MoveTask(id, siblings[index - 1], null);
    }

    public void Outdent(string id)
    {
        var task = Require(id);
        if (task.ParentId is not { } parentId)
        {
            throw new GanttException($"The task '{id}' is at the top level.");
        }

        var parent = tasks[parentId];
        var siblings = ChildrenOf(parentId);
        var following = siblings.Skip(siblings.IndexOf(id) + 1).ToArray();
        var outer = ChildrenOf(parent.ParentId);
        var parentIndex = outer.IndexOf(parentId);
        MoveTask(id, parent.ParentId, parentIndex + 1 < outer.Count ? outer[parentIndex + 1] : null);
        foreach (var next in following)
        {
            MoveTask(next, id, null);
        }
    }

    public void MoveUp(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' is the first of its siblings.");
        }

        MoveTask(id, task.ParentId, siblings[index - 1]);
    }

    public void MoveDown(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index >= siblings.Count - 1)
        {
            throw new GanttException($"The task '{id}' is the last of its siblings.");
        }

        MoveTask(id, task.ParentId, index + 2 < siblings.Count ? siblings[index + 2] : null);
    }

    public void SetStart(string id, DateOnly start)
    {
        var task = RequireLeaf(id);
        var (newStart, finish) = ScheduleRules.MoveTo(Work, task, start);
        WriteTask(task, task with { Start = newStart, Finish = finish });
    }

    public void SetFinish(string id, DateOnly finish)
    {
        var task = RequireLeaf(id);
        if (task.Kind == GanttTaskKind.Milestone)
        {
            WriteTask(task, task with { Start = finish, Finish = finish });
            return;
        }

        if (finish < task.Start)
        {
            throw FinishBeforeStart(id);
        }

        WriteTask(task, task with { Finish = finish });
    }

    public void SetDuration(string id, int duration)
    {
        if (duration is < 0 or > Dates.MaxDuration)
        {
            throw new GanttException($"The duration {duration} is out of the range from 0 to {Dates.MaxDuration}.");
        }

        var task = RequireLeaf(id);
        WriteTask(
            task,
            duration == 0
                ? task with { Kind = GanttTaskKind.Milestone, Finish = task.Start }
                : task with { Kind = GanttTaskKind.Task, Finish = Work.FinishOf(task.Start, duration) });
    }

    public void SetDates(string id, DateOnly start, DateOnly finish)
    {
        var task = RequireLeaf(id);
        WriteTask(task, task with { Start = start, Finish = finish });
    }

    public void Shift(string id, int days)
    {
        Require(id);
        Changes.Targets.Add(id);
        if (days == 0)
        {
            return;
        }

        var work = Work;
        foreach (var leafId in LeavesOf(id))
        {
            var leaf = tasks[leafId];
            var (start, finish) = ScheduleRules.MoveTo(work, leaf, work.Add(leaf.Start, days));
            WriteTask(leaf, leaf with { Start = start, Finish = finish }, false);
        }
    }

    public void SetProgress(string id, int progress)
    {
        var task = RequireLeaf(id);
        WriteTask(task, task with { Progress = progress });
    }

    public void AddDependency(GanttDependency dependency)
    {
        CheckDependency(dependency);
        var key = dependency.Key;
        if (dependencyByKey.ContainsKey(key) || dependencyByKey.ContainsKey(new GanttDependencyKey(key.SuccessorId, key.PredecessorId)))
        {
            throw new GanttException($"A dependency between '{key.PredecessorId}' and '{key.SuccessorId}' already exists.");
        }

        var graph = new ScheduleGraph(tasks, children, dependencies);
        if (graph.Reaches(graph.Index[key.SuccessorId], graph.Out(graph.Index[key.PredecessorId])))
        {
            throw Cycle();
        }

        dependencies.Add(dependency);
        dependencyByKey[key] = dependency;
        Changes.Dependencies.MarkAdded(key);
        pushFrom.Add(key.SuccessorId);
    }

    public CycleGuard CreateCycleGuard(IEnumerable<GanttDependency> candidates) => new(tasks, children, candidates);

    public void AddCheckedDependency(GanttDependency dependency)
    {
        dependencies.Add(dependency);
        dependencyByKey[dependency.Key] = dependency;
        Changes.Dependencies.MarkAdded(dependency.Key);
        pushFrom.Add(dependency.SuccessorId);
    }

    public void RemoveDependency(GanttDependencyKey key)
    {
        if (!dependencyByKey.Remove(key, out var dependency))
        {
            throw MissingDependency(key);
        }

        dependencies.Remove(dependency);
        Changes.Dependencies.MarkDeleted(key);
        pushFrom.Add(key.SuccessorId);
    }

    public void ReplaceDependency(GanttDependency dependency)
    {
        var key = dependency.Key;
        if (!dependencyByKey.TryGetValue(key, out var original))
        {
            throw MissingDependency(key);
        }

        CheckDependency(dependency);
        var parts = SnapshotContent.PartsOf(original, dependency);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        dependencies[dependencies.IndexOf(original)] = dependency;
        dependencyByKey[key] = dependency;
        Changes.Dependencies.MarkUpdated(key, parts);
        pushFrom.Add(key.SuccessorId);
    }

    public void SetPredecessors(string successorId, IEnumerable<GanttDependency> items)
    {
        Require(successorId);
        var list = items.ToArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dependency in list)
        {
            if (!String.Equals(dependency.SuccessorId, successorId, StringComparison.Ordinal))
            {
                throw new GanttException($"The dependency from '{dependency.PredecessorId}' does not lead to the task '{successorId}'.");
            }

            if (!seen.Add(dependency.PredecessorId))
            {
                throw new GanttException($"The predecessor '{dependency.PredecessorId}' is given more than once.");
            }
        }

        foreach (var dependency in dependencies.Where(x => String.Equals(x.SuccessorId, successorId, StringComparison.Ordinal) && !seen.Contains(x.PredecessorId)).ToArray())
        {
            RemoveDependency(dependency.Key);
        }

        foreach (var dependency in list)
        {
            if (dependencyByKey.ContainsKey(dependency.Key))
            {
                ReplaceDependency(dependency);
            }
            else
            {
                AddDependency(dependency);
            }
        }
    }

    public void AddResource(GanttResource resource, string? beforeId)
    {
        if (String.IsNullOrEmpty(resource.Id))
        {
            throw new GanttException("The ID of a resource is empty.");
        }

        if (resourceById.ContainsKey(resource.Id))
        {
            throw new GanttException($"The resource '{resource.Id}' already exists.");
        }

        CheckResource(resource);
        var position = beforeId is null ? resources.Count : resources.FindIndex(x => String.Equals(x.Id, beforeId, StringComparison.Ordinal));
        if (position < 0)
        {
            throw new GanttException($"The resource '{beforeId}' does not exist.");
        }

        resources.Insert(position, resource);
        resourceById[resource.Id] = resource;
        Changes.Resources.MarkAdded(resource.Id);
    }

    public void DeleteResources(IEnumerable<string> ids)
    {
        var removed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!resourceById.ContainsKey(id))
            {
                throw MissingResource(id);
            }

            removed.Add(id);
        }

        foreach (var id in removed)
        {
            resourceById.Remove(id);
            Changes.Resources.MarkDeleted(id);
        }

        resources.RemoveAll(x => removed.Contains(x.Id));
        foreach (var task in tasks.Values.Where(x => x.ResourceIds.Any(removed.Contains)).ToArray())
        {
            tasks[task.Id] = task with { ResourceIds = [.. task.ResourceIds.Where(x => !removed.Contains(x))] };
            Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Assignments);
        }
    }

    public void ReplaceResource(GanttResource resource)
    {
        if (!resourceById.TryGetValue(resource.Id, out var original))
        {
            throw MissingResource(resource.Id);
        }

        CheckResource(resource);
        var parts = SnapshotContent.PartsOf(original, resource);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        resources[resources.IndexOf(original)] = resource;
        resourceById[resource.Id] = resource;
        Changes.Resources.MarkUpdated(resource.Id, parts);
    }

    public void SetCalendar(GanttCalendar value)
    {
        value = Normalize(value);
        CheckCalendar(value);
        if (SnapshotContent.Same(calendar, value))
        {
            return;
        }

        var before = Work;
        calendar = value;
        Changes.CalendarChanged = true;
        if (Patching)
        {
            return;
        }

        var after = Work;
        foreach (var task in tasks.Values.ToArray())
        {
            if ((task.Mode == GanttTaskMode.Manual) || (task.Kind != GanttTaskKind.Task) || IsGroup(task.Id))
            {
                continue;
            }

            var duration = before.Count(task.Start, task.Finish);
            if (duration >= 1)
            {
                WriteTask(task, task with { Finish = after.FinishOf(task.Start, duration) }, false);
            }
        }

        pushAll = true;
    }

    public void SetStatusDate(DateOnly? value)
    {
        if (statusDate != value)
        {
            statusDate = value;
            Changes.StatusDateChanged = true;
        }
    }

    public int PushedCount => pushed.Count;

    public void Reschedule() => pushAll = true;

    public void Correct(GanttSnapshot source, Func<GanttTask?, GanttTask, GanttTask> correct)
    {
        string[] ids = [.. Changes.Tasks.Added, .. Changes.Tasks.Updated.Keys];
        foreach (var id in ids)
        {
            var task = tasks[id];
            var corrected = correct(source.Find(id), task);
            if (!String.Equals(corrected.Id, task.Id, StringComparison.Ordinal) || !String.Equals(corrected.ParentId, task.ParentId, StringComparison.Ordinal))
            {
                throw new GanttException($"The ID and the parent of the task '{id}' cannot be corrected.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            }

            if (IsGroup(id))
            {
                corrected = corrected with { Start = task.Start, Finish = task.Finish, Progress = task.Progress };
            }
            else if (corrected.Finish < corrected.Start)
            {
                throw new GanttException(FinishBeforeStart(id).Message) { Reason = new GanttReason(GanttReasonKind.FinishBeforeStart) };
            }

            try
            {
                ReplaceTask(corrected);
            }
            catch (GanttException ex)
            {
                throw new GanttException(ex.Message, ex) { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            }
        }
    }

    public void Complete()
    {
        if (!pushAll && (pushFrom.Count == 0) && (regroup.Count == 0))
        {
            return;
        }

        var graph = new ScheduleGraph(tasks, children, dependencies);
        var count = graph.Ids.Length;
        var starts = new List<int>();
        if (pushAll)
        {
            for (var node = 0; node < graph.NodeCount; node++)
            {
                if (graph.IsActive(node))
                {
                    starts.Add(node);
                }
            }
        }
        else
        {
            foreach (var id in pushFrom)
            {
                if (graph.Index.TryGetValue(id, out var node))
                {
                    starts.Add(node);
                }
            }

            foreach (var id in regroup)
            {
                if (graph.Index.TryGetValue(id, out var node))
                {
                    starts.Add(graph.Out(node));
                }
            }
        }

        var order = graph.Order(graph.Reach(starts)) ?? throw Cycle();
        var incoming = new Dictionary<string, List<GanttDependency>>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            if (!incoming.TryGetValue(dependency.SuccessorId, out var list))
            {
                list = [];
                incoming[dependency.SuccessorId] = list;
            }

            list.Add(dependency);
        }

        var work = Work;
        foreach (var node in order)
        {
            if (node >= count)
            {
                Aggregate(graph.Ids[node - count], work);
            }
            else if (!graph.IsGroup[node] && !Patching)
            {
                Place(graph.Ids[node], incoming, work);
            }
        }

        pushFrom.Clear();
        regroup.Clear();
        pushAll = false;
        CheckWritten();
    }

    public GanttSnapshot Build(long version)
    {
        var ordered = ImmutableArray.CreateBuilder<GanttTask>(tasks.Count);
        var stack = new Stack<string>();
        for (var i = roots.Count - 1; i >= 0; i--)
        {
            stack.Push(roots[i]);
        }

        while (stack.Count > 0)
        {
            var id = stack.Pop();
            ordered.Add(tasks[id]);
            if (children.TryGetValue(id, out var list))
            {
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    stack.Push(list[i]);
                }
            }
        }

        return new GanttSnapshot(version, ordered.MoveToImmutable(), [.. dependencies], [.. resources], calendar, statusDate);
    }

    private static GanttTask Normalize(GanttTask task) => task.ResourceIds.IsDefault ? task with { ResourceIds = [] } : task;

    private static GanttCalendar Normalize(GanttCalendar value) =>
        value.NonWorkingDays.IsDefault || value.Days.IsDefault
            ? value with
            {
                NonWorkingDays = value.NonWorkingDays.IsDefault ? [] : value.NonWorkingDays,
                Days = value.Days.IsDefault ? [] : value.Days
            }
            : value;

    private static bool IsFinishBound(GanttDependencyType type) => type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish;

    private static void CheckResource(GanttResource resource)
    {
        if ((resource.Color is { } color) && !ColorValues.IsColor(color))
        {
            throw new GanttException($"The color '{color}' of the resource '{resource.Id}' is not a CSS color.");
        }
    }

    private static void CheckCalendar(GanttCalendar value)
    {
        var weekdays = new HashSet<DayOfWeek>();
        foreach (var day in value.NonWorkingDays)
        {
            if (day is < DayOfWeek.Sunday or > DayOfWeek.Saturday)
            {
                throw new GanttException($"The day of the week {(int)day} is not defined.");
            }

            weekdays.Add(day);
        }

        if (weekdays.Count >= 7)
        {
            throw new GanttException("The calendar has no working day of the week.");
        }

        var dates = new HashSet<DateOnly>();
        foreach (var day in value.Days)
        {
            if (!dates.Add(day.Date))
            {
                throw new GanttException($"The date {day.Date:yyyy-MM-dd} is given more than once in the calendar.");
            }

            if (!Enum.IsDefined(day.Kind))
            {
                throw new GanttException($"The kind of the date {day.Date:yyyy-MM-dd} is not defined.");
            }

            if ((day.Color is { } color) && !ColorValues.IsColor(color))
            {
                throw new GanttException($"The color '{color}' of the date {day.Date:yyyy-MM-dd} is not a CSS color.");
            }
        }
    }

    private static GanttException MilestoneParent(string id) => new($"The milestone '{id}' cannot have children.");

    private static GanttException GroupSuccessor(string id) => new($"The group '{id}' can follow only finish-to-start and start-to-start dependencies.");

    private static GanttException GroupValues(string id) => new($"The dates and progress of the group '{id}' come from its children.");

    private static GanttException GroupConstraint(string id) => new($"The group '{id}' cannot take a constraint.");

    private static GanttException FinishBeforeStart(string id) => new($"The task '{id}' would finish before it starts.");

    private static GanttException Cycle() => new("The dependencies would make a cycle.");

    private static GanttException MissingDependency(GanttDependencyKey key) => new($"There is no dependency from '{key.PredecessorId}' to '{key.SuccessorId}'.");

    private static GanttException MissingResource(string id) => new($"The resource '{id}' does not exist.");

    private List<string> ChildrenOf(string? parentId)
    {
        if (parentId is null)
        {
            return roots;
        }

        if (!children.TryGetValue(parentId, out var list))
        {
            list = [];
            children[parentId] = list;
        }

        return list;
    }

    private GanttTask Require(string id) => tasks.TryGetValue(id, out var task) ? task : throw new GanttException($"The task '{id}' does not exist.");

    private GanttTask RequireLeaf(string id)
    {
        var task = Require(id);
        return IsGroup(id) ? throw GroupValues(id) : task;
    }

    private static int PositionOf(List<string> siblings, string? beforeId)
    {
        if (beforeId is null)
        {
            return siblings.Count;
        }

        var index = siblings.IndexOf(beforeId);
        return index >= 0 ? index : throw new GanttException($"The task '{beforeId}' is not a sibling of the new task.");
    }

    private bool IsDescendant(string id, string ancestorId)
    {
        var current = tasks.GetValueOrDefault(id)?.ParentId;
        var steps = 0;
        while ((current is not null) && (steps++ <= tasks.Count))
        {
            if (String.Equals(current, ancestorId, StringComparison.Ordinal))
            {
                return true;
            }

            current = tasks.GetValueOrDefault(current)?.ParentId;
        }

        return false;
    }

    private List<string> DescendantsOf(string id)
    {
        var result = new List<string>();
        var stack = new Stack<string>();
        stack.Push(id);
        while (stack.Count > 0)
        {
            if (!children.TryGetValue(stack.Pop(), out var list))
            {
                continue;
            }

            for (var i = list.Count - 1; i >= 0; i--)
            {
                result.Add(list[i]);
                stack.Push(list[i]);
            }
        }

        return result;
    }

    private IEnumerable<string> LeavesOf(string id) => IsGroup(id) ? DescendantsOf(id).Where(x => !IsGroup(x)) : [id];

    private void CheckTask(GanttTask task, bool group)
    {
        if (!Enum.IsDefined(task.Kind) || !Enum.IsDefined(task.Mode) || ((task.Constraint is { } constraint) && !Enum.IsDefined(constraint.Type)))
        {
            throw new GanttException($"The kind, mode or constraint type of the task '{task.Id}' is not defined.");
        }

        if (!group)
        {
            if (task.Finish < task.Start)
            {
                throw FinishBeforeStart(task.Id);
            }

            if ((task.Kind == GanttTaskKind.Milestone) && (task.Start != task.Finish))
            {
                throw new GanttException($"The milestone '{task.Id}' must start and finish on the same day.");
            }

            if (task.Progress is < 0 or > 100)
            {
                throw new GanttException($"The progress {task.Progress} of the task '{task.Id}' is out of the range from 0 to 100.");
            }
        }

        if ((task.Color is { } color) && !ColorValues.IsColor(color))
        {
            throw new GanttException($"The color '{color}' of the task '{task.Id}' is not a CSS color.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resourceId in task.ResourceIds)
        {
            if (!resourceById.ContainsKey(resourceId))
            {
                throw MissingResource(resourceId);
            }

            if (!seen.Add(resourceId))
            {
                throw new GanttException($"The resource '{resourceId}' is assigned to the task '{task.Id}' more than once.");
            }
        }

        if ((task.Data is not null) && (task.Data is not JsonElement) && ((dataType is null) || !dataType.Type.IsInstanceOfType(task.Data)))
        {
            throw new GanttException($"The data of the task '{task.Id}' is not of the data type of the Gantt.");
        }
    }

    private void CheckDependency(GanttDependency dependency)
    {
        var predecessor = Require(dependency.PredecessorId);
        var successor = Require(dependency.SuccessorId);
        if (String.Equals(predecessor.Id, successor.Id, StringComparison.Ordinal))
        {
            throw new GanttException($"The task '{predecessor.Id}' cannot depend on itself.");
        }

        if (IsDescendant(successor.Id, predecessor.Id) || IsDescendant(predecessor.Id, successor.Id))
        {
            throw new GanttException($"The tasks '{predecessor.Id}' and '{successor.Id}' are an ancestor and a descendant.");
        }

        if (!Enum.IsDefined(dependency.Type) || !Enum.IsDefined(dependency.Lag.Unit))
        {
            throw new GanttException($"The type or lag unit of the dependency from '{predecessor.Id}' to '{successor.Id}' is not defined.");
        }

        if (dependency.Lag.Value is < -Dates.MaxLag or > Dates.MaxLag)
        {
            throw new GanttException($"The lag {dependency.Lag.Value} is out of the range from {-Dates.MaxLag} to {Dates.MaxLag}.");
        }

        if (IsGroup(successor.Id) && IsFinishBound(dependency.Type))
        {
            throw GroupSuccessor(successor.Id);
        }
    }

    private void CheckFamily()
    {
        foreach (var dependency in dependencies)
        {
            if (IsDescendant(dependency.SuccessorId, dependency.PredecessorId) || IsDescendant(dependency.PredecessorId, dependency.SuccessorId))
            {
                throw new GanttException($"The tasks '{dependency.PredecessorId}' and '{dependency.SuccessorId}' would be an ancestor and a descendant.");
            }

            if (IsGroup(dependency.SuccessorId) && IsFinishBound(dependency.Type))
            {
                throw GroupSuccessor(dependency.SuccessorId);
            }
        }

        if (new ScheduleGraph(tasks, children, dependencies).HasCycle())
        {
            throw Cycle();
        }
    }

    private bool Relocate(string id, string? parentId, string? beforeId, bool check = true)
    {
        var task = Require(id);
        if (parentId is not null)
        {
            var parent = Require(parentId);
            if (String.Equals(parentId, id, StringComparison.Ordinal) || IsDescendant(parentId, id))
            {
                throw new GanttException($"The task '{id}' cannot be moved under itself.");
            }

            if (parent.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }
        }

        var oldParent = task.ParentId;
        var oldSiblings = ChildrenOf(oldParent);
        var oldIndex = oldSiblings.IndexOf(id);
        oldSiblings.RemoveAt(oldIndex);
        var newSiblings = ChildrenOf(parentId);
        var index = beforeId is null ? newSiblings.Count : newSiblings.IndexOf(beforeId);
        if (index < 0)
        {
            oldSiblings.Insert(oldIndex, id);
            throw new GanttException($"The task '{beforeId}' is not a child of the new parent.");
        }

        var sameParent = String.Equals(oldParent, parentId, StringComparison.Ordinal);
        if (sameParent && (index == oldIndex))
        {
            oldSiblings.Insert(oldIndex, id);
            return false;
        }

        newSiblings.Insert(index, id);
        if (sameParent)
        {
            return true;
        }

        tasks[id] = task with { ParentId = parentId };
        if (!check)
        {
            return true;
        }

        try
        {
            CheckFamily();
        }
        catch (GanttException)
        {
            newSiblings.RemoveAt(index);
            oldSiblings.Insert(oldIndex, id);
            tasks[id] = task;
            throw;
        }

        MarkParentChange(id, oldParent);
        return true;
    }

    private void MarkParentChange(string id, string? oldParent)
    {
        pushFrom.Add(id);
        if (oldParent is not null)
        {
            regroup.Add(oldParent);
        }
    }

    private void WriteTask(GanttTask original, GanttTask updated, bool target = true)
    {
        CheckTask(updated, false);
        if (target)
        {
            Changes.Targets.Add(updated.Id);
        }

        var parts = SnapshotContent.PartsOf(original, updated);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        if ((parts & GanttChangeParts.Dates) != GanttChangeParts.None)
        {
            Remember(original, updated);
        }

        tasks[updated.Id] = updated;
        Changes.Tasks.MarkUpdated(updated.Id, parts);
        pushFrom.Add(updated.Id);
    }

    private void Remember(GanttTask original, GanttTask updated) =>
        written[updated.Id] = (written.TryGetValue(updated.Id, out var entry) ? entry.Original : original, updated);

    private void CheckWritten()
    {
        foreach (var (id, (original, updated)) in written)
        {
            if (!tasks.TryGetValue(id, out var task))
            {
                continue;
            }

            var startMoved = (updated.Start != original.Start) && (task.Start != updated.Start);
            var finishMoved = (updated.Finish != original.Finish) && (task.Finish != updated.Finish);
            var reason = updated.Constraint?.Type switch
            {
                GanttConstraintType.MustStartOn when startMoved => GanttReasonKind.FixedByConstraint,
                GanttConstraintType.MustFinishOn when finishMoved => GanttReasonKind.FixedByConstraint,
                _ when startMoved && compacted.Contains(id) => GanttReasonKind.FixedByMode,
                _ => (GanttReasonKind?)null
            };
            if (reason is { } kind)
            {
                throw new GanttException($"The task '{id}' cannot be moved because of its {(kind == GanttReasonKind.FixedByMode ? "mode" : "constraint")}.") { Reason = new GanttReason(kind) };
            }
        }

        written.Clear();
        compacted.Clear();
    }

    private void Place(string id, Dictionary<string, List<GanttDependency>> incoming, WorkCalendar work)
    {
        var task = tasks[id];
        if (!ConstraintRules.IsMoving(task))
        {
            return;
        }

        DateOnly? startBound = null;
        DateOnly? finishBound = null;
        for (var current = id; current is not null; current = tasks[current].ParentId)
        {
            if (!incoming.TryGetValue(current, out var list))
            {
                continue;
            }

            foreach (var dependency in list)
            {
                var predecessor = tasks[dependency.PredecessorId];
                var (end, bound) = ScheduleRules.Bound(work, dependency, predecessor, IsGroup(predecessor.Id), task);
                if (end == GanttTaskEnd.Start)
                {
                    startBound = ScheduleRules.Max(startBound, bound);
                }
                else
                {
                    finishBound = ScheduleRules.Max(finishBound, bound);
                }
            }
        }

        if (ConstraintRules.FixedStart(work, task) is not { } target)
        {
            var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
            var earliest = ScheduleRules.EarliestStart(work, task, ScheduleRules.Max(startBound, lowerStart), ScheduleRules.Max(finishBound, lowerFinish));
            if ((task.Mode == GanttTaskMode.AsSoonAsPossible) && (earliest is not null))
            {
                compacted.Add(id);
            }

            target = (task.Mode == GanttTaskMode.AsSoonAsPossible) || ((earliest is { } value) && (value > task.Start)) ? earliest ?? task.Start : task.Start;
            if ((ConstraintRules.LatestStart(work, task) is { } latest) && (target > latest))
            {
                target = latest;
            }
        }

        if (target == task.Start)
        {
            return;
        }

        var (start, finish) = ScheduleRules.MoveTo(work, task, target);
        tasks[id] = task with { Start = start, Finish = finish };
        Changes.Tasks.MarkUpdated(id, GanttChangeParts.Dates);
        pushed.Add(id);
    }

    private void Aggregate(string id, WorkCalendar work)
    {
        var group = tasks[id];
        DateOnly? start = null;
        DateOnly? finish = null;
        var leaves = new List<(int Duration, int Progress)>();
        foreach (var leafId in LeavesOf(id))
        {
            var leaf = tasks[leafId];
            start = (start is { } earliest) && (earliest <= leaf.Start) ? earliest : leaf.Start;
            finish = (finish is { } latest) && (latest >= leaf.Finish) ? latest : leaf.Finish;
            leaves.Add((leaf.Kind == GanttTaskKind.Milestone ? 0 : work.Count(leaf.Start, leaf.Finish), leaf.Progress));
        }

        if ((start is not { } first) || (finish is not { } last))
        {
            return;
        }

        var progress = ScheduleRules.Progress(leaves);
        var parts = GanttChangeParts.None;
        if ((first != group.Start) || (last != group.Finish))
        {
            parts |= GanttChangeParts.Dates;
        }

        if (progress != group.Progress)
        {
            parts |= GanttChangeParts.Progress;
        }

        if (parts != GanttChangeParts.None)
        {
            tasks[id] = group with { Start = first, Finish = last, Progress = progress };
            Changes.Tasks.MarkUpdated(id, parts);
        }
    }
}
