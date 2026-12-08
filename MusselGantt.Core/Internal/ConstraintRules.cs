namespace MusselGantt.Internal;

internal static class ConstraintRules
{
    public static bool IsMoving(GanttTask task) => (task.Mode != GanttTaskMode.Manual) && (task.Progress == 0);

    public static GanttTaskEnd EndOf(GanttConstraintType type) =>
        type is GanttConstraintType.StartNoEarlierThan or GanttConstraintType.StartNoLaterThan or GanttConstraintType.MustStartOn ? GanttTaskEnd.Start : GanttTaskEnd.Finish;

    public static DateOnly Effective(WorkCalendar work, GanttConstraint constraint)
    {
        if (work.IsWorking(constraint.Date))
        {
            return constraint.Date;
        }

        return constraint.Type is GanttConstraintType.StartNoEarlierThan or GanttConstraintType.FinishNoEarlierThan or GanttConstraintType.MustStartOn
            ? work.Add(constraint.Date, 1)
            : work.Add(constraint.Date, -1);
    }

    public static (DateOnly? Start, DateOnly? Finish) Lower(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.StartNoEarlierThan } constraint => (Effective(work, constraint), null),
        { Type: GanttConstraintType.FinishNoEarlierThan } constraint => (null, Effective(work, constraint)),
        _ => (null, null)
    };

    public static DateOnly? LatestStart(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.StartNoLaterThan } constraint => Effective(work, constraint),
        { Type: GanttConstraintType.FinishNoLaterThan } constraint => ScheduleRules.StartFor(work, task, Effective(work, constraint)),
        _ => null
    };

    public static DateOnly? FixedStart(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.MustStartOn } constraint => Effective(work, constraint),
        { Type: GanttConstraintType.MustFinishOn } constraint => ScheduleRules.StartFor(work, task, Effective(work, constraint)),
        _ => null
    };

    public static DateOnly? LatestFinish(WorkCalendar work, GanttTask task) => task.Constraint switch
    {
        { Type: GanttConstraintType.FinishNoLaterThan or GanttConstraintType.MustFinishOn } constraint => Effective(work, constraint),
        { Type: GanttConstraintType.StartNoLaterThan or GanttConstraintType.MustStartOn } constraint => ScheduleRules.MoveTo(work, task, Effective(work, constraint)).Finish,
        _ => null
    };

    public static GanttViolation? Check(WorkCalendar work, GanttTask task)
    {
        if (task.Constraint is not { } constraint)
        {
            return null;
        }

        var date = constraint.Date;
        var satisfied = constraint.Type switch
        {
            GanttConstraintType.StartNoEarlierThan => task.Start >= date,
            GanttConstraintType.StartNoLaterThan => task.Start <= date,
            GanttConstraintType.FinishNoEarlierThan => task.Finish >= date,
            GanttConstraintType.FinishNoLaterThan => task.Finish <= date,
            GanttConstraintType.MustStartOn => (task.Start == date) || (task.Start == Effective(work, constraint)),
            _ => (task.Finish == date) || (task.Finish == Effective(work, constraint))
        };
        return satisfied ? null : new GanttViolation(task.Id, EndOf(constraint.Type), date, null, constraint);
    }
}
