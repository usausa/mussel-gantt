namespace MusselGantt.Internal;

internal static class FixedEnds
{
    public static GanttReasonKind? Find(GanttSnapshot snapshot, IEnumerable<string> roots, bool start, bool finish)
    {
        var leaves = roots.SelectMany(x => TaskPaths.Leaves(snapshot, snapshot.RowOf(x))).ToList();
        bool[]? reached = null;
        TaskBounds? bounds = null;
        foreach (var row in leaves)
        {
            var task = snapshot.Tasks[row];
            if (!ConstraintRules.IsMoving(task))
            {
                continue;
            }

            if (task.Constraint is { Type: GanttConstraintType.MustStartOn or GanttConstraintType.MustFinishOn } constraint)
            {
                if ((ConstraintRules.EndOf(constraint.Type) == GanttTaskEnd.Start ? start : finish) && (ConstraintRules.Check(snapshot.WorkAt(row), task) is null))
                {
                    return GanttReasonKind.FixedByConstraint;
                }
            }
            else if (start && (task.Mode == GanttTaskMode.AsSoonAsPossible) && IsStartFixed(snapshot, bounds ??= BoundsOf(snapshot), row) && (finish || IsSettled(snapshot, bounds, row)) && !IsMovedAlong(bounds, row, true))
            {
                return GanttReasonKind.FixedByMode;
            }
            else if (finish && (task.Mode == GanttTaskMode.AsLateAsPossible) && IsFinishFixed(snapshot, bounds ??= BoundsOf(snapshot), row) && (start || IsSettled(snapshot, bounds, row)) && !IsMovedAlong(bounds, row, false))
            {
                return GanttReasonKind.FinishFixedByMode;
            }
        }

        return null;

        bool IsMovedAlong(TaskBounds known, int row, bool forward) =>
            (leaves.Count > 1) && (known.IsFollowing(snapshot.Index.Rows.SlotAt(row)) || (reached ??= TaskPaths.Following(snapshot, leaves, forward))[row]);
    }

    private static bool IsSettled(GanttSnapshot snapshot, TaskBounds bounds, int row) =>
        !bounds.IsFollowing(snapshot.Index.Rows.SlotAt(row)) || (bounds.Expected(snapshot.Index.Rows.SlotAt(row)) is null);

    private static bool IsStartFixed(GanttSnapshot snapshot, TaskBounds bounds, int row)
    {
        var task = snapshot.Tasks[row];
        var milestone = task.Kind == GanttTaskKind.Milestone;
        var type = task.Constraint?.Type;
        if (!milestone && (type is GanttConstraintType.FinishNoEarlierThan or GanttConstraintType.FinishNoLaterThan))
        {
            return false;
        }

        var bound = type is GanttConstraintType.StartNoEarlierThan or GanttConstraintType.FinishNoEarlierThan;
        for (var current = row; current >= 0; current = snapshot.ParentAt(current))
        {
            foreach (var link in snapshot.IncomingAt(current))
            {
                if (ScheduleRules.Target(link.Dependency.Type, milestone) == GanttTaskEnd.Finish)
                {
                    return false;
                }

                bound = bound || (bounds.AnchorOf(link) is not null);
            }
        }

        return bound;
    }

    private static bool IsFinishFixed(GanttSnapshot snapshot, TaskBounds bounds, int row)
    {
        var task = snapshot.Tasks[row];
        var milestone = task.Kind == GanttTaskKind.Milestone;
        var type = task.Constraint?.Type;
        if (!milestone && (type is GanttConstraintType.StartNoEarlierThan or GanttConstraintType.StartNoLaterThan))
        {
            return false;
        }

        var bound = type is GanttConstraintType.StartNoLaterThan or GanttConstraintType.FinishNoLaterThan;
        for (var current = row; current >= 0; current = snapshot.ParentAt(current))
        {
            foreach (var link in snapshot.OutgoingAt(current))
            {
                if (ScheduleRules.IsFromFinish(link.Dependency.Type))
                {
                    bound = bound || (bounds.LatestAnchorOf(link) is not null);
                }
                else if (!milestone)
                {
                    return false;
                }
                else if (current == row)
                {
                    bound = bound || (bounds.LatestAnchorOf(link) is not null);
                }
            }
        }

        return bound;
    }

    private static TaskBounds BoundsOf(GanttSnapshot snapshot) =>
        new(snapshot.Index.Tasks, snapshot.CalendarIndex, snapshot.Index.WorkAt, snapshot.SchedulingDirection == GanttSchedulingDirection.Backward);
}
