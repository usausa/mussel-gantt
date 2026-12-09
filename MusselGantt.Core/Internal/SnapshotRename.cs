namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class SnapshotRename
{
    public static GanttSnapshot? Task(GanttSnapshot snapshot, string id, string newId)
    {
        if (!snapshot.Contains(id))
        {
            return snapshot;
        }

        if (snapshot.Contains(newId))
        {
            return null;
        }

        var tasks = snapshot.Tasks
            .Select(x => (Is(x.Id, id) || Is(x.ParentId, id)) ? x with { Id = Map(x.Id, id, newId), ParentId = Is(x.ParentId, id) ? newId : x.ParentId } : x)
            .ToImmutableArray();
        var dependencies = snapshot.Dependencies
            .Select(x => (Is(x.PredecessorId, id) || Is(x.SuccessorId, id)) ? x with { PredecessorId = Map(x.PredecessorId, id, newId), SuccessorId = Map(x.SuccessorId, id, newId) } : x)
            .ToImmutableArray();
        return new GanttSnapshot(snapshot.Version, tasks, dependencies, snapshot.Resources, snapshot.CalendarIndex, snapshot.StatusDate);
    }

    public static GanttSnapshot? Resource(GanttSnapshot snapshot, string id, string newId)
    {
        if (snapshot.FindResource(id) is null)
        {
            return snapshot;
        }

        if (snapshot.FindResource(newId) is not null)
        {
            return null;
        }

        var resources = snapshot.Resources
            .Select(x => Is(x.Id, id) || Is(x.ParentId, id) ? x with { Id = Map(x.Id, id, newId), ParentId = x.ParentId is { } parentId ? Map(parentId, id, newId) : null } : x)
            .ToImmutableArray();
        var tasks = snapshot.Tasks
            .Select(x => x.Assignments.Any(a => Is(a.ResourceId, id)) ? x with { Assignments = [.. x.Assignments.Select(a => a with { ResourceId = Map(a.ResourceId, id, newId) })] } : x)
            .ToImmutableArray();
        return new GanttSnapshot(snapshot.Version, tasks, snapshot.Dependencies, resources, snapshot.CalendarIndex, snapshot.StatusDate);
    }

    public static string Map(string value, string id, string newId) => Is(value, id) ? newId : value;

    private static bool Is(string? value, string id) => String.Equals(value, id, StringComparison.Ordinal);
}
