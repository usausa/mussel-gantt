namespace MusselGantt.Internal;

internal sealed class RowGroups(Func<GanttTask, string?> groupOf)
{
    private readonly Dictionary<string, string> tasks = new(StringComparer.Ordinal);

    private readonly HashSet<string> known = new(StringComparer.Ordinal);

    private readonly List<string> names = [];

    public IEnumerable<string> Names => known.Contains(string.Empty) ? names.Append(string.Empty) : names;

    public static RowGroups Of(GanttSnapshot snapshot, Func<GanttTask, string?> groupOf)
    {
        var groups = new RowGroups(groupOf);
        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            if (snapshot.SizeAt(row) == 1)
            {
                groups.NameOf(snapshot.Tasks[row]);
            }
        }

        return groups;
    }

    public string NameOf(GanttTask task)
    {
        if (!tasks.TryGetValue(task.Id, out var name))
        {
            name = groupOf(task) ?? string.Empty;
            tasks[task.Id] = name;
            if (known.Add(name) && (name.Length > 0))
            {
                names.Add(name);
            }
        }

        return name;
    }

    public RowGroups Rename(Func<string, string> map)
    {
        var next = new RowGroups(groupOf);
        next.known.UnionWith(known);
        next.names.AddRange(names);
        foreach (var (id, name) in tasks)
        {
            next.tasks[map(id)] = name;
        }

        return next;
    }
}
