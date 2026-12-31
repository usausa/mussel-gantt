namespace MusselGantt.Internal;

internal sealed class ViewColumns
{
    public ViewColumns(IReadOnlyList<GanttColumn> all, int frozen)
    {
        var shown = new List<GanttColumn>();
        var frozenCount = 0;
        for (var i = 0; i < all.Count; i++)
        {
            var column = all[i];
            if (!column.Visible && (column.Kind != GanttColumnKind.Number))
            {
                continue;
            }

            shown.Add(column);
            if (i < frozen)
            {
                frozenCount++;
            }
        }

        All = all;
        Shown = shown;
        FrozenCount = frozenCount;
        HasProgress = shown.Exists(static x => x.Kind == GanttColumnKind.Progress);
        HasSlack = shown.Exists(static x => x.Kind == GanttColumnKind.Slack);
        HasBaseline = shown.Exists(static x => x.Kind is GanttColumnKind.BaselineStart or GanttColumnKind.BaselineFinish or GanttColumnKind.StartVariance or GanttColumnKind.FinishVariance);
        Styles = [.. Enumerable.Range(0, shown.Count).Select(static i => $"width:var(--mussel-gantt-col-{i.ToString(System.Globalization.CultureInfo.InvariantCulture)})")];
    }

    public IReadOnlyList<string> Styles { get; }

    public IReadOnlyList<GanttColumn> All { get; }

    public IReadOnlyList<GanttColumn> Shown { get; }

    public int FrozenCount { get; }

    public bool HasProgress { get; }

    public bool HasSlack { get; }

    public bool HasBaseline { get; }

    public double FrozenWidth
    {
        get
        {
            var width = 0d;
            for (var i = 0; i < FrozenCount; i++)
            {
                width += Shown[i].Width;
            }

            return width;
        }
    }
}

internal enum RowKind
{
    Task,
    Total,
    Empty,
    Resource,
    Unassigned,
    Heading
}

internal readonly record struct RowHead(int Index, int Height, bool Expanded, string Number, string Predecessors, int Position, int SetSize);

internal sealed record TableRowItem(TableRowData Data, RowHead Head, ViewColumns Columns, object Key);

internal sealed record TableRowData(RowKind Kind, GanttTask? Task, int Level, bool Group, string Name)
{
    public bool Toggle { get; init; }

    public string? ResourceId { get; init; }

    public string? Heading { get; init; }

    public int Count { get; init; }

    public bool Overallocated { get; init; }

    public string Duration { get; init; } = string.Empty;

    public string Start { get; init; } = string.Empty;

    public string Finish { get; init; } = string.Empty;

    public string Resources { get; init; } = string.Empty;

    public int Progress { get; init; }

    public GanttTaskMode Mode { get; init; }

    public string Notes { get; init; } = string.Empty;

    public string Slack { get; init; } = string.Empty;

    public string BaselineStart { get; init; } = string.Empty;

    public string BaselineFinish { get; init; } = string.Empty;

    public string StartVariance { get; init; } = string.Empty;

    public string FinishVariance { get; init; } = string.Empty;

    public string Deadline { get; init; } = string.Empty;

    public string DeadlineEdit { get; init; } = string.Empty;

    public int DeadlineDay { get; init; }

    public string? DeadlineClock { get; init; }

    public string? DeadlineIssue { get; init; }

    public string Constraint { get; init; } = string.Empty;

    public string ConstraintDate { get; init; } = string.Empty;

    public string ConstraintDateEdit { get; init; } = string.Empty;

    public int ConstraintDay { get; init; }

    public string? ConstraintClock { get; init; }

    public string Calendar { get; init; } = string.Empty;

    public string IgnoreResourceCalendars { get; init; } = string.Empty;

    public string? StartIssue { get; init; }

    public string? FinishIssue { get; init; }

    public string? Late { get; init; }

    public string? Color { get; init; }

    public GanttTaskPermissions Permissions { get; init; }

    public string StartEdit { get; init; } = string.Empty;

    public int StartDay { get; init; }

    public int FinishDay { get; init; }

    public string? StartClock { get; init; }

    public string? FinishClock { get; init; }

    public string FinishEdit { get; init; } = string.Empty;

    public string ModeText { get; init; } = string.Empty;

    public string NotesText { get; init; } = string.Empty;

    public TentativeCells Tentative { get; init; }

    public string Classes { get; init; } = string.Empty;
}

[Flags]
internal enum TentativeCells
{
    None = 0,
    Start = 1,
    Finish = 2,
    Duration = 4
}

internal enum BarShape
{
    Bar,
    Dot,
    Diamond,
    Line
}

internal readonly record struct BaseShape(double Left, double Right, bool Mark);

internal sealed record BaseShapes(BaseShape? First, BaseShape? Second, BaseShape? Third)
{
    public (double Left, double Right) Reach =>
        (Math.Min(First?.Left ?? Double.MaxValue, Math.Min(Second?.Left ?? Double.MaxValue, Third?.Left ?? Double.MaxValue)),
        Math.Max(First?.Right ?? Double.MinValue, Math.Max(Second?.Right ?? Double.MinValue, Third?.Right ?? Double.MinValue)));

    public BaseShapes? In(double left, double right)
    {
        var (first, second, third) = (Shown(First), Shown(Second), Shown(Third));
        return (first ?? second ?? third) is null ? null : (first == First) && (second == Second) && (third == Third) ? this : new BaseShapes(first, second, third);

        BaseShape? Shown(BaseShape? shape) => (shape is { } value) && (value.Right >= left) && (value.Left <= right) ? shape : null;
    }
}

internal sealed record BarRowData(string Id, BarShape Shape, double Left, double Right, double Done)
{
    public bool Group { get; init; }

    public bool Manual { get; init; }

    public bool Violated { get; init; }

    public bool Filled { get; init; }

    public int Progress { get; init; }

    public string? Color { get; init; }

    public string Label { get; init; } = string.Empty;

    public double LabelX { get; init; }

    public string Tooltip { get; init; } = string.Empty;

    public long StartDay { get; init; }

    public long FinishDay { get; init; }

    public string? Calendar { get; init; }

    public string? Times { get; init; }

    public GanttTaskPermissions Permissions { get; init; } = GanttTaskPermissions.All;

    public GanttScheduleState Schedule { get; init; }

    public double Point { get; init; }

    public double? LateEnd { get; init; }

    public bool Critical { get; init; }

    public double? SlackEnd { get; init; }

    public BaseShapes? Baselines { get; init; }

    public RollupShapes? Rollup { get; init; }

    public double? DeadlineX { get; init; }

    public bool DeadlineMissed { get; init; }

    public double? ConstraintX { get; init; }

    public ConstraintSide ConstraintSide { get; init; }

    public bool ConstraintBad { get; init; }

    public bool Tentative { get; init; }

    public BarRowData? Origin { get; init; }

    public string Classes { get; init; } = string.Empty;
}

internal sealed record BarRowItem(BarRowData Data, int Index, int Top, int Lane, int Mark, int Resource, bool Dimmed, int RowHeight, string Hatch, object Key);

internal enum ConstraintSide
{
    Lower,
    Upper,
    Fixed
}
