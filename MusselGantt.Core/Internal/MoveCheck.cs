namespace MusselGantt.Internal;

internal sealed class MoveCheck
{
    private readonly GanttSnapshot snapshot;

    private readonly bool[] family;

    private readonly bool[] linked;

    private readonly ScheduleGraph graph;

    private readonly bool[] reached;

    private readonly bool[] reaching;

    public MoveCheck(GanttSnapshot snapshot, IReadOnlyCollection<string> roots)
    {
        this.snapshot = snapshot;
        var tasks = snapshot.Tasks;
        family = new bool[tasks.Length];
        linked = new bool[tasks.Length];
        foreach (var root in roots)
        {
            var row = snapshot.RowOf(root);
            for (var i = row; i < row + snapshot.SizeAt(row); i++)
            {
                family[i] = true;
            }
        }

        for (var i = 0; i < tasks.Length; i++)
        {
            if (!family[i])
            {
                continue;
            }

            foreach (var dependency in snapshot.PredecessorsOf(tasks[i].Id))
            {
                linked[snapshot.RowOf(dependency.PredecessorId)] = true;
            }

            foreach (var dependency in snapshot.SuccessorsOf(tasks[i].Id))
            {
                linked[snapshot.RowOf(dependency.SuccessorId)] = true;
            }
        }

        var detached = new HashSet<string>(roots, StringComparer.Ordinal);
        graph = DependencyRules.Graph(snapshot, null, detached);
        reached = DependencyRules.Reachable(graph, detached.Select(x => graph.Index[x]));
        reaching = DependencyRules.Reaching(graph, detached.Select(x => graph.Out(graph.Index[x])));
    }

    public GanttReason? Check(string parentId, Func<string, string> number)
    {
        var row = snapshot.RowOf(parentId);
        if (family[row])
        {
            return new GanttReason(GanttReasonKind.SelfOrFamily) { Arguments = [number(parentId)] };
        }

        for (var current = row; current >= 0; current = snapshot.ParentAt(current))
        {
            if (linked[current])
            {
                return new GanttReason(GanttReasonKind.SelfOrFamily) { Arguments = [number(snapshot.Tasks[current].Id)] };
            }
        }

        var node = graph.Index[parentId];
        return reached[node] || reaching[graph.Out(node)] ? new GanttReason(GanttReasonKind.Cycle) : null;
    }
}
