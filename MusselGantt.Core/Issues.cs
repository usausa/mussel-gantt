namespace MusselGantt;

using System.Collections.Immutable;

public enum GanttIssueSeverity
{
    Error,
    Warning
}

public enum GanttIssueKind
{
    DuplicateId,
    InvalidParent,
    MilestoneWithChildren,
    MissingDates,
    InvalidFinish,
    InvalidProgress,
    InvalidDependency,
    DuplicateDependency,
    GroupSuccessor,
    Cycle,
    LagOutOfRange,
    InvalidAssignment,
    InvalidCalendar,
    InvalidColor,
    UnreadableData,
    InvalidDeadline,
    InvalidConstraint,
    InvalidResourceParent,
    InvalidUnits
}

public sealed record GanttIssue(GanttIssueSeverity Severity, GanttIssueKind Kind, string? Message)
{
    public string? TaskId { get; init; }

    public GanttDependencyKey? Dependency { get; init; }

    public string? ResourceId { get; init; }

    public ImmutableArray<string> Arguments { get; init; } = [];
}

public enum GanttReasonKind
{
    Unreadable,
    OutOfRange,
    MissingTask,
    SelfOrFamily,
    Duplicate,
    Cycle,
    GroupSuccessor,
    FinishBeforeStart,
    Changed,
    Canceled,
    NotAllowed,
    TooLarge,
    App,
    FixedByConstraint,
    FixedByMode,
    AlreadyAssigned,
    FinishFixedByMode,
    DependencyTypeNotAllowed
}

public sealed record GanttReason(GanttReasonKind Kind, string? Message = null)
{
    public ImmutableArray<string> Arguments { get; init; } = [];
}

public sealed record GanttViolation(string TaskId, GanttTaskEnd End, DateTime Required, GanttDependency? Dependency, GanttConstraint? Constraint);

public sealed record GanttScheduleReason(string TaskId, GanttScheduleReasonKind Kind, GanttTaskEnd End, DateTime Date, GanttDependency? Dependency, GanttConstraint? Constraint, string? ChildId);

public sealed record GanttScheduleStatus(GanttScheduleState State, int ExpectedProgress, double Days, GanttLateReason? Reason = null);
