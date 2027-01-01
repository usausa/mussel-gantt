namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private TaskClip? clip;

    private List<ScriptCommand>? sentCommands;

    [Parameter]
    public EventCallback<GanttDeletingEventArgs> Deleting { get; set; }

    [Parameter]
    public EventCallback<GanttDeletedEventArgs> Deleted { get; set; }

    [Parameter]
    public EventCallback<GanttPastingEventArgs> Pasting { get; set; }

    [Parameter]
    public EventCallback<GanttPastedEventArgs> Pasted { get; set; }

    public GanttCommandRegistry Commands => field ??= CreateCommands();

    internal async Task ExecuteFromScriptAsync(string name, GanttSelection? selection, string? argument)
    {
        if (selection is not null)
        {
            await SetSelectionAsync(Normalize(selection)).ConfigureAwait(true);
        }

        object? value = Int32.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && String.Equals(name, GanttCommands.ExpandToLevel, StringComparison.Ordinal) ? number : argument;
        await Commands.ExecuteForSelectionAsync(name, Selection, value).ConfigureAwait(true);
    }

    internal Task CommandRowsChangedAsync() => RejectCommandAsync(Reason(GanttReasonKind.Changed));

    internal async Task RefreshCommandsAsync()
    {
        Commands.Refresh();
        await PushCommandsAsync().ConfigureAwait(true);
        await PushMovableAsync().ConfigureAwait(true);
    }

    private static bool Any(GanttCommandContext context) => context.Selection.TaskIds.Count > 0;

    private GanttCommandRegistry CreateCommands()
    {
        var registry = new GanttCommandRegistry((selection, argument) => new GanttCommandContext(this, selection ?? Selection, argument));
        Add(registry, GanttCommands.Undo, ["Ctrl+Z"], _ => !ReadOnly && Gantt.CanUndo, _ => RestoreAsync(true));
        Add(registry, GanttCommands.Redo, ["Ctrl+Y", "Ctrl+Shift+Z"], _ => !ReadOnly && Gantt.CanRedo, _ => RestoreAsync(false));
        Add(registry, GanttCommands.Cut, ["Ctrl+X"], x => x.Selection.WholeRows && CanDelete(x), CutAsync);
        Add(registry, GanttCommands.Copy, ["Ctrl+C"], x => x.Selection.WholeRows && Any(x), CopyAsync);
        Add(registry, GanttCommands.Paste, ["Ctrl+V"], _ => !ReadOnly && !ByResource && (clip is not null) && Gantt.CanChangeTasks, PasteAsync);
        Add(registry, GanttCommands.InsertTask, ["Insert"], _ => !ReadOnly && !ByResource && Gantt.CanChangeTasks && CanInsert(), InsertAsync);
        Add(registry, GanttCommands.InsertSuccessor, [], CanInsertLinked, x => InsertLinkedAsync(x, true));
        Add(registry, GanttCommands.InsertPredecessor, [], CanInsertLinked, x => InsertLinkedAsync(x, false));
        Add(registry, GanttCommands.Delete, ["Delete", "Ctrl+Delete"], CanDelete, DeleteAsync);
        Add(registry, GanttCommands.Indent, ["Alt+Shift+ArrowRight"], x => CanArrange(x, static (s, roots) => roots.Any(id => CanIndent(s, id))), x => ArrangeAsync(x, static (e, id) => e.Indent(id), CanIndent, false));
        Add(registry, GanttCommands.Outdent, ["Alt+Shift+ArrowLeft"], x => CanArrange(x, static (s, roots) => roots.Any(id => CanOutdent(s, id))), x => ArrangeAsync(x, static (e, id) => e.Outdent(id), CanOutdent, true));
        Add(registry, GanttCommands.MoveUp, ["Alt+Shift+ArrowUp"], x => CanArrange(x, static (s, roots) => Swappable(s, roots, false).Any()), x => SwapAsync(x, false));
        Add(registry, GanttCommands.MoveDown, ["Alt+Shift+ArrowDown"], x => CanArrange(x, static (s, roots) => Swappable(s, roots, true).Any()), x => SwapAsync(x, true));
        Add(registry, GanttCommands.Link, ["Ctrl+F2"], x => !ReadOnly && !ByResource && Gantt.CanChangeDependencies && AllowsType(GanttDependencyType.FinishToStart) && (x.Selection.TaskIds.Count >= 2) && AllAllow(x.Selection.TaskIds, GanttTaskPermissions.Dependencies), LinkAsync);
        Add(registry, GanttCommands.Unlink, ["Ctrl+Shift+F2"], x => !ReadOnly && !ByResource && Gantt.CanChangeDependencies && Any(x) && AllAllow(x.Selection.TaskIds, GanttTaskPermissions.Dependencies), UnlinkAsync);
        Add(registry, GanttCommands.SetAuto, ["Ctrl+Shift+A"], CanSetMode, x => SetModeAsync(x, GanttTaskMode.Auto), x => HasMode(x, GanttTaskMode.Auto));
        Add(registry, GanttCommands.SetManual, ["Ctrl+Shift+M"], CanSetMode, x => SetModeAsync(x, GanttTaskMode.Manual), x => HasMode(x, GanttTaskMode.Manual));
        Add(registry, GanttCommands.Expand, ["Alt+Shift+Plus"], x => Groups(x).Any(collapsed.Contains), x => ToggleGroupsAsync(Groups(x), false));
        Add(registry, GanttCommands.Collapse, ["Alt+Shift+Minus"], x => Groups(x).Any(id => !collapsed.Contains(id)), x => ToggleGroupsAsync(Groups(x), true));
        Add(registry, GanttCommands.ExpandAll, ["Alt+Shift+Multiply"], _ => ByResource ? !collapsedResources.IsEmpty : Grouped ? !collapsedGroups.IsEmpty : !collapsed.IsEmpty, _ => ByResource ? SetCollapsedResourcesAsync([]) : Grouped ? SetCollapsedGroupsAsync([]) : SetCollapsedAsync([]));
        Add(registry, GanttCommands.CollapseAll, [], _ => ByResource ? ResourceParents().Any() : Grouped ? groups!.Names.Any() : Gantt.Snapshot.HasGroups, _ => ByResource ? SetCollapsedResourcesAsync(ResourceParents()) : Grouped ? SetCollapsedGroupsAsync(groups!.Names) : SetCollapsedAsync([.. AllGroups()]));
        Add(registry, GanttCommands.ExpandToLevel, [], _ => ByResource ? ResourceParents().Any() : Grouped ? groups!.Names.Any() : Gantt.Snapshot.HasGroups, x => ByResource ? SetCollapsedResourcesAsync(ResourceParents().Where(id => ResourceLevel(id) + 1 >= LevelOf(x))) : Grouped ? SetCollapsedGroupsAsync(LevelOf(x) > 1 ? [] : groups!.Names) : SetCollapsedAsync([.. AllGroups().Where(id => Gantt.Snapshot.GetLevel(id) + 1 >= LevelOf(x))]));
        Add(registry, GanttCommands.TaskInformation, ["Shift+F2"], x => x.Selection.TaskIds.Count == 1, static _ => Task.CompletedTask, requiresReplacement: true);
        Add(registry, GanttCommands.MoveEarlier, ["Alt+ArrowLeft"], x => CanNudge(x, false), x => NudgeAsync(x, GanttOperation.Move, Step(-1)));
        Add(registry, GanttCommands.MoveLater, ["Alt+ArrowRight"], x => CanNudge(x, false), x => NudgeAsync(x, GanttOperation.Move, Step(1)));
        Add(registry, GanttCommands.MoveBy, [], x => CanNudge(x, false), x => x.Argument is GanttLag { Unit: not GanttLagUnit.Percent } amount ? NudgeAsync(x, GanttOperation.Move, amount) : Task.CompletedTask);
        Add(registry, GanttCommands.EndEarlier, [], x => CanNudge(x, true), x => NudgeAsync(x, GanttOperation.Finish, Step(-1)));
        Add(registry, GanttCommands.EndLater, [], x => CanNudge(x, true), x => NudgeAsync(x, GanttOperation.Finish, Step(1)));
        Add(registry, GanttCommands.ZoomIn, ["Ctrl+Plus"], _ => ShowsTimeline, _ => PlaceScriptAsync("zoomCommand", GanttCommands.ZoomIn), local: true, places: true);
        Add(registry, GanttCommands.ZoomOut, ["Ctrl+Minus"], _ => ShowsTimeline, _ => PlaceScriptAsync("zoomCommand", GanttCommands.ZoomOut), local: true, places: true);
        Add(registry, GanttCommands.ResetZoom, ["Ctrl+0"], _ => ShowsTimeline, _ => PlaceScriptAsync("zoomCommand", GanttCommands.ResetZoom), local: true, places: true);
        Add(registry, GanttCommands.ZoomToFit, ["Ctrl+Shift+H"], _ => ShowsTimeline && (Gantt.Snapshot.Start is not null), _ => ZoomToFitAsync(), local: true, places: true);
        Add(registry, GanttCommands.ScrollToToday, [], _ => ShowsTimeline, _ => RevealAsync(Hourly ? now : today.ToDateTime(TimeOnly.MinValue), null), places: true);
        Add(registry, GanttCommands.ScrollToTask, [], x => FirstTask(x) is not null, x => FirstTask(x) is { } task ? RevealAsync(task.Start, task.Id) : Task.CompletedTask, places: true);
        Add(registry, GanttCommands.ScrollToFirstBar, [], _ => ShowsTimeline && (Gantt.Snapshot.Start is not null), _ => RevealFirstBarAsync(), places: true);
        Add(registry, GanttCommands.ScrollToStart, [], _ => Gantt.Snapshot.Start is not null, _ => Gantt.Snapshot.Start is { } start ? RevealAsync(start, null) : Task.CompletedTask, places: true);
        Add(registry, GanttCommands.ScrollToEnd, [], _ => Gantt.Snapshot.Finish is not null, _ => Gantt.Snapshot.Finish is { } finish ? RevealAsync(finish, null, true) : Task.CompletedTask, places: true);
        Add(registry, GanttCommands.SelectAll, ["Ctrl+A"], _ => layout.Count > 0, _ => SelectAsync(VisibleTasks()));
        Add(registry, GanttCommands.Reschedule, [], _ => !ReadOnly, _ => WriteAsync(static e => e.Reschedule(), preview: false));
        Add(registry, GanttCommands.EditDependency, [], x => !ByResource && (x.Selection.Dependencies.Count == 1), OpenDependencyAsync);
        Add(registry, GanttCommands.HideColumn, [], x => (ColumnFor(x) is { Visible: true, CanHide: true } column) && (column.Kind != GanttColumnKind.Number), x => SetColumnVisibleAsync(ColumnFor(x), false));
        Add(registry, GanttCommands.ShowColumn, [], x => ColumnFor(x) is { Visible: false }, x => SetColumnVisibleAsync(ColumnFor(x), true));
        Add(registry, GanttCommands.SortAscending, [], x => CanSort(ColumnFor(x)), x => SortAsync(ColumnFor(x)?.Id, GanttSortMode.Ascending), x => IsSortedBy(x, GanttSortMode.Ascending));
        Add(registry, GanttCommands.SortDescending, [], x => CanSort(ColumnFor(x)), x => SortAsync(ColumnFor(x)?.Id, GanttSortMode.Descending), x => IsSortedBy(x, GanttSortMode.Descending));
        Add(registry, GanttCommands.ReapplySort, ["Ctrl+Shift+F3"], _ => (sort is not null) || (groups is not null), _ => ReapplySortAsync());
        Add(registry, GanttCommands.ClearSort, ["Shift+F3"], _ => sort is not null, _ => SortAsync(null, sortMode));
        Add(registry, GanttCommands.FreezeColumns, [], x => ShowsTable && (FrozenAt(x) is > 0 and var count) && (count != frozenColumns), x => FreezeAsync(FrozenAt(x)));
        Add(registry, GanttCommands.UnfreezeColumns, [], _ => ShowsTable && (frozenColumns > LeastFrozen), _ => FreezeAsync(LeastFrozen));
        Add(registry, GanttCommands.TaskPath, [], _ => ShowsTimeline, _ => ToggleTaskPathAsync(), _ => showTaskPath);
        Add(registry, GanttCommands.CriticalPath, [], _ => ShowsTimeline, _ => ToggleCriticalPathAsync(), _ => showCriticalPath);
        Add(registry, GanttCommands.Baseline, [], _ => ShowsTimeline && (baselines.Length > 0), _ => ToggleBaselineAsync(), _ => showBaseline);
        Add(registry, GanttCommands.SaveBaseline, [], _ => !ReadOnly, _ => BaselineSaved.InvokeAsync(Gantt.Snapshot));
        Add(registry, GanttCommands.SaveSelectedBaseline, [], x => !ReadOnly && Any(x), x => BaselineSaved.InvokeAsync(Gantt.Snapshot.UpdateBaseline(FirstBaseline, x.Selection.TaskIds)));
        Add(registry, GanttCommands.ChangePreview, [], _ => !ReadOnly, _ => ToggleChangePreviewAsync(), _ => showChangePreview);
        Add(registry, GanttCommands.ReapplyFilter, ["Ctrl+F3"], _ => taskFilter is not null, _ => ReapplyFilterAsync());
        Add(registry, GanttCommands.ClearFilter, ["F3"], _ => taskFilter is not null, _ => ClearFilterAsync());
        Add(registry, GanttCommands.ResourceView, [], _ => true, _ => ToggleViewModeAsync(), _ => ByResource);
        registry.Refresh();
        registry.Changed += (_, _) => _ = PushCommandsAsync();
        return registry;
    }

    private void Add(
        GanttCommandRegistry registry,
        string name,
        IReadOnlyList<string> keys,
        Func<GanttCommandContext, bool> canExecute,
        Func<GanttCommandContext, Task> execute,
        Func<GanttCommandContext, bool>? isChecked = null,
        bool local = false,
        bool places = false,
        bool requiresReplacement = false)
    {
        registry.Register(new GanttCommand
        {
            Name = name,
            Keys = keys,
            CanExecute = requiresReplacement ? x => (registry[name].Replacement is not null) && canExecute(x) : canExecute,
            GetIsChecked = isChecked,
            Execute = execute,
            Local = local,
            Places = places,
            DefaultName = CommandName
        });
    }

    private string CommandName(string name) => Gantt.EffectiveOptions.CommandName(name, CultureInfo.CurrentUICulture);

    private async Task PushCommandsAsync()
    {
        if (controller is null)
        {
            return;
        }

        var list = ScriptCommands();
        var sent = sentCommands ?? [];
        sentCommands = list;
        if (!sent.Select(static x => x.Name).SequenceEqual(list.Select(static x => x.Name), StringComparer.Ordinal))
        {
            await RunScriptAsync("setCommands", ScriptJson.ToElement(list)).ConfigureAwait(true);
            return;
        }

        List<ScriptCommand> changed = [.. list.Where((x, i) => !IsSame(sent[i], x))];
        if (changed.Count > 0)
        {
            await RunScriptAsync("changeCommands", ScriptJson.ToElement(changed)).ConfigureAwait(true);
        }
    }

    private static bool IsSame(ScriptCommand x, ScriptCommand y) =>
        (x.Enabled == y.Enabled) && (x.Local == y.Local) && x.Keys.SequenceEqual(y.Keys, StringComparer.Ordinal);

    private List<ScriptCommand> ScriptCommands()
    {
        var list = new List<ScriptCommand>(Commands.All.Count);
        foreach (var command in Commands.All)
        {
            list.Add(new ScriptCommand(command.Name, command.Keys, command.IsEnabled, command.RunsLocally));
        }

        return list;
    }

    private List<string> Ordered(IEnumerable<string> ids)
    {
        var current = Gantt.Snapshot;
        return [.. ids.Where(current.Contains).Distinct(StringComparer.Ordinal).OrderBy(current.RowOf)];
    }

    private List<string> InView(List<string> ids) => (sort is null) && !Grouped ? ids : [.. ids.OrderBy(layout.AnchorOf)];

    private List<string> Roots(GanttCommandContext context) => Roots(context.Selection.TaskIds);

    private List<string> Roots(IEnumerable<string> taskIds)
    {
        var current = Gantt.Snapshot;
        var chosen = new HashSet<string>(taskIds, StringComparer.Ordinal);
        return [.. Ordered(chosen).Where(id => !current.GetAncestors(id).Any(x => chosen.Contains(x.Id)))];
    }

    private IEnumerable<string> Family(string id) => [id, .. Gantt.Snapshot.GetDescendants(id).Select(static x => x.Id)];

    private bool AllAllow(IEnumerable<string> ids, GanttTaskPermissions needed) => ids.All(id => Allows(id, needed));

    private bool CanDelete(GanttCommandContext context)
    {
        var selection = context.Selection;
        if (ReadOnly || ((selection.TaskIds.Count == 0) && (selection.Dependencies.Count == 0)))
        {
            return false;
        }

        if (((selection.TaskIds.Count > 0) && !Gantt.CanChangeTasks) || ((selection.Dependencies.Count > 0) && !Gantt.CanChangeDependencies))
        {
            return false;
        }

        return Roots(context).SelectMany(Family).All(id => Allows(id, GanttTaskPermissions.Other)) &&
            selection.Dependencies.All(x => Allows(x.PredecessorId, GanttTaskPermissions.Dependencies) && Allows(x.SuccessorId, GanttTaskPermissions.Dependencies));
    }

    private bool CanInsert()
    {
        var current = Gantt.Snapshot;
        return (Selection.ActiveTaskId is not { } active) || (current.Find(active) is not { } task) || (task.ParentId is not { } parentId) || Allows(parentId, GanttTaskPermissions.Other);
    }

    private bool CanInsertLinked(GanttCommandContext context) =>
        !ReadOnly && !ByResource && Gantt.CanChangeTasks && Gantt.CanChangeDependencies && AllowsType(GanttDependencyType.FinishToStart) && (AnchorOf(context) is { } anchor) && Allows(anchor.Id, GanttTaskPermissions.Dependencies) &&
        ((anchor.ParentId is not { } parentId) || Allows(parentId, GanttTaskPermissions.Other));

    private bool CanArrange(GanttCommandContext context, Func<GanttSnapshot, List<string>, bool> feasible)
    {
        if (ReadOnly || ByResource || Arranged)
        {
            return false;
        }

        var roots = Roots(context);
        return (roots.Count > 0) && roots.SelectMany(Family).All(id => Allows(id, GanttTaskPermissions.Other)) && feasible(Gantt.Snapshot, roots);
    }

    private static bool CanIndent(GanttSnapshot snapshot, string id)
    {
        if ((snapshot.RowOf(id) is not (>= 0 and var row)) || (snapshot.PositionAt(row) is not (> 1 and var position)))
        {
            return false;
        }

        var parent = snapshot.SiblingRowAt(row, position - 1);
        return (snapshot.Tasks[parent].Kind != GanttTaskKind.Milestone) && !Joins(snapshot, parent, row, row + snapshot.SizeAt(row)) && !FinishBoundInto(snapshot, parent);
    }

    private static bool CanOutdent(GanttSnapshot snapshot, string id)
    {
        if ((snapshot.RowOf(id) is not (>= 0 and var row)) || (snapshot.ParentAt(row) is not (>= 0 and var parent)))
        {
            return false;
        }

        var first = row + snapshot.SizeAt(row);
        var end = parent + snapshot.SizeAt(parent);
        return (first == end) || ((snapshot.Tasks[row].Kind != GanttTaskKind.Milestone) && !Joins(snapshot, row, first, end) && !FinishBoundInto(snapshot, row));
    }

    private static bool Joins(GanttSnapshot snapshot, int row, int first, int end)
    {
        foreach (var link in snapshot.IncomingAt(row))
        {
            if ((snapshot.RowOf(link.From) is var from) && (from >= first) && (from < end))
            {
                return true;
            }
        }

        foreach (var link in snapshot.OutgoingAt(row))
        {
            if ((snapshot.RowOf(link.To) is var to) && (to >= first) && (to < end))
            {
                return true;
            }
        }

        return false;
    }

    private static bool FinishBoundInto(GanttSnapshot snapshot, int row)
    {
        if (snapshot.SizeAt(row) > 1)
        {
            return false;
        }

        foreach (var link in snapshot.IncomingAt(row))
        {
            if (SnapshotEditor.IsFinishBound(link.Dependency.Type))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> Swappable(GanttSnapshot snapshot, List<string> roots, bool down)
    {
        var held = -1;
        for (var i = 0; i < roots.Count; i++)
        {
            var id = roots[down ? roots.Count - 1 - i : i];
            var row = snapshot.RowOf(id);
            var position = snapshot.PositionAt(row) + (down ? 1 : -1);
            if ((position < 1) || (position > snapshot.SiblingCountAt(row)) || (snapshot.SiblingRowAt(row, position) == held))
            {
                held = row;
            }
            else
            {
                yield return id;
            }
        }
    }

    private Task SwapAsync(GanttCommandContext context, bool down) =>
        WriteAsync(editor =>
        {
            List<string> ids = [.. Swappable(Gantt.Snapshot, Roots(context), down)];
            KeepLinks(editor, ids, () =>
            {
                foreach (var id in ids)
                {
                    if (down)
                    {
                        editor.MoveDown(id);
                    }
                    else
                    {
                        editor.MoveUp(id);
                    }
                }

                return ids;
            });
        });

    private async Task ArrangeAsync(GanttCommandContext context, Action<SnapshotEditor, string> arrange, Func<GanttSnapshot, string, bool> feasible, bool reverse)
    {
        var roots = Roots(context);
        if (reverse)
        {
            roots.Reverse();
        }

        GanttReason? refusal = null;
        await WriteAsync(editor =>
        {
            foreach (var id in roots)
            {
                try
                {
                    arrange(editor, id);
                }
                catch (GanttException ex)
                {
                    refusal ??= ex.Reason;
                }
            }
        }, feasible: () => roots.Any(id => feasible(Gantt.Snapshot, id))).ConfigureAwait(true);
        if (refusal is not null)
        {
            await RunScriptAsync("showReason", Gantt.EffectiveOptions.Localize(refusal).Message).ConfigureAwait(true);
        }
    }

    private Task LinkAsync(GanttCommandContext context)
    {
        var ids = InView(Ordered(context.Selection.TaskIds));
        return WriteAsync(editor =>
        {
            for (var i = 1; i < ids.Count; i++)
            {
                try
                {
                    editor.AddDependency(new GanttDependency { PredecessorId = ids[i - 1], SuccessorId = ids[i] });
                }
                catch (GanttException)
                {
                }
            }
        });
    }

    private Task UnlinkAsync(GanttCommandContext context)
    {
        var ids = new HashSet<string>(context.Selection.TaskIds, StringComparer.Ordinal);
        var current = Gantt.Snapshot;
        var keys = current.Dependencies
            .Where(x => ids.Count == 1 ? ids.Contains(x.PredecessorId) || ids.Contains(x.SuccessorId) : ids.Contains(x.PredecessorId) && ids.Contains(x.SuccessorId))
            .Select(static x => x.Key)
            .ToList();
        return WriteAsync(editor =>
        {
            foreach (var key in keys)
            {
                editor.RemoveDependency(key);
            }
        });
    }

    private bool CanSetMode(GanttCommandContext context) => !ReadOnly && Any(context) && AllAllow(context.Selection.TaskIds, GanttTaskPermissions.Other);

    private bool HasMode(GanttCommandContext context, GanttTaskMode mode) =>
        Any(context) && context.Selection.TaskIds.All(id => Gantt.Snapshot.Find(id)?.Mode == mode);

    private Task SetModeAsync(GanttCommandContext context, GanttTaskMode mode)
    {
        var ids = Ordered(context.Selection.TaskIds);
        return WriteAsync(editor =>
        {
            foreach (var id in ids)
            {
                if (editor.Find(id) is { } task)
                {
                    editor.ReplaceTask(task with { Mode = mode });
                }
            }
        });
    }

    private List<string> Groups(GanttCommandContext context) => [.. context.Selection.TaskIds.Where(Gantt.Snapshot.HasChildren)];

    private IEnumerable<string> AllGroups()
    {
        var current = Gantt.Snapshot;
        return current.Tasks.Where(x => current.HasChildren(x.Id)).Select(static x => x.Id);
    }

    private IEnumerable<string> ResourceParents()
    {
        var current = Gantt.Snapshot;
        return current.Resources.Where(x => current.HasChildResources(x.Id) || current.HasAssignedRows(x.Id)).Select(static x => x.Id);
    }

    private int ResourceLevel(string id)
    {
        var current = Gantt.Snapshot;
        var level = 0;
        while ((current.FindResource(id)?.ParentId is { } parentId) && (current.FindResource(parentId) is not null) && (level < current.Resources.Length))
        {
            id = parentId;
            level++;
        }

        return level;
    }

    private static int LevelOf(GanttCommandContext context) => context.Argument is int level ? Math.Clamp(level, 1, 9) : 1;

    private Task ToggleGroupsAsync(IEnumerable<string> ids, bool collapse) =>
        SetCollapsedAsync(collapse ? collapsed.Union(ids) : collapsed.Except(ids));

    private async Task SetCollapsedAsync(IEnumerable<string> ids)
    {
        var next = ids.ToImmutableHashSet(StringComparer.Ordinal);
        if (next.SetEquals(collapsed))
        {
            return;
        }

        collapsed = next;
        StateHasChanged();
        await NotifyCollapsedAsync().ConfigureAwait(true);
        Prepare();
        await PruneSelectionAsync().ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task SetCollapsedResourcesAsync(IEnumerable<string> ids)
    {
        var next = ids.ToImmutableHashSet(StringComparer.Ordinal);
        if (next.SetEquals(collapsedResources))
        {
            return;
        }

        collapsedResources = next;
        StateHasChanged();
        await NotifyCollapsedResourcesAsync().ConfigureAwait(true);
        Prepare();
        await PruneSelectionAsync().ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private bool CanNudge(GanttCommandContext context, bool finish)
    {
        if (ReadOnly || !Any(context))
        {
            return false;
        }

        var current = Gantt.Snapshot;
        var roots = Roots(context);
        if (finish && roots.Any(id => current.HasChildren(id) || (current.Find(id)!.Kind == GanttTaskKind.Milestone)))
        {
            return false;
        }

        return roots.SelectMany(Family).All(id => Allows(id, GanttTaskPermissions.Dates));
    }

    private GanttLag Step(int count) => new(count, Hourly ? GanttLagUnit.WorkingHours : GanttLagUnit.WorkingDays);

    private async Task NudgeAsync(GanttCommandContext context, GanttOperation operation, GanttLag amount)
    {
        var roots = Roots(context);
        var result = await CommitAsync(
            operation,
            Int32.MaxValue,
            null,
            false,
            () =>
            {
                var current = Gantt.Snapshot;
                var reason = roots.All(current.Contains) ? null : Reason(GanttReasonKind.Changed);
                return Plan(reason, editor =>
                {
                    foreach (var id in roots)
                    {
                        if (operation == GanttOperation.Move)
                        {
                            editor.Shift(id, amount);
                            continue;
                        }

                        var task = editor.Find(id)!;
                        var work = editor.WorkOf(task, false);
                        var finish = ScheduleRules.Advance(work, task.Finish, amount, TimeSide.Finish);
                        if (work.Compare(finish, task.Start) > 0)
                        {
                            editor.SetDates(id, task.Start, finish);
                        }
                    }
                }, date: current.Find(roots[0]) is { } first ? Dates.StartDay(first) : null, correction: operation, taskIds: roots);
            },
            async changes =>
            {
                var args = new GanttTaskChangingEventArgs(operation, roots, changes);
                await TaskChanging.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskChanged.InvokeAsync(new GanttTaskChangedEventArgs(operation, roots, changes))).ConfigureAwait(true);
        await ShowRejectionAsync(result).ConfigureAwait(true);
    }

    private GanttTask? FirstTask(GanttCommandContext context) =>
        Ordered(context.Selection.TaskIds).Select(Gantt.Snapshot.Find).FirstOrDefault(static x => x is not null);

    private Task RevealAsync(DateTime time, string? taskId, bool end = false)
    {
        Prepare();
        return PlaceScriptAsync("reveal", end ? Place.EndDay(time) : Place.StartDay(time), taskId is null ? -1 : layout.AnchorOf(taskId), end, placeStamp);
    }

    private Task ZoomToFitAsync()
    {
        var (start, finish) = (ProjectValue(false), ProjectValue(true));
        return Hourly
            ? PlaceScriptAsync("zoomToFit", (double)start / TimeSpan.MinutesPerDay, (double)finish / TimeSpan.MinutesPerDay, placeStamp)
            : PlaceScriptAsync("zoomToFit", (double)start, (double)finish + 1, placeStamp);
    }

    private async Task PlaceScriptAsync(string method, params object?[] arguments)
    {
        var pushed = PushStateAsync();
        await RunScriptAsync(method, arguments).ConfigureAwait(true);
        await pushed.ConfigureAwait(true);
    }

    private async Task RevealFirstBarAsync()
    {
        if ((controller is { } current) && (await VisibleUnitsAsync(current).ConfigureAwait(true) is [var first, var last]) && (FirstBar(first, last) is { } task))
        {
            await RevealAsync(task.Start, null).ConfigureAwait(true);
        }
    }

    private static async Task<int[]> VisibleUnitsAsync(IJSObjectReference current)
    {
        try
        {
            return await current.InvokeAsync<int[]>("visibleUnits").ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
            return [];
        }
    }

    private GanttTask? FirstBar(int first, int last)
    {
        var tasks = layout.Snapshot.Tasks;
        for (var index = layout.IndexAtUnit(first); (index < layout.Count) && (layout.Top(index) < last); index++)
        {
            if (layout[index] >= 0)
            {
                return tasks[layout[index]];
            }

            var shown = first - layout.Top(index);
            var found = layout.LanesAt(index).Where(x => x.Lane >= shown).Select(x => tasks[x.Row]).FirstOrDefault();
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private List<string> VisibleTasks()
    {
        var list = new List<string>(layout.Count);
        for (var i = 0; i < layout.Count; i++)
        {
            if (layout[i] >= 0)
            {
                list.Add(snapshot.Tasks[layout[i]].Id);
            }

            foreach (var (row, _) in layout.LanesAt(i))
            {
                list.Add(snapshot.Tasks[row].Id);
            }
        }

        return list;
    }

    private async Task RestoreAsync(bool undo)
    {
        IReadOnlyCollection<string>? targets = null;
        await WriteCoreAsync(() => targets = undo ? Gantt.UndoStep() : Gantt.RedoStep()).ConfigureAwait(true);
        if (targets is not null)
        {
            Prepare();
            await SelectAsync(targets.Where(Gantt.Snapshot.Contains)).ConfigureAwait(true);
        }
    }

    private async Task WriteAsync(Action<SnapshotEditor> edit, Func<bool>? feasible = null, bool preview = true)
    {
        GanttReason? refusal = null;
        await WriteCoreAsync(async () =>
        {
            if (!(feasible?.Invoke() ?? true))
            {
                return;
            }

            var planned = preview && showChangePreview ? Plan(null, edit) : null;
            if ((planned is null) || !Previews(planned))
            {
                Gantt.Write(null, GanttChangeOrigin.User, edit);
                return;
            }

            if (await PreviewAsync(planned, () => Plan(null, edit)).ConfigureAwait(true) is not { } confirmed)
            {
                return;
            }

            refusal = confirmed.Rejection;
            if (refusal is null)
            {
                Gantt.Apply(confirmed.Preview!, null, GanttChangeOrigin.User);
            }
        }).ConfigureAwait(true);
        if (refusal is not null)
        {
            await RejectCommandAsync(refusal).ConfigureAwait(true);
        }
    }

    private Task WriteCoreAsync(Action write) =>
        WriteCoreAsync(() =>
        {
            write();
            return Task.CompletedTask;
        });

    private async Task WriteCoreAsync(Func<Task> write)
    {
        var turn = await EnterGateAsync().ConfigureAwait(true);
        turn?.Begin();
        try
        {
            if (!IsDisposed)
            {
                await write().ConfigureAwait(true);
            }
        }
        finally
        {
            turn?.End();
        }

        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private Task InsertAsync(GanttCommandContext context)
    {
        var current = Gantt.Snapshot;
        var anchor = AnchorOf(context);
        var above = anchor is null ? LastShownTask(current) : ShownTaskAbove(current, anchor.Id);
        var day = current.AddWorkingDays((above ?? anchor) is { } near ? Dates.StartDay(near) : today, 0);
        var task = new GanttTask
        {
            Name = string.Empty,
            Start = current.Work.DayStart(day),
            Finish = current.Work.DayEnd(day),
            ParentId = anchor is not null ? anchor.ParentId : AddedParent(current)
        };
        return AddAsync(id => Plan(null, editor => AddLinked(editor, task with { Id = id }, anchor?.Id), correction: GanttOperation.Command));
    }

    private Task InsertLinkedAsync(GanttCommandContext context, bool successor) =>
        AnchorOf(context) is { } anchor ? AddAsync(id => PlanInsertLinked(id, anchor.Id, successor)) : Task.CompletedTask;

    private CommitPlan PlanInsertLinked(string id, string anchorId, bool successor)
    {
        var current = Gantt.Snapshot;
        if (current.Find(anchorId) is not { } anchor)
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        return Plan(
            null,
            editor =>
            {
                var work = current.Work;
                var start = successor ? work.Snap(anchor.Finish, TimeSide.Start) : work.AddDays(anchor.Start, -1, TimeSide.Start);
                var task = new GanttTask { Id = id, Name = string.Empty, Start = start, Finish = ScheduleRules.FinishFrom(work, start, 1), ParentId = anchor.ParentId };
                AddLinked(editor, task, successor ? NextSibling(current, anchor) : anchorId);
                var dependency = new GanttDependency { PredecessorId = successor ? anchorId : id, SuccessorId = successor ? id : anchorId };
                if (editor.FindDependency(dependency.Key) is null)
                {
                    editor.AddDependency(dependency);
                }
            },
            date: Dates.Day(successor ? anchor.Finish : anchor.Start),
            correction: GanttOperation.Command);
    }

    private string? NextSibling(GanttSnapshot current, GanttTask task) => FirstUnmoved(Siblings(current, task.ParentId), task.Id, []);

    private GanttTask? AnchorOf(GanttCommandContext context)
    {
        var current = Gantt.Snapshot;
        return (context.Selection.ActiveTaskId is { } active) && (current.Find(active) is { } task) ? task : Ordered(context.Selection.TaskIds).FirstOrDefault() is { } first ? current.Find(first) : null;
    }

    private async Task AddAsync(Func<string, CommitPlan> plan)
    {
        string id;
        try
        {
            id = Gantt.NewTaskId();
        }
        catch (GanttException ex) when (ex.Reason is { } reason)
        {
            await RejectCommandAsync(reason).ConfigureAwait(true);
            return;
        }

        GanttReason? refusal = null;
        await WriteCoreAsync(async () =>
        {
            var planned = plan(id);
            if (Previews(planned))
            {
                if (await PreviewAsync(planned, () => plan(id)).ConfigureAwait(true) is not { } confirmed)
                {
                    return;
                }

                planned = confirmed;
            }

            refusal = planned.Rejection;
            if (refusal is null)
            {
                Gantt.Apply(planned.Preview!, null, GanttChangeOrigin.User);
            }
        }).ConfigureAwait(true);
        if (refusal is not null)
        {
            await RejectCommandAsync(refusal).ConfigureAwait(true);
            return;
        }

        if (Gantt.Snapshot.Contains(id))
        {
            Prepare();
            await SetSelectionAsync(new GanttSelection { TaskIds = [id], ActiveTaskId = id, ActiveColumnId = NameColumnId() }).ConfigureAwait(true);
            await PushSelectionAsync().ConfigureAwait(true);
        }
    }

    private Task RejectCommandAsync(GanttReason reason) => RejectAsync(GanttOperation.Command, reason);

    private async Task RejectAsync(GanttOperation operation, GanttReason reason)
    {
        var localized = Gantt.EffectiveOptions.Localize(reason);
        await CommitRejected.InvokeAsync(new GanttCommitRejectedEventArgs(operation, localized)).ConfigureAwait(true);
        await ShowRejectionAsync(new ScriptCommitResult(false, Gantt.Snapshot.Version, localized.Message, rejections)).ConfigureAwait(true);
    }

    private string? NameColumnId() => viewColumns.Shown.FirstOrDefault(static x => x.Kind == GanttColumnKind.Name)?.Id;

    private async Task DeleteAsync(GanttCommandContext context)
    {
        var result = await CommitDeleteAsync(Roots(context), [.. context.Selection.Dependencies]).ConfigureAwait(true);
        await ShowRejectionAsync(result).ConfigureAwait(true);
    }

    private Task<ScriptCommitResult> CommitDeleteAsync(List<string> taskIds, List<GanttDependencyKey> keys) =>
        CommitAsync(
            GanttOperation.Delete,
            Int32.MaxValue,
            null,
            false,
            () =>
            {
                var current = Gantt.Snapshot;
                var reason = taskIds.All(current.Contains) && keys.All(x => current.FindDependency(x.PredecessorId, x.SuccessorId) is not null) ? null : Reason(GanttReasonKind.Changed);
                return Plan(reason, editor =>
                {
                    foreach (var key in keys)
                    {
                        if (editor.FindDependency(key) is not null)
                        {
                            editor.RemoveDependency(key);
                        }
                    }

                    if (taskIds.Count > 0)
                    {
                        KeepLinks(editor, taskIds, () =>
                        {
                            editor.DeleteTasks(taskIds);
                            return [];
                        });
                    }
                });
            },
            async changes =>
            {
                var args = new GanttDeletingEventArgs(taskIds, keys, changes);
                await Deleting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Deleted.InvokeAsync(new GanttDeletedEventArgs(taskIds, keys, changes)));

    private async Task CopyAsync(GanttCommandContext context)
    {
        var ids = Ordered(context.Selection.TaskIds);
        clip = TaskClipboard.Copy(Gantt.Snapshot, ids);
        await RunScriptAsync("writeClipboard", ClipboardText(InView(ids))).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task CutAsync(GanttCommandContext context)
    {
        await CopyAsync(context).ConfigureAwait(true);
        await DeleteAsync(context).ConfigureAwait(true);
    }

    private async Task PasteAsync(GanttCommandContext context)
    {
        if (clip is not { } source)
        {
            return;
        }

        List<string>? added = null;
        var anchor = AnchorOf(context);
        var before = anchor?.Id;
        var parentId = anchor is not null ? anchor.ParentId : AddedParent(Gantt.Snapshot);
        var result = await CommitAsync(
            GanttOperation.Paste,
            Int32.MaxValue,
            null,
            false,
            () => Plan(
                (parentId is not null) && !Allows(parentId, GanttTaskPermissions.Other) ? Reason(GanttReasonKind.NotAllowed) : null,
                editor => KeepLinks(editor, [], () => added = TaskClipboard.Paste(editor, source, parentId, before, Gantt.NewTaskId)),
                correction: GanttOperation.Paste),
            async changes =>
            {
                var args = new GanttPastingEventArgs([.. added!.Select(id => changes.After.Find(id)!)], changes);
                await Pasting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Pasted.InvokeAsync(new GanttPastedEventArgs([.. added!.Select(id => changes.After.Find(id)!)], changes))).ConfigureAwait(true);
        if (result.Accepted && (added is not null))
        {
            Prepare();
            await SelectAsync(added).ConfigureAwait(true);
        }

        await ShowRejectionAsync(result).ConfigureAwait(true);
    }

    private string ClipboardText(List<string> ids)
    {
        var builder = new StringBuilder();
        foreach (var id in ids)
        {
            var row = layout.IndexOf(id) is var index and >= 0 ? TableRow(index) : snapshot.RowOf(id) is var taskRow and >= 0 ? TaskTableRow(taskRow) : null;
            if (row is not null)
            {
                var first = true;
                foreach (var column in viewColumns.Shown)
                {
                    if (column.Kind == GanttColumnKind.Number)
                    {
                        continue;
                    }

                    if (!first)
                    {
                        builder.Append('\t');
                    }

                    first = false;
                    builder.Append(CellText(row, column.Kind));
                }

                builder.Append("\r\n");
            }
        }

        return builder.ToString();
    }

    private string CellText(TableRowData row, GanttColumnKind kind) => kind switch
    {
        GanttColumnKind.Name => row.Name,
        GanttColumnKind.Duration => row.Duration,
        GanttColumnKind.Start => row.Start,
        GanttColumnKind.Finish => row.Finish,
        GanttColumnKind.Predecessors => row.Task is { } task ? PredecessorsText(task) : string.Empty,
        GanttColumnKind.Resources => row.Resources,
        GanttColumnKind.Progress => row.Progress.ToString(CultureInfo.InvariantCulture) + "%",
        GanttColumnKind.Mode => Gantt.EffectiveOptions.ModeName(row.Mode, uiCulture),
        GanttColumnKind.Notes => row.Notes,
        GanttColumnKind.Slack => row.Slack,
        GanttColumnKind.BaselineStart => row.BaselineStart,
        GanttColumnKind.BaselineFinish => row.BaselineFinish,
        GanttColumnKind.StartVariance => row.StartVariance,
        GanttColumnKind.FinishVariance => row.FinishVariance,
        GanttColumnKind.Deadline => row.Deadline,
        GanttColumnKind.Constraint => row.Constraint,
        GanttColumnKind.ConstraintDate => row.ConstraintDate,
        GanttColumnKind.Calendar => row.Calendar,
        GanttColumnKind.IgnoreResourceCalendars => row.IgnoreResourceCalendars,
        _ => string.Empty
    };

    private async Task OpenDependencyAsync(GanttCommandContext context)
    {
        var key = context.Selection.Dependencies[0];
        var current = Gantt.Snapshot;
        if (current.FindDependency(key.PredecessorId, key.SuccessorId) is not { } dependency)
        {
            return;
        }

        var info = new ScriptDependency(
            key.PredecessorId,
            key.SuccessorId,
            TaskLabel(current, key.PredecessorId),
            TaskLabel(current, key.SuccessorId),
            (int)dependency.Type,
            dependency.Lag.Value == 0 ? "0" : TextFormats.Lag(dependency.Lag, language));
        await RunScriptAsync("openDependency", ScriptJson.ToElement(info)).ConfigureAwait(true);
    }

    private string TaskLabel(GanttSnapshot current, string id) =>
        TextFormats.Number(current, id, TaskNumbers) + " " + (current.Find(id)?.Name ?? string.Empty);

    private GanttColumn? ColumnFor(GanttCommandContext context)
    {
        var id = context.Argument as string ?? context.Selection.ActiveColumnId;
        return id is null ? null : columns.FirstOrDefault(x => String.Equals(x.Id, id, StringComparison.Ordinal));
    }

    private async Task SetColumnVisibleAsync(GanttColumn? column, bool visible)
    {
        if (column is null)
        {
            return;
        }

        columns = [.. columns.Select(x => ReferenceEquals(x, column) ? x with { Visible = visible } : x)];
        StateHasChanged();
        await NotifyColumnsAsync().ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task ToggleTaskPathAsync()
    {
        showTaskPath = !showTaskPath;
        if (IsBound(ShowTaskPathChanged, nameof(ShowTaskPath)))
        {
            taskPathParameter = showTaskPath;
        }

        StateHasChanged();
        await NotifyAsync(ShowTaskPathChanged, showTaskPath).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task ToggleCriticalPathAsync()
    {
        showCriticalPath = !showCriticalPath;
        if (IsBound(ShowCriticalPathChanged, nameof(ShowCriticalPath)))
        {
            criticalPathParameter = showCriticalPath;
        }

        StateHasChanged();
        await NotifyAsync(ShowCriticalPathChanged, showCriticalPath).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task ToggleViewModeAsync()
    {
        HoldAnchor();
        viewMode = ByResource ? GanttViewMode.Tasks : GanttViewMode.Resources;
        if (IsBound(ViewModeChanged, nameof(ViewMode)))
        {
            viewModeParameter = viewMode;
        }

        StateHasChanged();
        await NotifyAsync(ViewModeChanged, viewMode).ConfigureAwait(true);
        Prepare();
        await PruneSelectionAsync().ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task ToggleBaselineAsync()
    {
        showBaseline = !showBaseline;
        if (IsBound(ShowBaselineChanged, nameof(ShowBaseline)))
        {
            baselineShownParameter = showBaseline;
        }

        StateHasChanged();
        await NotifyAsync(ShowBaselineChanged, showBaseline).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task ToggleChangePreviewAsync()
    {
        showChangePreview = !showChangePreview;
        if (IsBound(ShowChangePreviewChanged, nameof(ShowChangePreview)))
        {
            changePreviewParameter = showChangePreview;
        }

        await NotifyAsync(ShowChangePreviewChanged, showChangePreview).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private Task ShowRejectionAsync(ScriptCommitResult result) =>
        result.Reason is { } reason ? RunScriptAsync("showReason", reason) : Task.CompletedTask;
}
