namespace MusselGantt.Internal;

internal sealed class ScriptStamps
{
    private const GanttChangeParts DateParts = GanttChangeParts.Dates | GanttChangeParts.Kind | GanttChangeParts.Parent;

    private readonly Dictionary<string, Stamp> tasks = new(StringComparer.Ordinal);

    private readonly Dictionary<GanttDependencyKey, long> dependencies = [];

    private long floor;

    public void Record(GanttChangedEventArgs change)
    {
        var version = change.After.Version;
        if (change.IsReset)
        {
            tasks.Clear();
            dependencies.Clear();
            floor = version;
            return;
        }

        foreach (var id in change.AddedTasks)
        {
            tasks[id] = new Stamp(version, version);
        }

        foreach (var id in change.DeletedTasks)
        {
            tasks[id] = new Stamp(version, version);
        }

        foreach (var id in change.UpdatedTasks)
        {
            var parts = change.GetTaskChanges(id);
            var stamp = tasks.GetValueOrDefault(id);
            tasks[id] = new Stamp(
                (parts & DateParts) != 0 ? version : stamp.Dates,
                (parts & (GanttChangeParts.Progress | GanttChangeParts.Kind)) != 0 ? version : stamp.Progress);
        }

        foreach (var key in change.AddedDependencies)
        {
            dependencies[key] = version;
        }

        foreach (var key in change.DeletedDependencies)
        {
            dependencies[key] = version;
        }

        foreach (var key in change.UpdatedDependencies)
        {
            dependencies[key] = version;
        }

        if (change.CalendarChanged)
        {
            floor = version;
        }
    }

    public bool DatesChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Dates > since));

    public bool ProgressChanged(string id, long since) => (since < floor) || (tasks.TryGetValue(id, out var stamp) && (stamp.Progress > since));

    public bool DependencyChanged(GanttDependencyKey key, long since) =>
        (since < floor) || (dependencies.TryGetValue(key, out var version) && (version > since)) ||
        (dependencies.TryGetValue(new GanttDependencyKey(key.SuccessorId, key.PredecessorId), out var reverse) && (reverse > since));

    private readonly record struct Stamp(long Dates, long Progress);
}
