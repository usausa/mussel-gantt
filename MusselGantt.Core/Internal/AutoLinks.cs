namespace MusselGantt.Internal;

internal readonly record struct TaskRun(string AboveId, IReadOnlyList<string> Ids, string BelowId);

internal sealed class AutoLinks
{
    private readonly SnapshotEditor editor;

    private readonly Func<string, bool> allows;

    private readonly List<(GanttLink Upper, GanttLink Lower)> gaps = [];

    public AutoLinks(SnapshotEditor editor, Func<string, bool> allows, IEnumerable<string> leaving)
    {
        this.editor = editor;
        this.allows = allows;
        foreach (var run in editor.RunsOf(leaving))
        {
            if ((Chained(run.AboveId, run.Ids[0]) is { } upper) && (Chained(run.Ids[^1], run.BelowId) is { } lower))
            {
                gaps.Add((upper, lower));
            }
        }
    }

    public void Settle(IEnumerable<string> arrived)
    {
        foreach (var (upper, lower) in gaps)
        {
            Close(upper, lower);
        }

        foreach (var run in editor.RunsOf(arrived))
        {
            Open(run);
        }
    }

    private void Close(GanttLink upper, GanttLink lower)
    {
        var key = new GanttDependencyKey(upper.Dependency.PredecessorId, lower.Dependency.SuccessorId);
        GanttLink[] removed = [.. new[] { upper, lower }.Where(x => editor.LinkOf(x.Dependency.Key) is not null)];
        if (!Allows(key) || !Array.TrueForAll(removed, x => Allows(x.Dependency.Key)))
        {
            return;
        }

        editor.Relink(removed, IsJoined(key) ? [] : [(lower.Dependency with { PredecessorId = key.PredecessorId }, lower.Order)]);
    }

    private void Open(TaskRun run)
    {
        if (Chained(run.AboveId, run.BelowId) is not { } joined)
        {
            return;
        }

        var first = new GanttDependencyKey(run.AboveId, run.Ids[0]);
        var last = new GanttDependencyKey(run.Ids[^1], run.BelowId);
        var added = new List<(GanttDependency Dependency, long? Order)>(run.Ids.Count + 1);
        Add(added, first, null);
        for (var i = 1; i < run.Ids.Count; i++)
        {
            var key = new GanttDependencyKey(run.Ids[i - 1], run.Ids[i]);
            if (!IsJoined(new GanttDependencyKey(key.SuccessorId, key.PredecessorId)))
            {
                Add(added, key, null);
            }
        }

        Add(added, last, joined);
        if (Allows(joined.Dependency.Key) && added.TrueForAll(x => Allows(x.Dependency.Key)))
        {
            editor.Relink([joined], added);
        }
    }

    private void Add(List<(GanttDependency Dependency, long? Order)> added, GanttDependencyKey key, GanttLink? source)
    {
        if (IsJoined(key))
        {
            return;
        }

        source = Closed(key) ?? source;
        added.Add(source is null
            ? (new GanttDependency { PredecessorId = key.PredecessorId, SuccessorId = key.SuccessorId }, null)
            : (source.Dependency with { PredecessorId = key.PredecessorId }, source.Order));
    }

    private GanttLink? Closed(GanttDependencyKey key)
    {
        foreach (var (upper, lower) in gaps)
        {
            if ((upper.Dependency.Key == key) || (lower.Dependency.Key == key))
            {
                return upper.Dependency.Key == key ? upper : lower;
            }
        }

        return null;
    }

    private GanttLink? Chained(string predecessorId, string successorId) =>
        editor.LinkOf(new GanttDependencyKey(predecessorId, successorId)) is { Dependency.Type: GanttDependencyType.FinishToStart } link ? link : null;

    private bool Allows(GanttDependencyKey key) => allows(key.PredecessorId) && allows(key.SuccessorId);

    private bool IsJoined(GanttDependencyKey key) => editor.LinkOf(key) is not null;
}
