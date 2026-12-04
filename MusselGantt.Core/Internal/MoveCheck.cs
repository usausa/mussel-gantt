namespace MusselGantt.Internal;

internal sealed class MoveCheck
{
    private readonly GanttSnapshot snapshot;

    private readonly bool[] family;

    private readonly ScheduleGraph graph;

    private readonly bool[] reached;

    private readonly bool[] reaching;

    public MoveCheck(GanttSnapshot snapshot, IReadOnlyCollection<string> roots)
    {
        this.snapshot = snapshot;
        family = new bool[snapshot.Tasks.Length];
        foreach (var root in roots)
        {
            var row = snapshot.RowOf(root);
            for (var i = row; i < row + snapshot.SizeAt(row); i++)
            {
                family[i] = true;
            }
        }

        var detached = new HashSet<string>(roots, StringComparer.Ordinal);
        graph = DependencyRules.Graph(snapshot, null, detached);
        reached = DependencyRules.Reachable(graph, detached.Select(x => graph.Index[x]));
        reaching = DependencyRules.Reaching(graph, detached.Select(x => graph.Out(graph.Index[x])));
    }

    public GanttReason? Check(string parentId, Func<string, string> number)
    {
        if (family[snapshot.RowOf(parentId)])
        {
            return new GanttReason(GanttReasonKind.SelfOrFamily) { Arguments = [number(parentId)] };
        }

        var node = graph.Index[parentId];
        return reached[node] || reaching[graph.Out(node)] ? new GanttReason(GanttReasonKind.Cycle) : null;
    }
}
