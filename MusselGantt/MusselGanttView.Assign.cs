namespace MusselGantt;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private bool Assigns => DropEnabled && !ReadOnly;

    internal ScriptDrag DragAssign(AssignRequest request)
    {
        var started = Clock.GetTimestamp();
        return AssignTarget(request) is { } id
            ? AnswerDrag(started, request, [id], () => PlanAssign(request, id), id)
            : new ScriptDrag(Axis.Origin.DayNumber, Axis.DayWidth, rowStamp, []);
    }

    internal Task<ScriptCommitResult> CommitAssignAsync(AssignRequest request, int rejectionsSeen, GanttSelection? selection)
    {
        List<string> ids = [];
        return CommitAsync(
            GanttOperation.Assign,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                var id = AssignTarget(request);
                ids = id is null ? [] : [id];
                return PlanAssign(request, id);
            },
            async changes =>
            {
                var args = new GanttTaskChangingEventArgs(GanttOperation.Assign, ids, changes);
                await TaskChanging.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskChanged.InvokeAsync(new GanttTaskChangedEventArgs(GanttOperation.Assign, ids, changes)));
    }

    private string? AssignTarget(AssignRequest request)
    {
        if (request.TaskId is not null)
        {
            return request.TaskId;
        }

        return (request.RowStamp == rowStamp) && (request.Row >= 0) && (request.Row < layout.Count) && (layout[request.Row] is var row and >= 0) ? Gantt.Snapshot.Tasks[row].Id : null;
    }

    private CommitPlan PlanAssign(AssignRequest request, string? taskId)
    {
        var current = Gantt.Snapshot;
        return Plan(
            AssignRefusal(current, request.ResourceId, taskId),
            editor =>
            {
                if (!editor.HasResource(request.ResourceId))
                {
                    var color = (request.Color is { } given) && ColorValues.IsColor(given) ? given : null;
                    editor.AddResource(new GanttResource { Id = request.ResourceId, Name = request.Name ?? string.Empty, Color = color }, null);
                }

                var target = editor.Find(taskId!)!;
                editor.ReplaceTask(target with { Assignments = target.Assignments.Add(new GanttAssignment(request.ResourceId, request.Units)) });
            },
            correction: GanttOperation.Assign,
            taskIds: [taskId ?? string.Empty]);
    }

    private GanttReason? AssignRefusal(GanttSnapshot current, string resourceId, string? taskId)
    {
        if (!Assigns)
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        if ((taskId is null) || (current.Find(taskId) is not { } task))
        {
            return Reason(GanttReasonKind.Changed);
        }

        if (!Allows(taskId, GanttTaskPermissions.Other))
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        return Assigned(task, resourceId) ? new GanttReason(GanttReasonKind.AlreadyAssigned) { Arguments = [ResourceName(current, resourceId)] } : null;
    }

    private static string ResourceName(GanttSnapshot current, string id) =>
        (current.FindResource(id) is { } resource) && (resource.Name.Length > 0) ? resource.Name : id;
}
