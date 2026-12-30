namespace MusselGantt.Internal;

internal static class ConstraintRules
{
    public static bool IsMoving(GanttTask task) => (task.Mode != GanttTaskMode.Manual) && (task.Progress == 0);

    public static bool IsFollowing(GanttTask task, GanttTaskMode mode) =>
        (task.Mode == mode) && (task.Progress == 0) && (task.Constraint is not { Type: GanttConstraintType.MustStartOn or GanttConstraintType.MustFinishOn });

    public static GanttTaskEnd EndOf(GanttConstraintType type) =>
        type is GanttConstraintType.StartNoEarlierThan or GanttConstraintType.StartNoLaterThan or GanttConstraintType.MustStartOn ? GanttTaskEnd.Start : GanttTaskEnd.Finish;

    public static bool AtFinish(GanttConstraintType type, bool milestone) => milestone || (EndOf(type) == GanttTaskEnd.Finish);

    public static DateTime Effective(WorkCalendar work, GanttTask task, GanttConstraint constraint)
    {
        var side = ScheduleRules.SideOf(EndOf(constraint.Type), task.Kind == GanttTaskKind.Milestone);
        var snapped = work.Snap(constraint.Date, side);
        return (side == TimeSide.Point) && (snapped != constraint.Date) && (constraint.Type is GanttConstraintType.StartNoLaterThan or GanttConstraintType.FinishNoLaterThan or GanttConstraintType.MustFinishOn)
            ? work.Snap(constraint.Date, TimeSide.Finish)
            : snapped;
    }

    public static (DateTime? Start, DateTime? Finish) Lower(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.StartNoEarlierThan } constraint => (Effective(work, task, constraint), null),
        { Type: GanttConstraintType.FinishNoEarlierThan } constraint => (null, Effective(work, task, constraint)),
        _ => (null, null)
    };

    public static DateTime? LatestStart(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.StartNoLaterThan } constraint => Effective(work, task, constraint),
        { Type: GanttConstraintType.FinishNoLaterThan } constraint => ScheduleRules.StartFor(work, task, Effective(work, task, constraint), false),
        _ => null
    };

    public static DateTime? FixedStart(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.MustStartOn } constraint => Effective(work, task, constraint),
        { Type: GanttConstraintType.MustFinishOn } constraint => ScheduleRules.StartFor(work, task, Effective(work, task, constraint), false),
        _ => null
    };

    public static DateTime? LatestFinish(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.FinishNoLaterThan or GanttConstraintType.MustFinishOn } constraint => Effective(work, task, constraint),
        { Type: GanttConstraintType.StartNoLaterThan or GanttConstraintType.MustStartOn } constraint => ScheduleRules.MoveTo(work, task, Effective(work, task, constraint)).Finish,
        _ => null
    };

    public static DateTime? Meeting(WorkCalendar work, GanttTask task, GanttConstraint constraint)
    {
        try
        {
            var date = Effective(work, task, constraint);
            return work.Compare(EndOf(constraint.Type) == GanttTaskEnd.Start ? task.Start : task.Finish, date) == 0 ? date : null;
        }
        catch (GanttException)
        {
            return null;
        }
    }

    public static GanttViolation? Check(WorkCalendar work, GanttTask task)
    {
        if (task.Constraint is not { } constraint)
        {
            return null;
        }

        var date = constraint.Date;
        var satisfied = constraint.Type switch
        {
            GanttConstraintType.StartNoEarlierThan => work.Compare(task.Start, date) >= 0,
            GanttConstraintType.StartNoLaterThan => work.Compare(task.Start, date) <= 0,
            GanttConstraintType.FinishNoEarlierThan => work.Compare(task.Finish, date) >= 0,
            GanttConstraintType.FinishNoLaterThan => work.Compare(task.Finish, date) <= 0,
            GanttConstraintType.MustStartOn => work.Compare(task.Start, date) == 0,
            _ => work.Compare(task.Finish, date) == 0
        };
        return satisfied ? null : new GanttViolation(task.Id, EndOf(constraint.Type), date, null, constraint);
    }
}
