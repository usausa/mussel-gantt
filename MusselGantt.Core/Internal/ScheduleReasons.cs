namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class ScheduleReasons
{
    public static ImmutableArray<GanttScheduleReason> Find(GanttSnapshot snapshot, int row)
    {
        var task = snapshot.Tasks[row];
        if (snapshot.SizeAt(row) > 1)
        {
            return OfGroup(snapshot, task, row);
        }

        if (!ConstraintRules.IsMoving(task))
        {
            return [new GanttScheduleReason(task.Id, task.Mode == GanttTaskMode.Manual ? GanttScheduleReasonKind.Manual : GanttScheduleReasonKind.Started, GanttTaskEnd.Start, task.Start, null, null, null)];
        }

        var backward = snapshot.SchedulingDirection == GanttSchedulingDirection.Backward;
        var following = ConstraintRules.IsFollowing(task, backward ? GanttTaskMode.AsSoonAsPossible : GanttTaskMode.AsLateAsPossible);
        var builder = ImmutableArray.CreateBuilder<GanttScheduleReason>();
        if (!backward || following)
        {
            AddLinks(builder, task, GanttScheduleReasonKind.Predecessor, TaskPaths.DrivingLinks(snapshot, row));
        }

        if (backward || following)
        {
            AddLinks(builder, task, GanttScheduleReasonKind.Successor, TaskPaths.HoldingLinks(snapshot, row));
        }

        if ((task.Constraint is { } constraint) && (ConstraintRules.Meeting(snapshot.WorkAt(row), task, constraint) is { } date))
        {
            builder.Add(new GanttScheduleReason(task.Id, GanttScheduleReasonKind.Constraint, ConstraintRules.EndOf(constraint.Type), date, null, constraint, null));
        }

        if (builder.Count == 0)
        {
            builder.Add(new GanttScheduleReason(task.Id, GanttScheduleReasonKind.AsPlaced, GanttTaskEnd.Start, task.Start, null, null, null));
        }

        return builder.DrainToImmutable();
    }

    private static void AddLinks(ImmutableArray<GanttScheduleReason>.Builder builder, GanttTask task, GanttScheduleReasonKind kind, List<(GanttLink Link, GanttTaskEnd End, DateTime Bound)> links)
    {
        links.Sort(static (x, y) => x.Link.Order.CompareTo(y.Link.Order));
        foreach (var (link, end, bound) in links)
        {
            builder.Add(new GanttScheduleReason(task.Id, kind, end, bound, link.Dependency, null, null));
        }
    }

    private static ImmutableArray<GanttScheduleReason> OfGroup(GanttSnapshot snapshot, GanttTask group, int row)
    {
        var builder = ImmutableArray.CreateBuilder<GanttScheduleReason>();
        foreach (var child in TaskPaths.Children(snapshot, row))
        {
            var task = snapshot.Tasks[child];
            if (task.Start == group.Start)
            {
                builder.Add(new GanttScheduleReason(group.Id, GanttScheduleReasonKind.Child, GanttTaskEnd.Start, task.Start, null, null, task.Id));
            }
        }

        foreach (var child in TaskPaths.Children(snapshot, row))
        {
            var task = snapshot.Tasks[child];
            if (task.Finish == group.Finish)
            {
                builder.Add(new GanttScheduleReason(group.Id, GanttScheduleReasonKind.Child, GanttTaskEnd.Finish, task.Finish, null, null, task.Id));
            }
        }

        return builder.DrainToImmutable();
    }
}
