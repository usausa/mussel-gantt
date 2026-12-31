namespace MusselGantt;

public enum GanttLayout
{
    Both,
    Table,
    Timeline
}

public enum GanttGridLines
{
    None,
    Lower,
    Upper,
    Both
}

[Flags]
public enum GanttBarLabels
{
    None = 0,
    Progress = 1,
    Resources = 2,
    Name = 4
}

public enum GanttProgressDate
{
    StatusDate,
    Today
}

public enum GanttPrecision
{
    Day,
    Hour
}

public enum GanttFiscalYearNaming
{
    EndYear,
    StartYear
}

public enum GanttSortMode
{
    Ascending,
    Descending
}

public enum GanttSnapUnit
{
    Auto,
    Minutes,
    Hours,
    Days,
    Weeks,
    Months
}

public enum GanttViewMode
{
    Tasks,
    Resources
}

public readonly record struct GanttTimeRange(DateTime Start, DateTime End);

public readonly record struct GanttSnap(int Count, GanttSnapUnit Unit);

public readonly record struct GanttScrollPosition(DateTime Date, double Top);

public readonly record struct GanttLegendItem(string Id, string Name, string Color);

public enum GanttCommitMode
{
    Optimistic,
    Wait
}

public enum GanttOperation
{
    Move,
    Start,
    Finish,
    Progress,
    AddTask,
    Connect,
    Reconnect,
    EditDependency,
    Delete,
    Paste,
    Cell,
    Command,
    Reorder,
    Fill,
    Drop,
    Assign
}

public enum GanttValidationMode
{
    Stay,
    Revert
}

[Flags]
public enum GanttTaskPermissions
{
    None = 0,
    Dates = 1,
    Progress = 2,
    Dependencies = 4,
    Other = 8,
    Constraints = 16,
    All = Dates | Progress | Dependencies | Other | Constraints
}

[Flags]
public enum GanttDependencyTypes
{
    None = 0,
    FinishToStart = 1,
    StartToStart = 2,
    FinishToFinish = 4,
    StartToFinish = 8,
    All = FinishToStart | StartToStart | FinishToFinish | StartToFinish
}

public enum GanttElementKind
{
    Bar,
    Row,
    Dependency,
    Background
}

public sealed record GanttSelection
{
    public static GanttSelection Empty { get; } = new();

    public IReadOnlyList<string> TaskIds { get; init; } = [];

    public IReadOnlyList<GanttDependencyKey> Dependencies { get; init; } = [];

    public string? ActiveTaskId { get; init; }

    public string? ActiveColumnId { get; init; }

    public bool WholeRows { get; init; }
}

public sealed record GanttMarker
{
    public required DateTime Start { get; init; }

    public DateTime? Finish { get; init; }

    public string Text { get; init; } = string.Empty;

    public string? Color { get; init; }
}

public sealed record GanttBaseline
{
    public required GanttSnapshot Snapshot { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Color { get; init; }
}

public sealed class GanttTaskCorrectionContext
{
    internal GanttTaskCorrectionContext(GanttOperation operation, GanttTask? before, GanttTask after, GanttSnapshot snapshot, string? value)
    {
        Operation = operation;
        Before = before;
        After = after;
        Snapshot = snapshot;
        Value = value;
    }

    public GanttOperation Operation { get; }

    public GanttTask? Before { get; }

    public GanttTask After { get; }

    public GanttSnapshot Snapshot { get; }

    public string? Value { get; }
}

public sealed class GanttTaskValidationContext
{
    internal GanttTaskValidationContext(GanttOperation operation, IReadOnlyList<string> taskIds, GanttChangedEventArgs changes, GanttSnapshot snapshot, string? value)
    {
        Operation = operation;
        TaskIds = taskIds;
        Changes = changes;
        Snapshot = snapshot;
        Value = value;
    }

    public GanttOperation Operation { get; }

    public IReadOnlyList<string> TaskIds { get; }

    public GanttChangedEventArgs Changes { get; }

    public GanttSnapshot Snapshot { get; }

    public string? Value { get; }
}
