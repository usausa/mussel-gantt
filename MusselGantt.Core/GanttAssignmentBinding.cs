namespace MusselGantt;

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttAssignmentBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IAssignmentSide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly string listName;

    private readonly Func<IList<TItem>?> source;

    private readonly Dictionary<string, List<TItem>> byTask = new(StringComparer.Ordinal);

    private readonly Dictionary<TItem, (string Task, string Resource)> pairs = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<TItem> dirty = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<string> names = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttTask, TItem[]> remembered = [];

    private List<(TItem Item, string Task, string Resource)> loaded = [];

    private List<(TItem Item, string Task, string Resource)>? backup;

    private IList<TItem>? loadedList;

    private IList<TItem>? list;

    private INotifyCollectionChanged? observed;

    private bool membership;

    private bool all;

    private BoundId<TItem>? task;

    private BoundId<TItem>? resource;

    private BoundSlot<TItem, int>? units;

    internal GanttAssignmentBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
    {
        this.hub = hub;
        this.listName = listName;
        this.source = source;
    }

    public Func<TItem>? Create { get; set; }

    string IBindingSide.ListName => listName;

    bool IBindingSide.ListReplaced => !ReferenceEquals(list, source());

    bool IBindingSide.CanChangeItems => CanChangeItems;

    bool IBindingSide.IsDirty => membership || all || (dirty.Count > 0);

    private bool CanChangeItems => list is { IsReadOnly: false };

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, string?>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, int>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, long>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, Guid>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, string?>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, int>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, long>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, Guid>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Units(Expression<Func<TItem, int>> property) => Set(out units, BoundSlot<TItem, int>.Of(property));

    internal void Validate()
    {
        if ((task is null) || (resource is null))
        {
            throw new InvalidOperationException("The assignments need the properties of Task and Resource.");
        }

        BindingItems.RequireConstructor(Create);
        names.Add(task.Name);
        names.Add(resource.Name);
        if (units is not null)
        {
            names.Add(units.Name);
        }
    }

    Dictionary<string, List<GanttAssignment>> IAssignmentSide.Read(GanttSnapshot current)
    {
        var next = source();
        var read = new List<(TItem Item, string Task, string Resource)>();
        var result = new Dictionary<string, List<GanttAssignment>>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in next ?? [])
        {
            var (taskId, resourceId) = ReadPair(item, index);
            if (!result.TryGetValue(taskId, out var resources))
            {
                resources = [];
                result[taskId] = resources;
            }

            resources.Add(new GanttAssignment(resourceId, ReadUnits(item, current.Find(taskId), resourceId)));
            read.Add((item, taskId, resourceId));
            index++;
        }

        loaded = read;
        loadedList = next;
        return result;
    }

    BindingRefusal? IBindingSide.Check(GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        foreach (var taskId in Affected(changes.Tasks.Added, changes.Tasks.Deleted, changes.Tasks.Updated.Where(static x => (x.Value & GanttChangeParts.Assignments) != 0).Select(static x => x.Key)))
        {
            var old = before.Find(taskId)?.Assignments.Select(static x => x.ResourceId).ToArray() ?? [];
            var now = after.Find(taskId)?.Assignments.Select(static x => x.ResourceId).ToArray() ?? [];
            if (!CanChangeItems && !old.ToHashSet(StringComparer.Ordinal).SetEquals(now))
            {
                return BindingRefusal.ReadOnly("assignments");
            }

            foreach (var resourceId in now.Except(old, StringComparer.Ordinal))
            {
                if (!task!.CanHold(taskId))
                {
                    return BindingRefusal.Id(taskId, task.Name);
                }

                if (!resource!.CanHold(resourceId))
                {
                    return BindingRefusal.Id(resourceId, resource.Name);
                }
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) => !task!.CanHold(taskId) ? BindingRefusal.Id(taskId, task.Name) : null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) => !resource!.CanHold(resourceId) ? BindingRefusal.Id(resourceId, resource.Name) : null;

    void IBindingSide.Rebind(GanttSnapshot snapshot)
    {
        membership = false;
        all = false;
        list = loadedList;
        loadedList = null;
        Observe(list);
        Retrack(loaded);
        foreach (var (taskId, items) in byTask)
        {
            remembered.AddOrUpdate(snapshot.Find(taskId)!, [.. items]);
        }

        loaded = [];
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var taskId in Affected(e.AddedTasks, e.DeletedTasks, e.UpdatedTasks.Where(x => (e.GetTaskChanges(x) & GanttChangeParts.Assignments) != 0)))
        {
            if (e.After.Find(taskId) is { } current)
            {
                Reconcile(current);
            }
            else if (byTask.Remove(taskId, out var items))
            {
                foreach (var item in items)
                {
                    Forget(item);
                    if (CanChangeItems)
                    {
                        BindingItems.Remove(list!, item);
                    }
                }
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        if (!byTask.Remove(change.OldId, out var items))
        {
            return;
        }

        byTask[change.NewId] = items;
        foreach (var item in items)
        {
            pairs[item] = (change.NewId, pairs[item].Resource);
            if (String.Equals(task!.Read(item), change.OldId, StringComparison.Ordinal))
            {
                task.Write(item, change.NewId);
            }
        }

        remembered.AddOrUpdate(after.Find(change.NewId)!, [.. items]);
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
        foreach (var (item, (taskId, resourceId)) in pairs.ToArray())
        {
            if (String.Equals(resourceId, change.OldId, StringComparison.Ordinal))
            {
                pairs[item] = (taskId, change.NewId);
                if (String.Equals(resource!.Read(item), change.OldId, StringComparison.Ordinal))
                {
                    resource.Write(item, change.NewId);
                }

                remembered.AddOrUpdate(after.Find(taskId)!, [.. byTask[taskId]]);
            }
        }
    }

    void IBindingSide.MarkAll() => all = true;

    void IBindingSide.ApplyRenames()
    {
    }

    void IBindingSide.Apply(SnapshotEditor editor)
    {
        var any = membership || all || (dirty.Count > 0);
        membership = false;
        all = false;
        dirty.Clear();
        if (!any)
        {
            return;
        }

        var current = list ?? [];
        var seen = new HashSet<TItem>(ReferenceEqualityComparer.Instance);
        var entries = new List<(TItem Item, string Task, string Resource)>(current.Count);
        for (var i = 0; i < current.Count; i++)
        {
            var item = current[i];
            if (!seen.Add(item))
            {
                throw new GanttException($"The item at {i} in the list of the assignments appears more than once.");
            }

            var (taskId, resourceId) = ReadPair(item, i);
            entries.Add((item, taskId, resourceId));
        }

        var previous = byTask.Keys.ToList();
        backup = [.. byTask.SelectMany(x => x.Value.Select(item => (item, x.Key, pairs[item].Resource)))];
        Retrack(entries);
        foreach (var taskId in previous.Concat(byTask.Keys).Distinct(StringComparer.Ordinal))
        {
            var existing = editor.Find(taskId);
            GanttAssignment[] desired = byTask.TryGetValue(taskId, out var items) ? [.. items.Select(x => new GanttAssignment(pairs[x].Resource, ReadUnits(x, existing, pairs[x].Resource)))] : [];
            if (existing is null)
            {
                if ((desired.Length > 0) && !hub.Gantt.Snapshot.Contains(taskId))
                {
                    throw new GanttException($"The task '{taskId}' does not exist.");
                }

                continue;
            }

            if (!existing.Assignments.AsSpan().SequenceEqual(desired))
            {
                editor.ReplaceTask(existing with { Assignments = [.. desired] });
            }
        }
    }

    void IBindingSide.EndApply(bool applied)
    {
        if (!applied)
        {
            dirty.Clear();
            membership = false;
            all = false;
            if (backup is not null)
            {
                Retrack(backup);
            }
        }

        backup = null;
    }

    void IBindingSide.Detach()
    {
        Retrack([]);
        membership = false;
        all = false;
        backup = null;
        Observe(null);
        list = null;
        loadedList = null;
    }

    private static IEnumerable<string> Affected(IEnumerable<string> added, IEnumerable<string> deleted, IEnumerable<string> updated) =>
        added.Concat(deleted).Concat(updated).Distinct(StringComparer.Ordinal);

    private GanttAssignmentBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

    private static int UnitsIn(GanttTask? task, string resourceId)
    {
        foreach (var assignment in task?.Assignments ?? [])
        {
            if (String.Equals(assignment.ResourceId, resourceId, StringComparison.Ordinal))
            {
                return assignment.Units;
            }
        }

        return 100;
    }

    private int ReadUnits(TItem item, GanttTask? current, string resourceId) => units?.Read(item) ?? UnitsIn(current, resourceId);

    private (string Task, string Resource) ReadPair(TItem item, int index) =>
        (task!.Read(item) ?? throw new GanttException($"The assignment at {index} in the list has no task."),
            resource!.Read(item) ?? throw new GanttException($"The assignment at {index} in the list has no resource."));

    private void Observe(IEnumerable<TItem>? next)
    {
        var notifier = next as INotifyCollectionChanged;
        if (ReferenceEquals(observed, notifier))
        {
            return;
        }

        if (observed is not null)
        {
            observed.CollectionChanged -= OnListChanged;
        }

        observed = notifier;
        if (observed is not null)
        {
            observed.CollectionChanged += OnListChanged;
        }
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (hub.IsWriting)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            hub.RequestReload();
            return;
        }

        membership = true;
        hub.Sync();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (hub.IsWriting || (sender is not TItem item) || !pairs.ContainsKey(item))
        {
            return;
        }

        if (!String.IsNullOrEmpty(e.PropertyName) && !names.Contains(e.PropertyName))
        {
            return;
        }

        dirty.Add(item);
        hub.Sync();
    }

    private void Retrack(List<(TItem Item, string Task, string Resource)> entries)
    {
        foreach (var item in pairs.Keys)
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged -= OnItemChanged;
            }
        }

        byTask.Clear();
        pairs.Clear();
        dirty.Clear();
        foreach (var (item, taskId, resourceId) in entries)
        {
            Track(item, taskId, resourceId);
        }
    }

    private void Track(TItem item, string taskId, string resourceId)
    {
        if (pairs.TryAdd(item, (taskId, resourceId)))
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged += OnItemChanged;
            }
        }
        else
        {
            pairs[item] = (taskId, resourceId);
        }

        if (!byTask.TryGetValue(taskId, out var items))
        {
            items = [];
            byTask[taskId] = items;
        }

        items.Add(item);
    }

    private void Forget(TItem item)
    {
        if (pairs.Remove(item) && (item is INotifyPropertyChanged notifier))
        {
            notifier.PropertyChanged -= OnItemChanged;
        }

        dirty.Remove(item);
    }

    private void Reconcile(GanttTask current)
    {
        var items = byTask.GetValueOrDefault(current.Id) ?? [];
        var desired = current.Assignments.Select(static x => x.ResourceId).ToArray();
        if (items.Select(x => pairs[x].Resource).SequenceEqual(desired, StringComparer.Ordinal) || !CanChangeItems)
        {
            foreach (var item in items)
            {
                units?.Write(item, UnitsIn(current, pairs[item].Resource));
            }

            remembered.AddOrUpdate(current, [.. items]);
            return;
        }

        var kept = new List<TItem>();
        foreach (var item in items)
        {
            if (desired.Contains(pairs[item].Resource, StringComparer.Ordinal))
            {
                kept.Add(item);
            }
            else
            {
                Forget(item);
                BindingItems.Remove(list!, item);
            }
        }

        var reuse = remembered.TryGetValue(current, out var old) ? old : [];
        var result = new List<TItem>(desired.Length);
        foreach (var resourceId in desired)
        {
            result.Add(kept.Find(x => String.Equals(pairs[x].Resource, resourceId, StringComparison.Ordinal))
                ?? Array.Find(reuse, x => !pairs.ContainsKey(x) && String.Equals(resource!.Read(x), resourceId, StringComparison.Ordinal))
                ?? BindingItems.New(Create));
        }

        var inOrder = kept.Select(x => pairs[x].Resource).SequenceEqual(desired.Where(x => kept.Exists(y => String.Equals(pairs[y].Resource, x, StringComparison.Ordinal))), StringComparer.Ordinal);
        if (!inOrder)
        {
            var at = kept.Min(x => BindingItems.IndexOf(list!, x));
            foreach (var item in kept)
            {
                BindingItems.Remove(list!, item);
            }

            kept.Clear();
            for (var i = 0; i < result.Count; i++)
            {
                list!.Insert(Math.Min(at + i, list.Count), result[i]);
            }
        }

        byTask.Remove(current.Id);
        for (var i = 0; i < result.Count; i++)
        {
            var item = result[i];
            task!.Write(item, current.Id);
            resource!.Write(item, desired[i]);
            units?.Write(item, current.Assignments[i].Units);
            if (inOrder && !kept.Exists(x => ReferenceEquals(x, item)))
            {
                list!.Insert(PositionFor(result, i), item);
            }

            Track(item, current.Id, desired[i]);
        }

        remembered.AddOrUpdate(current, [.. result]);
    }

    private int PositionFor(List<TItem> result, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (BindingItems.IndexOf(list!, result[i]) is var position and >= 0)
            {
                return position + 1;
            }
        }

        for (var i = index + 1; i < result.Count; i++)
        {
            if (BindingItems.IndexOf(list!, result[i]) is var position and >= 0)
            {
                return position;
            }
        }

        return list!.Count;
    }
}
