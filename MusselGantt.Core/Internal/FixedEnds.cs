namespace MusselGantt.Internal;

internal static class FixedEnds
{
    public static GanttReasonKind? Find(GanttSnapshot snapshot, IEnumerable<string> roots, bool start, bool finish)
    {
        var leaves = roots.SelectMany(x => TaskPaths.Leaves(snapshot, snapshot.RowOf(x))).ToList();
        bool[]? following = null;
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
            else if (start && (task.Mode == GanttTaskMode.AsSoonAsPossible) && IsStartFixed(snapshot, row) && ((leaves.Count == 1) || !(following ??= TaskPaths.Following(snapshot, leaves))[row]))
            {
                return GanttReasonKind.FixedByMode;
            }
        }

        return null;
    }

    private static bool IsStartFixed(GanttSnapshot snapshot, int row)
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

                bound = true;
            }
        }

        return bound;
    }
}
