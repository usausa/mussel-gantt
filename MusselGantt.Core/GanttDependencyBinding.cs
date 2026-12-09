namespace MusselGantt;

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttDependencyBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IDependencySide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly string listName;

    private readonly Func<IList<TItem>?> source;

    private readonly Dictionary<GanttDependencyKey, TItem> items = [];

    private readonly Dictionary<TItem, GanttDependencyKey> keys = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<GanttDependencyKey, TItem> incoming = [];

    private readonly HashSet<TItem> dirty = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<string> names = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttDependency, TItem> remembered = [];

    private List<(TItem Item, GanttDependencyKey Key)> loaded = [];

    private IList<TItem>? loadedList;

    private IList<TItem>? list;

    private INotifyCollectionChanged? observed;

    private bool membership;

    private bool all;

    private BoundId<TItem>? predecessor;

    private BoundId<TItem>? successor;

    private BoundSlot<TItem, GanttDependencyType>? type;

    private BoundSlot<TItem, double>? lag;

    private BoundSlot<TItem, GanttLagUnit>? lagUnit;

    internal GanttDependencyBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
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

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, string?>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, int>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, long>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, Guid>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, string?>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, int>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, long>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, Guid>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Type(Expression<Func<TItem, GanttDependencyType>> property) => Set(out type, BoundSlot<TItem, GanttDependencyType>.Of(property));

    public GanttDependencyBinding<TItem> Lag(Expression<Func<TItem, int>> property) =>
        Set(out lag, BoundSlot<TItem, double>.Of(property, static x => x, static (x, _) => (int)Math.Round(x, MidpointRounding.AwayFromZero)));

    public GanttDependencyBinding<TItem> Lag(Expression<Func<TItem, double>> property) => Set(out lag, BoundSlot<TItem, double>.Of(property));

    public GanttDependencyBinding<TItem> LagUnit(Expression<Func<TItem, GanttLagUnit>> property) => Set(out lagUnit, BoundSlot<TItem, GanttLagUnit>.Of(property));

    internal void Validate()
    {
        if ((predecessor is null) || (successor is null))
        {
            throw new InvalidOperationException("The dependencies need the properties of Predecessor and Successor.");
        }

        BindingItems.RequireConstructor(Create);
        string?[] bound = [predecessor.Name, successor.Name, type?.Name, lag?.Name, lagUnit?.Name];
        names.UnionWith(bound.OfType<string>());
    }

    List<GanttDependency> IDependencySide.Read()
    {
        var next = source();
        var read = new List<(TItem Item, GanttDependencyKey Key)>();
        var result = new List<GanttDependency>();
        var index = 0;
        foreach (var item in next ?? [])
        {
            var dependency = ReadDependency(item, index);
            result.Add(dependency);
            read.Add((item, dependency.Key));
            index++;
        }

        loaded = read;
        loadedList = next;
        return result;
    }

    BindingRefusal? IBindingSide.Check(GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        if (((changes.Dependencies.Added.Count > 0) || (changes.Dependencies.Deleted.Count > 0)) && !CanChangeItems)
        {
            return BindingRefusal.ReadOnly("dependencies");
        }

        foreach (var key in changes.Dependencies.Added)
        {
            if (!predecessor!.CanHold(key.PredecessorId))
            {
                return BindingRefusal.Id(key.PredecessorId, predecessor.Name);
            }

            if (!successor!.CanHold(key.SuccessorId))
            {
                return BindingRefusal.Id(key.SuccessorId, successor.Name);
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) =>
        !predecessor!.CanHold(taskId) ? BindingRefusal.Id(taskId, predecessor.Name) : !successor!.CanHold(taskId) ? BindingRefusal.Id(taskId, successor.Name) : null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) => null;

    void IBindingSide.Rebind(GanttSnapshot snapshot)
    {
        UntrackAll();
        incoming.Clear();
        membership = false;
        all = false;
        list = loadedList;
        loadedList = null;
        Observe(list);
        foreach (var (item, key) in loaded)
        {
            Track(item, key);
            var dependency = snapshot.FindDependency(key.PredecessorId, key.SuccessorId)!;
            remembered.AddOrUpdate(dependency, item);
            WriteDependency(item, dependency);
        }

        loaded = [];
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var key in e.DeletedDependencies)
        {
            if ((Untrack(key) is { } item) && CanChangeItems && !incoming.Values.Any(x => ReferenceEquals(x, item)))
            {
                BindingItems.Remove(list!, item);
            }
        }

        foreach (var key in e.AddedDependencies)
        {
            if (e.After.FindDependency(key.PredecessorId, key.SuccessorId) is not { } dependency)
            {
                continue;
            }

            if (incoming.Remove(key, out var arrived))
            {
                Track(arrived, key);
                remembered.AddOrUpdate(dependency, arrived);
                WriteDependency(arrived, dependency);
                continue;
            }

            if (CanChangeItems)
            {
                var item = remembered.TryGetValue(dependency, out var kept) ? kept : BindingItems.New(Create);
                Track(item, key);
                remembered.AddOrUpdate(dependency, item);
                WriteDependency(item, dependency);
                list!.Add(item);
            }
        }

        foreach (var key in e.UpdatedDependencies)
        {
            if (incoming.Remove(key, out var arrived))
            {
                Untrack(key);
                Track(arrived, key);
            }

            if (items.TryGetValue(key, out var item) && !dirty.Contains(item) && (e.After.FindDependency(key.PredecessorId, key.SuccessorId) is { } dependency))
            {
                remembered.AddOrUpdate(dependency, item);
                WriteDependency(item, dependency);
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        foreach (var (key, item) in items.Where(x => Is(x.Key.PredecessorId, change.OldId) || Is(x.Key.SuccessorId, change.OldId)).ToArray())
        {
            items.Remove(key);
            var renamed = new GanttDependencyKey(Map(key.PredecessorId, change), Map(key.SuccessorId, change));
            items[renamed] = item;
            keys[item] = renamed;
            if (Is(predecessor!.Read(item), change.OldId))
            {
                predecessor.Write(item, change.NewId);
            }

            if (Is(successor!.Read(item), change.OldId))
            {
                successor.Write(item, change.NewId);
            }

            if (after.FindDependency(renamed.PredecessorId, renamed.SuccessorId) is { } dependency)
            {
                remembered.AddOrUpdate(dependency, item);
            }
        }
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
    }

    void IBindingSide.MarkAll() => all = true;

    void IBindingSide.ApplyRenames()
    {
    }

    void IBindingSide.Apply(SnapshotEditor editor)
    {
        var scan = membership || all;
        List<TItem> changed = all ? [.. keys.Keys] : [.. dirty];
        membership = false;
        all = false;
        dirty.Clear();
        if (!scan && (changed.Count == 0))
        {
            return;
        }

        var current = list ?? [];
        var positions = new Dictionary<TItem, int>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < current.Count; i++)
        {
            if (!positions.TryAdd(current[i], i))
            {
                throw new GanttException($"The item at {i} in the list of the dependencies appears more than once.");
            }
        }

        if (scan)
        {
            foreach (var (item, key) in keys)
            {
                if (!positions.ContainsKey(item) && (editor.FindDependency(key) is not null))
                {
                    editor.RemoveDependency(key);
                }
            }
        }

        var replaced = new List<GanttDependency>();
        var added = new List<(TItem Item, GanttDependency Dependency)>();
        foreach (var item in changed)
        {
            if (!keys.TryGetValue(item, out var key) || !positions.TryGetValue(item, out var index))
            {
                continue;
            }

            var dependency = ReadDependency(item, index);
            if (dependency.Key == key)
            {
                if (editor.FindDependency(key) is not null)
                {
                    replaced.Add(dependency);
                }

                continue;
            }

            if (editor.FindDependency(key) is not null)
            {
                editor.RemoveDependency(key);
            }

            added.Add((item, dependency));
        }

        foreach (var dependency in replaced)
        {
            editor.ReplaceDependency(dependency);
        }

        foreach (var item in scan ? current.Where(x => !keys.ContainsKey(x)) : [])
        {
            added.Add((item, ReadDependency(item, positions[item])));
        }

        foreach (var (item, dependency) in added)
        {
            editor.AddDependency(dependency);
            incoming[dependency.Key] = item;
        }
    }

    void IBindingSide.EndApply(bool applied)
    {
        incoming.Clear();
        if (!applied)
        {
            dirty.Clear();
            membership = false;
            all = false;
        }
    }

    void IBindingSide.Detach()
    {
        UntrackAll();
        incoming.Clear();
        membership = false;
        all = false;
        Observe(null);
        list = null;
        loadedList = null;
    }

    private static bool Is(string? value, string id) => String.Equals(value, id, StringComparison.Ordinal);

    private static string Map(string value, GanttIdChange change) => Is(value, change.OldId) ? change.NewId : value;

    private GanttDependencyBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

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
        if (hub.IsWriting || (sender is not TItem item) || !keys.ContainsKey(item))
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

    private void Track(TItem item, GanttDependencyKey key)
    {
        items[key] = item;
        if (keys.TryAdd(item, key))
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged += OnItemChanged;
            }
        }
        else
        {
            keys[item] = key;
        }
    }

    private TItem? Untrack(GanttDependencyKey key)
    {
        if (!items.Remove(key, out var item))
        {
            return null;
        }

        keys.Remove(item);
        dirty.Remove(item);
        if (item is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged -= OnItemChanged;
        }

        return item;
    }

    private void UntrackAll()
    {
        foreach (var item in keys.Keys)
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged -= OnItemChanged;
            }
        }

        items.Clear();
        keys.Clear();
        dirty.Clear();
    }

    private GanttDependency ReadDependency(TItem item, int index) =>
        new()
        {
            PredecessorId = predecessor!.Read(item) ?? throw new GanttException($"The dependency at {index} in the list has no predecessor."),
            SuccessorId = successor!.Read(item) ?? throw new GanttException($"The dependency at {index} in the list has no successor."),
            Type = type?.Read(item) ?? GanttDependencyType.FinishToStart,
            Lag = new GanttLag(lag?.Read(item) ?? 0, lagUnit?.Read(item) ?? GanttLagUnit.WorkingDays)
        };

    private void WriteDependency(TItem item, GanttDependency dependency)
    {
        predecessor!.Write(item, dependency.PredecessorId);
        successor!.Write(item, dependency.SuccessorId);
        type?.Write(item, dependency.Type);
        lag?.Write(item, dependency.Lag.Value);
        lagUnit?.Write(item, dependency.Lag.Unit);
    }
}
