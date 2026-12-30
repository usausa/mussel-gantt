namespace MusselGantt.Internal;

internal sealed class Scheduler(SnapshotDraft draft, ChangeSet changes)
{
    private static readonly Comparer<Rank> FromLast = Comparer<Rank>.Create(static (x, y) => y.CompareTo(x));

    private readonly HashSet<int> edited = [];

    private readonly List<(int From, int To)> relinked = [];

    private readonly HashSet<int> regrouped = [];

    private readonly HashSet<int> pushed = [];

    private readonly HashSet<int> held = [];

    private readonly bool followed = draft.Tasks[TaskTable.Root].Totals.Late > 0;

    private bool all;

    private enum Placing
    {
        None,
        Leading,
        Following
    }

    public int PushedCount => pushed.Count;

    private TaskTable Tasks => draft.Tasks;

    private bool Backward => draft.Direction == GanttSchedulingDirection.Backward;

    public void Edit(int slot) => edited.Add(slot);

    public void Relink(int from, int to)
    {
        relinked.Add((from, to));
    }

    public void Regroup(int slot) => regrouped.Add(slot);

    public void EditAll() => all = true;

    public bool IsHeld(int slot) => held.Contains(slot);

    public void Release() => held.Clear();

    public bool Run(bool patching)
    {
        if (!all && (edited.Count == 0) && (relinked.Count == 0) && (regrouped.Count == 0))
        {
            return true;
        }

        if (!draft.Rank())
        {
            return false;
        }

        var graph = new TaskGraph(Tasks);
        if (patching)
        {
            Ascend(graph, null, Placing.None, [.. Parents(Present(edited)).Concat(all ? Slots() : Present(regrouped)).Select(graph.Out)]);
        }
        else
        {
            Place(graph, new TaskBounds(Tasks, draft.Calendars, draft.WorkAt, Backward));
        }

        edited.Clear();
        relinked.Clear();
        regrouped.Clear();
        all = false;
        return true;
    }

    private void Place(TaskGraph graph, TaskBounds bounds)
    {
        var changed = all ? [.. Slots()] : Present(edited).ToList();
        var groups = all ? changed : [.. Present(regrouped)];
        var ascending = changed.Select(TaskGraph.In).Concat(groups.Select(graph.Out));
        var following = bounds.HasFollowing(TaskTable.Root);
        if (Backward)
        {
            var moved = Descend(graph, bounds, Placing.Leading, [.. Descending()]);
            Ascend(graph, bounds, following ? Placing.Following : Placing.None, [.. ascending, .. moved, .. following ? Heads() : []]);
            return;
        }

        var reached = Ascend(graph, bounds, Placing.Leading, [.. ascending, .. Heads()]);
        if (following)
        {
            var starts = StartingGroups(bounds, changed.Concat(groups).Concat(reached.Select(TaskGraph.SlotOf))).Select(graph.Out);
            Ascend(graph, bounds, Placing.None, [.. Descend(graph, bounds, Placing.Following, [.. Descending(), .. reached, .. starts])]);
        }

        return;

        IEnumerable<int> Heads() => Present(relinked.Select(static x => x.To)).Select(TaskGraph.In);

        IEnumerable<int> Descending() =>
            changed.Select(TaskGraph.In).Concat(changed.Select(graph.Out)).Concat(groups.Select(TaskGraph.In)).Concat(Present(relinked.Select(static x => x.From)).Select(graph.Out));
    }

    private IEnumerable<int> StartingGroups(TaskBounds bounds, IEnumerable<int> slots)
    {
        var seen = new HashSet<int>();
        foreach (var slot in slots)
        {
            for (var current = slot; (current != TaskTable.Root) && seen.Add(current); current = Tasks[current].Parent)
            {
                if (Tasks[current].IsGroup && bounds.HasFollowing(current) && Tasks[current].Outgoing.Items.ToArray().Any(static x => !ScheduleRules.IsFromFinish(x.Dependency.Type)))
                {
                    yield return current;
                }
            }
        }
    }

    private List<int> Ascend(TaskGraph graph, TaskBounds? bounds, Placing placing, HashSet<int> started)
    {
        var result = new List<int>();
        var reached = new HashSet<int>(started);
        var waiting = new PriorityQueue<int, Rank>(started.Select(x => (x, graph.RankOf(x))));
        while (waiting.TryDequeue(out var node, out _))
        {
            var slot = TaskGraph.SlotOf(node);
            bool changed;
            if (TaskGraph.IsOut(node))
            {
                changed = Aggregate(slot) || ((placing == Placing.Leading) && (followed || bounds!.HasFollowing(slot)));
            }
            else if (Tasks[slot].IsGroup)
            {
                changed = true;
            }
            else
            {
                changed = Settle(bounds, placing, slot) || started.Contains(node);
                if (changed)
                {
                    result.Add(node);
                }
            }

            var count = graph.NextCount(node);
            for (var i = 0; i < count; i++)
            {
                var next = graph.Next(node, i);
                if ((next >= 0) && (TaskGraph.IsOut(next) ? changed || TaskGraph.IsOut(node) : (placing != Placing.None) && (changed || started.Contains(node))) && reached.Add(next))
                {
                    waiting.Enqueue(next, graph.RankOf(next));
                }
            }
        }

        return result;
    }

    private List<int> Descend(TaskGraph graph, TaskBounds bounds, Placing placing, HashSet<int> started)
    {
        var result = new List<int>();
        var reached = new HashSet<int>(started);
        var waiting = new PriorityQueue<int, Rank>(started.Select(x => (x, graph.RankOf(x))), FromLast);
        while (waiting.TryDequeue(out var node, out _))
        {
            var slot = TaskGraph.SlotOf(node);
            if (!Tasks[slot].IsGroup)
            {
                var changed = Settle(bounds, placing, slot);
                if (changed)
                {
                    result.Add(node);
                }
                else if (!started.Contains(node))
                {
                    continue;
                }
            }

            var count = graph.PreviousCount(node);
            for (var i = 0; i < count; i++)
            {
                var previous = graph.Previous(node, i);
                if ((previous >= 0) && reached.Add(previous))
                {
                    waiting.Enqueue(previous, graph.RankOf(previous));
                }
            }
        }

        return result;
    }

    private bool Settle(TaskBounds? bounds, Placing placing, int slot)
    {
        if (placing == Placing.None)
        {
            return false;
        }

        if (bounds!.IsFollowing(slot))
        {
            return (placing == Placing.Leading) || Move(slot, Backward ? Earliest(bounds, slot, true) : Latest(bounds, slot, true));
        }

        return (placing == Placing.Leading) && ConstraintRules.IsMoving(Tasks[slot].Task) && Move(slot, Backward ? Latest(bounds, slot, false) : Earliest(bounds, slot, false));
    }

    private (DateTime Start, bool Refits) Earliest(TaskBounds bounds, int slot, bool following)
    {
        var task = Tasks[slot].Task;
        var work = draft.WorkAt(slot);
        if (ConstraintRules.FixedStart(work, task) is { } fixedStart)
        {
            return (fixedStart, false);
        }

        var (startBound, finishBound) = bounds.Lower(slot);
        var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
        finishBound = ScheduleRules.Max(finishBound, lowerFinish);
        var earliest = ScheduleRules.EarliestStart(work, task, ScheduleRules.Max(startBound, lowerStart), finishBound);
        var target = task.Start;
        if (earliest is { } start)
        {
            if (task.Mode == GanttTaskMode.AsSoonAsPossible)
            {
                held.Add(slot);
                target = start;
            }
            else if ((work.Compare(start, task.Start) > 0) || IsShort(work, task, finishBound))
            {
                target = start;
            }
        }

        if (following && (bounds.Expected(slot) is var (expected, _)) && (work.Compare(target, expected) > 0))
        {
            return (expected, true);
        }

        return ((ConstraintRules.LatestStart(work, task) is { } latest) && (work.Compare(target, latest) > 0) ? latest : target, false);
    }

    private (DateTime Start, bool Refits) Latest(TaskBounds bounds, int slot, bool following)
    {
        var task = Tasks[slot].Task;
        var work = draft.WorkAt(slot);
        if (ConstraintRules.FixedStart(work, task) is { } fixedStart)
        {
            return (fixedStart, false);
        }

        var (upper, passed) = bounds.Upper(slot);
        var target = task.Start;
        if (ScheduleRules.Min(upper, ConstraintRules.LatestStart(work, task)) is { } start)
        {
            if (task.Mode == GanttTaskMode.AsLateAsPossible)
            {
                held.Add(slot);
                target = start;
            }
            else if (passed || (work.Compare(start, task.Start) < 0))
            {
                target = start;
            }
        }

        if (following && (bounds.Expected(slot) is var (expected, _)) && (work.Compare(target, expected) < 0))
        {
            return (expected, true);
        }

        var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
        return ((ScheduleRules.EarliestStart(work, task, lowerStart, lowerFinish) is { } earliest) && (work.Compare(target, earliest) < 0) ? earliest : target, passed);
    }

    private static bool IsShort(WorkCalendar work, GanttTask task, DateTime? finishBound) =>
        (finishBound is { } bound) && (work.Compare(task.Finish, bound) < 0);

    private bool Move(int slot, (DateTime Start, bool Refits) target)
    {
        var task = Tasks[slot].Task;
        if ((target.Start == task.Start) && !target.Refits)
        {
            return false;
        }

        var (start, finish) = ScheduleRules.MoveTo(draft.WorkAt(slot), task, target.Start);
        if ((start == task.Start) && (finish == task.Finish))
        {
            return false;
        }

        draft.Write(slot, task with { Start = start, Finish = finish }, GanttChangeParts.Dates);
        changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Dates);
        pushed.Add(slot);
        return true;
    }

    private bool Aggregate(int slot)
    {
        var span = Tasks.Tighten(slot);
        var group = Tasks[slot].Task;
        var progress = Tasks[slot].Totals.Progress;
        var parts = GanttChangeParts.None;
        if ((span.Start != group.Start) || (span.Finish != group.Finish))
        {
            parts |= GanttChangeParts.Dates;
        }

        if (progress != group.Progress)
        {
            parts |= GanttChangeParts.Progress;
        }

        if (parts != GanttChangeParts.None)
        {
            draft.Write(slot, group with { Start = span.Start, Finish = span.Finish, Progress = progress }, parts);
            changes.Tasks.MarkUpdated(group.Id, parts);
        }

        return parts != GanttChangeParts.None;
    }

    private IEnumerable<int> Slots() => Tasks.Subtree(TaskTable.Root).Skip(1);

    private IEnumerable<int> Present(IEnumerable<int> slots) => slots.Where(x => (x != TaskTable.Root) && (Tasks.At(x) is not null));

    private IEnumerable<int> Parents(IEnumerable<int> slots) => slots.Select(x => Tasks[x].Parent).Where(static x => x != TaskTable.Root);
}
