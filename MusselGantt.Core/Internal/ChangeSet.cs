namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal sealed class ElementChanges<TKey>
    where TKey : notnull
{
    private const GanttChangeParts AllParts =
        GanttChangeParts.Dates | GanttChangeParts.Progress | GanttChangeParts.Name | GanttChangeParts.Kind | GanttChangeParts.Mode |
        GanttChangeParts.Parent | GanttChangeParts.Order | GanttChangeParts.Notes | GanttChangeParts.Color | GanttChangeParts.Assignments |
        GanttChangeParts.Data | GanttChangeParts.Type | GanttChangeParts.Lag | GanttChangeParts.Deadline | GanttChangeParts.Constraint |
        GanttChangeParts.Calendar | GanttChangeParts.Units;

    private readonly HashSet<TKey> addedKeys;

    private readonly HashSet<TKey> deletedKeys;

    public ElementChanges(IEqualityComparer<TKey> comparer)
    {
        addedKeys = new HashSet<TKey>(comparer);
        deletedKeys = new HashSet<TKey>(comparer);
        Updated = new Dictionary<TKey, GanttChangeParts>(comparer);
        Comparer = comparer;
    }

    public IEqualityComparer<TKey> Comparer { get; }

    public List<TKey> Added { get; } = [];

    public List<TKey> Deleted { get; } = [];

    public Dictionary<TKey, GanttChangeParts> Updated { get; }

    public bool HasChanges => (Added.Count > 0) || (Deleted.Count > 0) || (Updated.Count > 0);

    public IEnumerable<TKey> Keys => Added.Concat(Deleted).Concat(Updated.Keys);

    public bool IsAdded(TKey key) => addedKeys.Contains(key);

    public void MarkAdded(TKey key)
    {
        if (deletedKeys.Remove(key))
        {
            Deleted.Remove(key);
            Updated[key] = AllParts;
            return;
        }

        if (addedKeys.Add(key))
        {
            Added.Add(key);
        }
    }

    public void MarkDeleted(TKey key)
    {
        Updated.Remove(key);
        if (addedKeys.Remove(key))
        {
            Added.Remove(key);
        }
        else if (deletedKeys.Add(key))
        {
            Deleted.Add(key);
        }
    }

    public void MarkUpdated(TKey key, GanttChangeParts parts)
    {
        if (addedKeys.Contains(key))
        {
            return;
        }

        Updated[key] = Updated.GetValueOrDefault(key) | parts;
    }

    public void Merge(ElementChanges<TKey> next)
    {
        foreach (var key in next.Deleted)
        {
            MarkDeleted(key);
        }

        foreach (var key in next.Added)
        {
            MarkAdded(key);
        }

        foreach (var (key, parts) in next.Updated)
        {
            MarkUpdated(key, parts);
        }
    }

    public ImmutableDictionary<TKey, GanttChangeParts> Parts() => Updated.ToImmutableDictionary(Comparer);

    public void MergeMapped(ElementChanges<TKey> source, Func<TKey, TKey> map)
    {
        foreach (var key in source.Deleted)
        {
            MarkDeleted(map(key));
        }

        foreach (var key in source.Added)
        {
            MarkAdded(map(key));
        }

        foreach (var (key, parts) in source.Updated)
        {
            MarkUpdated(map(key), parts);
        }
    }
}

internal sealed class ChangeSet
{
    public ElementChanges<string> Tasks { get; } = new(StringComparer.Ordinal);

    public ElementChanges<GanttDependencyKey> Dependencies { get; } = new(EqualityComparer<GanttDependencyKey>.Default);

    public ElementChanges<string> Resources { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Targets { get; } = new(StringComparer.Ordinal);

    public bool CalendarChanged { get; set; }

    public bool StatusDateChanged { get; set; }

    public bool HasChanges => Tasks.HasChanges || Dependencies.HasChanges || Resources.HasChanges || CalendarChanged || StatusDateChanged;

    public static ChangeSet Between(GanttSnapshot from, GanttSnapshot to, ChangeSet recorded) =>
        Between(from, to, recorded, recorded.Tasks.Keys, recorded.Dependencies.Keys, recorded.Resources.Keys);

    public static ChangeSet Restored(GanttSnapshot from, GanttSnapshot to, ChangeSet recorded) =>
        Between(
            from,
            to,
            recorded,
            recorded.Tasks.Keys.Concat(Differing(from.Tasks, to.Tasks, static x => x.Id, StringComparer.Ordinal)),
            recorded.Dependencies.Keys.Concat(Differing(from.Dependencies, to.Dependencies, static x => x.Key, EqualityComparer<GanttDependencyKey>.Default)),
            recorded.Resources.Keys.Concat(Differing(from.Resources, to.Resources, static x => x.Id, StringComparer.Ordinal)));

    public ChangeSet Copy()
    {
        var copy = new ChangeSet();
        copy.Merge(this);
        return copy;
    }

    public ChangeSet Renamed(Func<string, string> task, Func<string, string> resource)
    {
        var result = new ChangeSet();
        result.Targets.UnionWith(Targets.Select(task));
        result.Tasks.MergeMapped(Tasks, task);
        result.Dependencies.MergeMapped(Dependencies, x => new GanttDependencyKey(task(x.PredecessorId), task(x.SuccessorId)));
        result.Resources.MergeMapped(Resources, resource);
        result.CalendarChanged = CalendarChanged;
        result.StatusDateChanged = StatusDateChanged;
        return result;
    }

    public void Merge(ChangeSet next)
    {
        Targets.UnionWith(next.Targets);
        Tasks.Merge(next.Tasks);
        Dependencies.Merge(next.Dependencies);
        Resources.Merge(next.Resources);
        CalendarChanged |= next.CalendarChanged;
        StatusDateChanged |= next.StatusDateChanged;
    }

    public GanttChangedEventArgs ToArgs(GanttSnapshot before, GanttSnapshot after, GanttChangeOrigin origin, object? tag) =>
        new(before, after, origin, tag, this);

    private static IEnumerable<TKey> Differing<T, TKey>(ImmutableArray<T> from, ImmutableArray<T> to, Func<T, TKey> keyOf, IEqualityComparer<TKey> comparer)
        where T : class
        where TKey : notnull
    {
        var before = new Dictionary<TKey, T>(from.Length, comparer);
        foreach (var item in from)
        {
            before[keyOf(item)] = item;
        }

        foreach (var item in to)
        {
            var key = keyOf(item);
            if (!before.Remove(key, out var other) || !ReferenceEquals(item, other))
            {
                yield return key;
            }
        }

        foreach (var key in before.Keys)
        {
            yield return key;
        }
    }

    private static ChangeSet Between(
        GanttSnapshot from,
        GanttSnapshot to,
        ChangeSet recorded,
        IEnumerable<string> taskIds,
        IEnumerable<GanttDependencyKey> dependencyKeys,
        IEnumerable<string> resourceIds)
    {
        var result = new ChangeSet();
        result.Targets.UnionWith(recorded.Targets);
        foreach (var id in taskIds.Distinct(StringComparer.Ordinal))
        {
            Compare(result.Tasks, id, from.Find(id), to.Find(id), recorded.Tasks, SnapshotContent.PartsOf, SnapshotContent.Same);
        }

        foreach (var key in dependencyKeys.Distinct())
        {
            Compare(result.Dependencies, key, from.FindDependency(key.PredecessorId, key.SuccessorId), to.FindDependency(key.PredecessorId, key.SuccessorId), recorded.Dependencies, SnapshotContent.PartsOf, SnapshotContent.Same);
        }

        foreach (var id in resourceIds.Distinct(StringComparer.Ordinal))
        {
            Compare(result.Resources, id, from.FindResource(id), to.FindResource(id), recorded.Resources, SnapshotContent.PartsOf, SnapshotContent.Same);
        }

        result.CalendarChanged = !SnapshotContent.SameCalendars(from, to);
        result.StatusDateChanged = from.StatusDate != to.StatusDate;
        return result;
    }

    private static void Compare<T, TKey>(
        ElementChanges<TKey> result,
        TKey key,
        T? before,
        T? after,
        ElementChanges<TKey> recorded,
        Func<T, T, GanttChangeParts> partsOf,
        Func<T, T, bool> same)
        where T : class
        where TKey : notnull
    {
        if (before is null)
        {
            if (after is not null)
            {
                result.MarkAdded(key);
            }

            return;
        }

        if (after is null)
        {
            result.MarkDeleted(key);
            return;
        }

        var parts = partsOf(before, after) | (recorded.Updated.GetValueOrDefault(key) & GanttChangeParts.Order);
        if ((parts != GanttChangeParts.None) || !same(before, after))
        {
            result.Updated[key] = parts;
        }
    }
}
