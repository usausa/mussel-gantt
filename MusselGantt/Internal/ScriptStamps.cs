namespace MusselGantt.Internal;

internal sealed class ScriptStamps
{
    private const GanttChangeParts DateParts = GanttChangeParts.Dates | GanttChangeParts.Kind | GanttChangeParts.Parent;

    private const GanttChangeParts ProgressParts = GanttChangeParts.Progress | GanttChangeParts.Kind;

    private readonly Dictionary<string, Stamp> tasks = new(StringComparer.Ordinal);

    private readonly Dictionary<GanttDependencyKey, long> dependencies = [];

    private long floor;

    private long structure;

    public void Record(GanttChangedEventArgs change)
    {
        var version = change.After.Version;
        if (change.IsReset || (change.RenamedTasks.Length > 0) || (change.RenamedResources.Length > 0))
        {
            tasks.Clear();
            dependencies.Clear();
            floor = version;
            return;
        }

        if ((change.AddedTasks.Length > 0) || (change.DeletedTasks.Length > 0))
        {
            structure = version;
        }

        foreach (var id in change.AddedTasks)
        {
            tasks[id] = new Stamp(version, version, version, version);
        }

        foreach (var id in change.DeletedTasks)
        {
            tasks[id] = new Stamp(version, version, version, version);
        }

        foreach (var id in change.UpdatedTasks)
        {
            var parts = change.GetTaskChanges(id);
            if ((parts & (GanttChangeParts.Parent | GanttChangeParts.Order)) != 0)
            {
                structure = version;
            }

            var stamp = tasks.GetValueOrDefault(id);
            tasks[id] = stamp with
            {
                Dates = (parts & DateParts) != 0 ? version : stamp.Dates,
                Progress = (parts & ProgressParts) != 0 ? version : stamp.Progress,
                Other = (parts & ~(DateParts | ProgressParts)) != 0 ? version : stamp.Other
            };
        }

        foreach (var key in change.AddedDependencies.Concat(change.DeletedDependencies).Concat(change.UpdatedDependencies))
        {
            dependencies[key] = version;
            tasks[key.SuccessorId] = tasks.GetValueOrDefault(key.SuccessorId) with { Links = version };
        }

        if (change.CalendarChanged)
        {
            floor = version;
        }
    }

    public bool DatesChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Dates > since));

    public bool ProgressChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Progress > since));

    public bool OtherChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Other > since));

    public bool StructureChanged(long since) => (since < floor) || (structure > since);

    public bool PredecessorsChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Links > since));

    public bool DependencyChanged(GanttDependencyKey key, long since) =>
        (since < floor) || (dependencies.TryGetValue(key, out var version) && (version > since)) ||
        (dependencies.TryGetValue(new GanttDependencyKey(key.SuccessorId, key.PredecessorId), out var reverse) && (reverse > since));

    private readonly record struct Stamp(long Dates, long Progress, long Other, long Links);
}
