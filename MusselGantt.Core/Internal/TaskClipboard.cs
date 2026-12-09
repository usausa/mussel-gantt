namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal sealed record TaskClip(ImmutableArray<GanttTask> Tasks, ImmutableArray<GanttDependency> Dependencies, ImmutableHashSet<string> Roots);

internal static class TaskClipboard
{
    public static TaskClip Copy(GanttSnapshot snapshot, IEnumerable<string> ids)
    {
        var chosen = new HashSet<string>(ids.Where(snapshot.Contains), StringComparer.Ordinal);
        var roots = chosen.Where(id => !snapshot.GetAncestors(id).Any(x => chosen.Contains(x.Id))).OrderBy(snapshot.RowOf).ToList();
        var tasks = ImmutableArray.CreateBuilder<GanttTask>();
        var copied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in roots)
        {
            tasks.Add(snapshot.Find(id)!);
            copied.Add(id);
            foreach (var descendant in snapshot.GetDescendants(id))
            {
                tasks.Add(descendant);
                copied.Add(descendant.Id);
            }
        }

        var dependencies = snapshot.Dependencies.Where(x => copied.Contains(x.PredecessorId) && copied.Contains(x.SuccessorId)).ToImmutableArray();
        return new TaskClip(tasks.ToImmutable(), dependencies, roots.ToImmutableHashSet(StringComparer.Ordinal));
    }

    public static List<string> Paste(SnapshotEditor editor, TaskClip clip, string? parentId, string? beforeId, Func<string> newId)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var task in clip.Tasks)
        {
            ids[task.Id] = newId();
        }

        var added = new List<string>(clip.Tasks.Length);
        foreach (var task in clip.Tasks)
        {
            var root = clip.Roots.Contains(task.Id);
            var id = ids[task.Id];
            editor.AddTask(
                task with
                {
                    Id = id,
                    ParentId = root ? parentId : ids[task.ParentId!],
                    Assignments = [.. task.Assignments.Where(x => editor.HasResource(x.ResourceId))]
                },
                root ? beforeId : null);
            added.Add(id);
        }

        foreach (var dependency in clip.Dependencies)
        {
            editor.AddDependency(dependency with { PredecessorId = ids[dependency.PredecessorId], SuccessorId = ids[dependency.SuccessorId] });
        }

        return added;
    }
}
