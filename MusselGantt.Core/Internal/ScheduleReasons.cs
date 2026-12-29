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

        var links = TaskPaths.DrivingLinks(snapshot, row);
        links.Sort(static (x, y) => x.Link.Order.CompareTo(y.Link.Order));
        var builder = ImmutableArray.CreateBuilder<GanttScheduleReason>(links.Count + 1);
        foreach (var (link, end, bound) in links)
        {
            builder.Add(new GanttScheduleReason(task.Id, GanttScheduleReasonKind.Predecessor, end, bound, link.Dependency, null, null));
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
