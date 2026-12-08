namespace MusselGantt;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    [Parameter]
    public EventCallback<GanttTaskChangingEventArgs> TaskChanging { get; set; }

    [Parameter]
    public EventCallback<GanttTaskChangedEventArgs> TaskChanged { get; set; }

    [Parameter]
    public EventCallback<GanttTaskAddingEventArgs> TaskAdding { get; set; }

    [Parameter]
    public EventCallback<GanttTaskAddedEventArgs> TaskAdded { get; set; }

    [Parameter]
    public EventCallback<GanttConnectingEventArgs> Connecting { get; set; }

    [Parameter]
    public EventCallback<GanttConnectedEventArgs> Connected { get; set; }

    [Parameter]
    public EventCallback<GanttReconnectingEventArgs> Reconnecting { get; set; }

    [Parameter]
    public EventCallback<GanttReconnectedEventArgs> Reconnected { get; set; }

    [Parameter]
    public EventCallback<GanttDependencyCommittingEventArgs> DependencyCommitting { get; set; }

    [Parameter]
    public EventCallback<GanttDependencyCommittedEventArgs> DependencyCommitted { get; set; }

    internal Task<ScriptCommitResult> CommitTaskAsync(GanttOperation operation, string id, int value, bool calendarDays, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        IReadOnlyList<string> ids = [id];
        return CommitAsync(
            operation,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                if (operation != GanttOperation.Move)
                {
                    return PlanTask(operation, id, value, startVersion);
                }

                var roots = MovedRoots(id, Selection.TaskIds);
                ids = roots;
                return PlanMove(id, roots, value, calendarDays, startVersion);
            },
            async changes =>
            {
                var args = new GanttTaskChangingEventArgs(operation, ids, changes);
                await TaskChanging.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskChanged.InvokeAsync(new GanttTaskChangedEventArgs(operation, ids, changes)));
    }

    internal async Task<ScriptCommitResult> CommitAddTaskAsync(int start, int finish, bool calendarDays, int rejectionsSeen, GanttSelection? selection)
    {
        GanttTask? task = null;
        var result = await CommitAsync(
            GanttOperation.AddTask,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                GanttReason? refusal = null;
                try
                {
                    task = NewTask(start, finish, calendarDays);
                }
                catch (GanttException ex) when (ex.Reason is not null)
                {
                    task = null;
                    refusal = ex.Reason;
                }

                return Plan(
                    refusal ?? (ReadOnly || (task is null) ? Reason(GanttReasonKind.NotAllowed) : null),
                    editor => editor.AddTask(task!, null),
                    task?.Id,
                    DateOnly.FromDayNumber(Math.Clamp(start, 0, DateOnly.MaxValue.DayNumber)),
                    GanttOperation.AddTask);
            },
            async changes =>
            {
                var args = new GanttTaskAddingEventArgs(task!, changes);
                await TaskAdding.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskAdded.InvokeAsync(new GanttTaskAddedEventArgs(changes.After.Find(task!.Id) ?? task, changes))).ConfigureAwait(true);
        if (result.Accepted && (result.Id is { } id) && Gantt.Snapshot.Contains(id))
        {
            Prepare();
            await SetSelectionAsync(new GanttSelection { TaskIds = [id], ActiveTaskId = id, ActiveColumnId = NameColumnId() }).ConfigureAwait(true);
            await PushSelectionAsync().ConfigureAwait(true);
        }

        return result;
    }

    internal Task<ScriptCommitResult> CommitConnectAsync(string predecessorId, string successorId, GanttDependencyType type, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        var dependency = new GanttDependency { PredecessorId = predecessorId, SuccessorId = successorId, Type = type };
        return CommitAsync(
            GanttOperation.Connect,
            rejectionsSeen,
            selection,
            true,
            () => Plan(CheckConnect(dependency, null, startVersion), editor => editor.AddDependency(dependency)),
            async changes =>
            {
                var args = new GanttConnectingEventArgs(dependency, changes);
                await Connecting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Connected.InvokeAsync(new GanttConnectedEventArgs(dependency, changes)));
    }

    internal Task<ScriptCommitResult> CommitReconnectAsync(GanttDependencyKey key, bool movesPredecessor, string taskId, GanttDependencyType type, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        GanttDependency? old = null;
        GanttDependency? replacement = null;
        return CommitAsync(
            GanttOperation.Reconnect,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                old = Gantt.Snapshot.FindDependency(key.PredecessorId, key.SuccessorId);
                replacement = old is null ? null : movesPredecessor ? old with { PredecessorId = taskId, Type = type } : old with { SuccessorId = taskId, Type = type };
                GanttReason? reason;
                if ((old is null) || stamps.DependencyChanged(key, startVersion))
                {
                    reason = Reason(GanttReasonKind.Changed);
                }
                else if (!Allows(movesPredecessor ? key.PredecessorId : key.SuccessorId, GanttTaskPermissions.Dependencies))
                {
                    reason = Reason(GanttReasonKind.NotAllowed);
                }
                else
                {
                    reason = CheckConnect(replacement!, key, Int64.MaxValue);
                }

                return Plan(reason, editor =>
                {
                    editor.RemoveDependency(key);
                    editor.AddDependency(replacement!);
                });
            },
            async changes =>
            {
                var args = new GanttReconnectingEventArgs(old!, replacement!, changes);
                await Reconnecting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Reconnected.InvokeAsync(new GanttReconnectedEventArgs(old!, replacement!, changes)));
    }

    internal Task<ScriptCommitResult> CommitDependencyAsync(GanttDependencyKey key, GanttDependencyType type, string lag, int rejectionsSeen, GanttSelection? selection)
    {
        GanttDependency? old = null;
        GanttDependency? replacement = null;
        return CommitAsync(
            GanttOperation.EditDependency,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                old = Gantt.Snapshot.FindDependency(key.PredecessorId, key.SuccessorId);
                if (old is null)
                {
                    return Plan(Reason(GanttReasonKind.Changed), static _ => { });
                }

                if (!Allows(key.PredecessorId, GanttTaskPermissions.Dependencies) || !Allows(key.SuccessorId, GanttTaskPermissions.Dependencies))
                {
                    return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
                }

                var reason = TextFormats.ReadLag(lag, language, out var value);
                replacement = old with { Type = type, Lag = value };
                reason ??= (type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish) && Gantt.Snapshot.HasChildren(key.SuccessorId)
                    ? Reason(GanttReasonKind.GroupSuccessor)
                    : null;
                return Plan(reason, editor => editor.ReplaceDependency(replacement));
            },
            async changes =>
            {
                var args = new GanttDependencyCommittingEventArgs(old!, replacement!, changes);
                await DependencyCommitting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => DependencyCommitted.InvokeAsync(new GanttDependencyCommittedEventArgs(old!, replacement!, changes)));
    }

    internal ScriptTargets UnconnectableTargets(string fixedId, bool fixedIsPredecessor, GanttDependencyKey? replacing)
    {
        var current = Gantt.Snapshot;
        var targets = new Dictionary<string, string>(StringComparer.Ordinal);
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, kind) in DependencyRules.Unconnectable(current, fixedId, fixedIsPredecessor, replacing))
        {
            targets[id] = ScriptCalls.KindName(kind);
            numbers[id] = TextFormats.Number(current, id, Numbering);
        }

        foreach (var task in current.Tasks)
        {
            if (!targets.ContainsKey(task.Id) && ((PermissionsOf(task) & GanttTaskPermissions.Dependencies) == 0))
            {
                targets[task.Id] = ScriptCalls.KindName(GanttReasonKind.NotAllowed);
            }
        }

        return new ScriptTargets(targets, numbers);
    }

    internal ScriptMove MoveTargets(string id, GanttSelection? selection)
    {
        var current = Gantt.Snapshot;
        var roots = MovedRoots(id, Normalize(selection ?? Selection).TaskIds);
        if (roots.Count == 0)
        {
            return new ScriptMove(0, Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.Changed)).Message, []);
        }

        if (!roots.SelectMany(Family).All(x => Allows(x, GanttTaskPermissions.Dates)))
        {
            return new ScriptMove(roots.Count, Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.NotAllowed)).Message, []);
        }

        var rows = new List<ScriptRange>();
        foreach (var root in roots)
        {
            var first = layout.IndexOf(root);
            if (first < 0)
            {
                continue;
            }

            var row = current.RowOf(root);
            var end = row + current.SizeAt(row);
            var last = first;
            while ((last + 1 < layout.Count) && (layout[last + 1] >= 0) && (layout[last + 1] < end))
            {
                last++;
            }

            if ((rows.Count > 0) && (rows[^1].To == first - 1))
            {
                rows[^1] = rows[^1] with { To = last };
            }
            else
            {
                rows.Add(new ScriptRange(first, last));
            }
        }

        return new ScriptMove(roots.Count, null, rows);
    }

    private List<string> MovedRoots(string id, IReadOnlyList<string> selected)
    {
        if (!Gantt.Snapshot.Contains(id))
        {
            return [];
        }

        return selected.Contains(id, StringComparer.Ordinal) ? Roots(selected) : [id];
    }

    private CommitPlan PlanMove(string id, List<string> roots, int value, bool calendarDays, long startVersion)
    {
        var current = Gantt.Snapshot;
        if (current.Find(id) is not { } grabbed)
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var family = roots.SelectMany(Family).ToList();
        if (!family.TrueForAll(x => Allows(x, GanttTaskPermissions.Dates)))
        {
            return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
        }

        if (family.Exists(x => stamps.DatesChanged(x, startVersion)))
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var date = DateOnly.FromDayNumber(Math.Clamp(value, 0, DateOnly.MaxValue.DayNumber));
        var days = date.DayNumber - grabbed.Start.DayNumber;
        var steps = WorkingDelta(current, grabbed.Start, date);
        return Plan(null, editor =>
        {
            foreach (var root in roots)
            {
                if (calendarDays)
                {
                    ShiftCalendarDays(editor, [current.Find(root)!, .. current.GetDescendants(root)], days);
                }
                else if (String.Equals(root, id, StringComparison.Ordinal) && !editor.IsGroup(root))
                {
                    var (start, finish) = ScheduleRules.MoveTo(current.Work, grabbed, date);
                    editor.SetDates(root, start, finish);
                }
                else
                {
                    editor.Shift(root, steps);
                }
            }
        }, date: date, correction: GanttOperation.Move);
    }

    private CommitPlan PlanTask(GanttOperation operation, string id, int value, long startVersion)
    {
        var current = Gantt.Snapshot;
        if (current.Find(id) is not { } task)
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var needed = operation == GanttOperation.Progress ? GanttTaskPermissions.Progress : GanttTaskPermissions.Dates;
        if (current.HasChildren(id) || (task.Kind == GanttTaskKind.Milestone) || ((PermissionsOf(task) & needed) == 0))
        {
            return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
        }

        if (operation == GanttOperation.Progress ? stamps.ProgressChanged(id, startVersion) : stamps.DatesChanged(id, startVersion))
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var date = DateOnly.FromDayNumber(Math.Clamp(value, 0, DateOnly.MaxValue.DayNumber));
        return operation switch
        {
            GanttOperation.Progress => Plan(value is < 0 or > 100 ? Reason(GanttReasonKind.OutOfRange) : null, editor => editor.SetProgress(id, value), correction: operation),
            GanttOperation.Start => Plan(date > task.Finish ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, date, task.Finish), date: date, correction: operation),
            _ => Plan(date < task.Start ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, task.Start, date), date: date, correction: operation)
        };
    }

    private static void ShiftCalendarDays(SnapshotEditor editor, IEnumerable<GanttTask> family, int days)
    {
        foreach (var task in family)
        {
            if (!editor.IsGroup(task.Id))
            {
                editor.SetDates(task.Id, Dates.AddDays(task.Start, days), Dates.AddDays(task.Finish, days));
            }
        }
    }

    private static int WorkingDelta(GanttSnapshot snapshot, DateOnly from, DateOnly to)
    {
        if (to == from)
        {
            return 0;
        }

        return to > from ? snapshot.CountWorkingDays(from, to.AddDays(-1)) : -snapshot.CountWorkingDays(to, from.AddDays(-1));
    }

    private GanttTask? NewTask(int start, int finish, bool calendarDays)
    {
        var current = Gantt.Snapshot;
        if ((start < 0) || (finish < start) || (finish > DateOnly.MaxValue.DayNumber))
        {
            return null;
        }

        var first = DateOnly.FromDayNumber(start);
        var last = DateOnly.FromDayNumber(finish);
        if (!calendarDays)
        {
            first = current.AddWorkingDays(first, 0);
            last = current.IsWorkingDay(last) ? last : current.GetPreviousWorkingDay(last);
            if (last < first)
            {
                last = first;
            }
        }

        return new GanttTask { Id = Gantt.NewTaskId(), Name = string.Empty, Start = first, Finish = last, ParentId = LastShownTask(current)?.ParentId };
    }

    private GanttReason? CheckConnect(GanttDependency dependency, GanttDependencyKey? replacing, long startVersion)
    {
        var current = Gantt.Snapshot;
        if (ReadOnly)
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        if ((replacing is null) && stamps.DependencyChanged(dependency.Key, startVersion))
        {
            return Reason(GanttReasonKind.Changed);
        }

        if (current.Contains(dependency.PredecessorId) && current.Contains(dependency.SuccessorId) &&
            (!Allows(dependency.PredecessorId, GanttTaskPermissions.Dependencies) || !Allows(dependency.SuccessorId, GanttTaskPermissions.Dependencies)))
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        return DependencyRules.Check(current, dependency, replacing, id => TextFormats.Number(current, id, Numbering));
    }
}
