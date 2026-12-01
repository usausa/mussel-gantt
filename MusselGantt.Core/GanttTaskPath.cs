namespace MusselGantt;

using System.Collections.Immutable;

public sealed class GanttTaskPath
{
    public ImmutableArray<GanttTask> Predecessors { get; init; } = [];

    public ImmutableArray<GanttTask> DrivingPredecessors { get; init; } = [];

    public ImmutableArray<GanttTask> Successors { get; init; } = [];

    public ImmutableArray<GanttTask> DrivenSuccessors { get; init; } = [];

    public ImmutableArray<GanttDependency> Dependencies { get; init; } = [];

    public ImmutableArray<GanttDependency> DrivingDependencies { get; init; } = [];

    internal static GanttTaskPath Empty { get; } = new();
}
