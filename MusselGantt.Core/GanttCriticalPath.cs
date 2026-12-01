namespace MusselGantt;

using System.Collections.Immutable;

public sealed class GanttCriticalPath
{
    internal GanttCriticalPath()
    {
    }

    public ImmutableArray<GanttTask> Tasks { get; init; } = [];

    public ImmutableArray<GanttDependency> Dependencies { get; init; } = [];

    internal static GanttCriticalPath Empty { get; } = new();

    internal GanttSnapshot? Snapshot { get; init; }

    internal ImmutableArray<int?> Slack { get; init; } = [];

    internal ImmutableArray<DateOnly?> LateFinish { get; init; } = [];

    public int? GetSlack(string taskId)
    {
        var row = Snapshot?.RowOf(taskId) ?? -1;
        return row >= 0 ? Slack[row] : null;
    }

    public DateOnly? GetLateFinish(string taskId)
    {
        var row = Snapshot?.RowOf(taskId) ?? -1;
        return row >= 0 ? LateFinish[row] : null;
    }
}
