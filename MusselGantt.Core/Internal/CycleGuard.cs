namespace MusselGantt.Internal;

internal sealed class CycleGuard
{
    private readonly ScheduleGraph accepted;

    private readonly int[] component;

    private readonly int[] sizes;

    public CycleGuard(IReadOnlyDictionary<string, GanttTask> tasks, IReadOnlyDictionary<string, List<string>> children, IEnumerable<GanttDependency> candidates)
    {
        component = new ScheduleGraph(tasks, children, candidates).Components(out sizes);
        accepted = new ScheduleGraph(tasks, children, []);
    }

    public bool TryAccept(GanttDependency dependency)
    {
        var from = accepted.Out(accepted.Index[dependency.PredecessorId]);
        var to = accepted.Index[dependency.SuccessorId];
        var area = component[from];
        if ((component[to] == area) && (sizes[area] > 1) && accepted.Reaches(to, from, component))
        {
            return false;
        }

        accepted.AddEdge(from, to);
        return true;
    }
}
