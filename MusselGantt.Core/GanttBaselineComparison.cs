namespace MusselGantt;

public sealed class GanttBaselineComparison
{
    internal GanttBaselineComparison(GanttSnapshot current, GanttSnapshot baseline)
    {
        Current = current;
        Baseline = baseline;
    }

    internal GanttSnapshot Current { get; }

    internal GanttSnapshot Baseline { get; }

    public GanttTask? GetBaseline(string taskId) => Baseline.Find(taskId);

    public GanttVariance? GetVariance(string taskId)
    {
        if ((Current.Find(taskId) is not { } task) || (Baseline.Find(taskId) is not { } baseline))
        {
            return null;
        }

        var work = Current.Work;
        return new GanttVariance(
            work.Between(baseline.Start, task.Start),
            work.Between(baseline.Finish, task.Finish),
            Current.GetDuration(taskId) - Baseline.GetDuration(taskId));
    }
}

public readonly record struct GanttVariance(int Start, int Finish, int Duration);
