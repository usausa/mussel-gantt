namespace MusselGantt.Internal;

internal sealed class CriticalPathView
{
    private readonly HashSet<string> tasks;

    private readonly HashSet<GanttDependencyKey> links;

    public CriticalPathView(GanttCriticalPath path)
    {
        Path = path;
        tasks = path.Tasks.Select(static x => x.Id).ToHashSet(StringComparer.Ordinal);
        links = path.Dependencies.Select(static x => x.Key).ToHashSet();
    }

    public GanttCriticalPath Path { get; }

    public bool Contains(string taskId) => tasks.Contains(taskId);

    public bool Contains(GanttDependencyKey key) => links.Contains(key);
}
