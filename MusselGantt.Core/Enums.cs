namespace MusselGantt;

public enum GanttTaskKind
{
    Task,
    Milestone
}

public enum GanttTaskMode
{
    Auto,
    Manual,
    AsSoonAsPossible,
    AsLateAsPossible
}

public enum GanttSchedulingDirection
{
    Forward,
    Backward
}

public enum GanttConstraintType
{
    StartNoEarlierThan,
    StartNoLaterThan,
    FinishNoEarlierThan,
    FinishNoLaterThan,
    MustStartOn,
    MustFinishOn
}

public enum GanttTaskStatus
{
    NotStarted,
    InProgress,
    Completed
}

public enum GanttScheduleState
{
    OnSchedule,
    Late,
    Ahead
}

public enum GanttLateReason
{
    Start,
    Progress,
    Finish
}

public enum GanttScheduleReasonKind
{
    Predecessor,
    Constraint,
    Child,
    Manual,
    Started,
    AsPlaced,
    Successor
}

public enum GanttTaskEnd
{
    Start,
    Finish
}

public enum GanttDependencyType
{
    FinishToStart,
    StartToStart,
    FinishToFinish,
    StartToFinish
}

public enum GanttLagUnit
{
    WorkingDays,
    CalendarDays,
    WorkingHours,
    WorkingMinutes,
    WorkingWeeks,
    WorkingMonths,
    Percent
}

public enum GanttDurationUnit
{
    WorkingDays,
    WorkingHours,
    WorkingMinutes
}

public enum GanttDayKind
{
    Default,
    NonWorking,
    Working
}

public enum GanttChangeOrigin
{
    User,
    Api,
    Undo,
    Redo,
    Load
}

[Flags]
public enum GanttChangeParts
{
    None = 0,
    Dates = 1,
    Progress = 2,
    Name = 4,
    Kind = 8,
    Mode = 16,
    Parent = 32,
    Order = 64,
    Notes = 128,
    Color = 256,
    Assignments = 512,
    Data = 1024,
    Type = 2048,
    Lag = 4096,
    Deadline = 8192,
    Constraint = 16384,
    Calendar = 32768,
    Units = 65536
}

public enum GanttHistoryMode
{
    Record,
    Skip,
    Merge
}

public enum GanttNumbering
{
    Row,
    Wbs
}

public enum GanttColorMode
{
    Group,
    Task,
    Resource
}

public enum GanttColorKind
{
    Color,
    Palette,
    TaskDefault,
    GroupDefault
}

public enum GanttColumnKind
{
    Number,
    Name,
    Duration,
    Start,
    Finish,
    Predecessors,
    Resources,
    Progress,
    Mode,
    Notes,
    Custom,
    Slack,
    BaselineStart,
    BaselineFinish,
    StartVariance,
    FinishVariance,
    Deadline,
    Constraint,
    ConstraintDate,
    Calendar,
    IgnoreResourceCalendars
}
