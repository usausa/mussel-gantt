namespace MusselGantt;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly TimeSpan HeavyDrag = TimeSpan.FromMilliseconds(16);

    private DragPlan? dragPlan;

    private TimeProvider Clock => TimeProvider ?? TimeProvider.System;

    internal ScriptDrag DragTask(DragRequest request, GanttSelection? selection)
    {
        var started = Clock.GetTimestamp();
        var ids = DraggedIds(request, Normalize(selection ?? Selection).TaskIds);
        return AnswerDrag(started, request, ids, () => PlanDrag(request, ids), request.Id);
    }

    internal ScriptDrag DragAddTask(NewTaskRequest request) =>
        AnswerDrag(Clock.GetTimestamp(), request, [], () => PlanAddTask(request, Gantt.TemporaryTaskId, out _));

    internal ScriptDrag DragDrop(DropRequest request) =>
        AnswerDrag(Clock.GetTimestamp(), request, [], () => PlanDrop(request, Gantt.TemporaryTaskId, out _));

    private ScriptDrag AnswerDrag(long started, object request, List<string> ids, Func<CommitPlan> plan, string? draggedId = null)
    {
        var source = Gantt.Snapshot;
        if ((dragPlan is not { } last) || !last.Request.Equals(request) || !ReferenceEquals(last.Source, source) || !last.Ids.SequenceEqual(ids, StringComparer.Ordinal))
        {
            last = new DragPlan(request, ids, source, plan());
            dragPlan = last;
        }

        var preview = last.Plan.Preview;
        var own = (draggedId ?? last.Plan.CreatedId) is { } id ? preview?.After.RowOf(id) ?? -1 : -1;
        return new ScriptDrag(Axis.Origin.DayNumber, Axis.DayWidth, rowStamp, preview is null ? [] : GhostsOf(preview))
        {
            Task = own < 0 ? null : GhostOf(preview!.After, own),
            Dates = own < 0 ? null : DatesOf(preview!.After, own),
            Links = preview is null ? [] : GhostLinksOf(preview),
            Reason = last.Plan.Rejection is { } rejection ? Gantt.EffectiveOptions.Localize(rejection).Message : null,
            Heavy = Clock.GetElapsedTime(started) > HeavyDrag
        };
    }

    private List<string> DraggedIds(DragRequest request, IReadOnlyList<string> selected) =>
        request.Operation == GanttOperation.Move ? MovedRoots(request.Id, selected) : [request.Id];

    private CommitPlan PlanDrag(DragRequest request, List<string> ids)
    {
        if (request.Operation != GanttOperation.Move)
        {
            return PlanTask(request.Operation, request.Id, request.Value, request.CalendarDays, request.StartVersion);
        }

        var (refusal, assignments) = ids.Count == 1 ? Reassignment(request.Id, request.FromRow, request.ToRow, request.RowStamp) : (null, null);
        return refusal is null ? PlanMove(request.Id, ids, request.Value, request.CalendarDays, request.StartVersion, assignments) : Plan(refusal, static _ => { });
    }

    private ScriptDates DatesOf(GanttSnapshot after, int row)
    {
        var place = Place;
        var task = after.Tasks[row];
        var duration = DurationValue(after.DurationAt(row), after.WorkAt(row).WorkingTime(task.Start, task.Finish));
        return new ScriptDates(place.StartValue(task), place.FinishValue(task), [TimePlace.Minutes(task.Start), TimePlace.Minutes(task.Finish)], duration);
    }

    private List<ScriptGhost> GhostsOf(GanttPreview preview)
    {
        var ghosts = new List<ScriptGhost>();
        if (!preview.HasChanges || !ShowsTimeline || (layout.Count == 0))
        {
            return ghosts;
        }

        for (var index = RenderFirst; index <= RenderLast; index++)
        {
            var row = layout[index];
            if (row >= 0)
            {
                AddGhost(ghosts, preview, row, index, 0);
            }
            else if (row == RowLayout.TotalRow)
            {
                AddTotalGhost(ghosts, preview, index);
            }
            else
            {
                foreach (var (stacked, lane) in layout.LanesAt(index))
                {
                    AddGhost(ghosts, preview, stacked, index, lane);
                }
            }
        }

        return ghosts;
    }

    private void AddGhost(List<ScriptGhost> ghosts, GanttPreview preview, int row, int index, int lane)
    {
        var id = snapshot.Tasks[row].Id;
        if (preview.After.Find(id) is not { } task)
        {
            return;
        }

        var moved = Moved(preview, task) is not null;
        if (moved || (BarRow(row).Violated != Violated(preview.After, id)))
        {
            ghosts.Add(GhostOf(preview.After, preview.After.RowOf(id)) with { Row = index, Lane = lane, Still = !moved });
        }
    }

    private static bool Violated(GanttSnapshot source, string id) => !source.HasChildren(id) && !source.GetTaskViolations(id).IsEmpty;

    private void AddTotalGhost(List<ScriptGhost> ghosts, GanttPreview preview, int index)
    {
        var (before, after) = (preview.Before, preview.After);
        if (((before.Start != after.Start) || (before.Finish != after.Finish)) && (after.Start is { } start) && (after.Finish is { } finish) && (TotalBar() is { } drawn))
        {
            ghosts.Add(GhostOf(TotalShape(after, start, finish), drawn) with { Row = index });
        }
    }

    private ScriptGhost GhostOf(GanttSnapshot after, int row)
    {
        var task = after.Tasks[row];
        var shape = ShapeOf(after, task, row) with { Id = task.Id, Violated = Violated(after, task.Id) };
        return GhostOf(shape, snapshot.RowOf(task.Id) is >= 0 and var drawn ? BarRow(drawn) : shape with { Classes = TaskClasses.Join(null, task.Progress, null, false) });
    }

    private static ScriptGhost GhostOf(BarRowData shape, BarRowData drawn) =>
        new(drawn.Id, shape.Shape, GanttBarRow.ClassesOf(shape with { Classes = drawn.Classes }, false), Math.Round(shape.Left, 2), Math.Round(shape.Right, 2), Math.Round(shape.Done, 2))
        {
            Progress = shape.Progress,
            Color = drawn.Color
        };

    private List<ScriptGhostLink> GhostLinksOf(GanttPreview preview)
    {
        var lines = new List<ScriptGhostLink>();
        if (preview.HasChanges && ShowDependencies && ShowsTimeline && (layout.Count > 0))
        {
            foreach (var link in layout.LinksCrossing(RenderFirst))
            {
                AddGhostLink(lines, preview, link.Dependency);
            }

            foreach (var link in layout.LinksStartingIn(RenderFirst, RenderLast))
            {
                AddGhostLink(lines, preview, link.Dependency);
            }
        }

        return lines;
    }

    private void AddGhostLink(List<ScriptGhostLink> lines, GanttPreview preview, GanttDependency drawn)
    {
        var after = preview.After;
        if (after.Index.Tasks.LinkOf(drawn.Key) is not { } link)
        {
            return;
        }

        var from = after.RowOf(link.From);
        var to = after.RowOf(link.To);
        if ((Moved(preview, after.Tasks[from]) is null) && (Moved(preview, after.Tasks[to]) is null))
        {
            return;
        }

        var (exitRight, enterLeft) = SidesOf(link.Dependency.Type);
        lines.Add(new ScriptGhostLink(drawn.PredecessorId, drawn.SuccessorId, layout.AnchorOf(drawn.PredecessorId), layout.AnchorOf(drawn.SuccessorId), Math.Round(EndX(after, from, exitRight), 2), Math.Round(EndX(after, to, !enterLeft), 2))
        {
            ExitRight = exitRight,
            EnterLeft = enterLeft,
            Bad = after.IsViolated(link)
        });
    }

    private sealed record DragPlan(object Request, List<string> Ids, GanttSnapshot Source, CommitPlan Plan);
}
