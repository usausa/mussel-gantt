namespace MusselGantt.Internal;

internal enum LinkLook
{
    Plain,
    Bad,
    Predecessor,
    PredecessorSlack,
    Successor,
    SuccessorSlack,
    Dimmed,
    BadDimmed,
    Critical,
    CriticalDimmed
}

internal sealed class LinkMarkers
{
    private const int CriticalKind = 6;

    private const string ArrowClass = "mussel-gantt-arrow";

    private static readonly string[] Kinds = [string.Empty, "bad", "predecessor", "predecessor-slack", "successor", "successor-slack", "critical"];

    private static readonly string[] Classes =
    [
        ArrowClass,
        "mussel-gantt-arrow mussel-gantt-arrow-bad",
        "mussel-gantt-arrow mussel-gantt-arrow-predecessor",
        "mussel-gantt-arrow mussel-gantt-arrow-predecessor mussel-gantt-arrow-slack",
        "mussel-gantt-arrow mussel-gantt-arrow-successor",
        "mussel-gantt-arrow mussel-gantt-arrow-successor mussel-gantt-arrow-slack",
        "mussel-gantt-arrow mussel-gantt-arrow-critical"
    ];

    private readonly string[] urls = new string[Kinds.Length];

    private readonly Dictionary<string, (string Url, string Id, string Class)> named = new(StringComparer.Ordinal);

    public LinkMarkers(Func<string, string> id, bool path, bool critical)
    {
        var defs = new List<(string Id, string Class)>(Kinds.Length);
        for (var i = 0; i < Kinds.Length; i++)
        {
            if (path || (i is (int)LinkLook.Plain or (int)LinkLook.Bad) || (critical && (i == CriticalKind)))
            {
                var name = id(Kinds[i]);
                defs.Add((name, Classes[i]));
                urls[i] = $"url(#{name})";
            }
        }

        Defs = defs;
    }

    public IReadOnlyList<(string Id, string Class)> Defs { get; }

    public string UrlOf(LinkLook look) => urls[look switch
    {
        LinkLook.Dimmed => (int)LinkLook.Plain,
        LinkLook.BadDimmed => (int)LinkLook.Bad,
        LinkLook.Critical or LinkLook.CriticalDimmed => CriticalKind,
        _ => (int)look
    }];

    public string UrlOf(LinkLook look, string? names) =>
        (names is not null) && (look is LinkLook.Plain or LinkLook.Dimmed) ? NamedOf(names).Url : UrlOf(look);

    public (string Url, string Id, string Class) NamedOf(string names)
    {
        if (!named.TryGetValue(names, out var marker))
        {
            var id = $"{Defs[0].Id}.{names.Replace(' ', '.')}";
            marker = ($"url(#{id})", id, $"{ArrowClass} {names}");
            named[names] = marker;
        }

        return marker;
    }
}

internal sealed class TaskPathView
{
    private readonly HashSet<string> self = new(StringComparer.Ordinal);

    private readonly HashSet<string> kept = new(StringComparer.Ordinal);

    private readonly Dictionary<GanttDependencyKey, (bool Before, bool Driving)> links = [];

    public TaskPathView(GanttSnapshot snapshot, string taskId, GanttTaskPath path)
    {
        self.Add(taskId);
        foreach (var task in snapshot.GetAncestors(taskId).Concat(snapshot.GetDescendants(taskId)))
        {
            self.Add(task.Id);
        }

        var before = new HashSet<string>(self, StringComparer.Ordinal);
        kept.UnionWith(self);
        foreach (var task in path.Predecessors)
        {
            kept.Add(task.Id);
            before.Add(task.Id);
        }

        foreach (var task in path.Successors)
        {
            kept.Add(task.Id);
        }

        var driving = path.DrivingDependencies.Select(static x => x.Key).ToHashSet();
        foreach (var dependency in path.Dependencies)
        {
            links[dependency.Key] = (before.Contains(dependency.SuccessorId), driving.Contains(dependency.Key));
        }
    }

    public bool Keeps(string id) => kept.Contains(id);

    public static LinkLook PlainLook(bool bad, bool critical) => bad ? LinkLook.Bad : critical ? LinkLook.Critical : LinkLook.Plain;

    public LinkLook LookOf(GanttDependencyKey key, bool bad, bool critical)
    {
        if (!links.TryGetValue(key, out var link))
        {
            var look = PlainLook(bad, critical);
            if (self.Contains(key.PredecessorId) && self.Contains(key.SuccessorId))
            {
                return look;
            }

            return look switch
            {
                LinkLook.Bad => LinkLook.BadDimmed,
                LinkLook.Critical => LinkLook.CriticalDimmed,
                _ => LinkLook.Dimmed
            };
        }

        if (bad)
        {
            return LinkLook.Bad;
        }

        return (link.Before, link.Driving) switch
        {
            (true, true) => LinkLook.Predecessor,
            (true, false) => LinkLook.PredecessorSlack,
            (false, true) => LinkLook.Successor,
            _ => LinkLook.SuccessorSlack
        };
    }
}
