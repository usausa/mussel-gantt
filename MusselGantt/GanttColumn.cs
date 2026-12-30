namespace MusselGantt;

using System.Collections.Immutable;

using Microsoft.AspNetCore.Components;

public sealed record GanttColumn
{
    public required GanttColumnKind Kind { get; init; }

    public string? Key { get; init; }

    public string? Header { get; init; }

    public double Width { get; init; } = 100;

    public bool Visible { get; init; } = true;

    public bool CanHide { get; init; } = true;

    public RenderFragment<GanttTask>? Template { get; init; }

    public Func<GanttTask, IComparable?>? SortValue { get; init; }

    public static ImmutableArray<GanttColumn> Defaults { get; } =
    [
        new() { Kind = GanttColumnKind.Number, Width = 48 },
        new() { Kind = GanttColumnKind.Name, Width = 240 },
        new() { Kind = GanttColumnKind.Duration, Width = 64 },
        new() { Kind = GanttColumnKind.Start, Width = 120 },
        new() { Kind = GanttColumnKind.Finish, Width = 120 },
        new() { Kind = GanttColumnKind.Predecessors, Width = 96 },
        new() { Kind = GanttColumnKind.Resources, Width = 120 },
        new() { Kind = GanttColumnKind.Progress, Width = 96 },
        new() { Kind = GanttColumnKind.Mode, Width = 56, Visible = false },
        new() { Kind = GanttColumnKind.Notes, Width = 160, Visible = false },
        new() { Kind = GanttColumnKind.Slack, Width = 64, Visible = false },
        new() { Kind = GanttColumnKind.BaselineStart, Width = 120, Visible = false },
        new() { Kind = GanttColumnKind.BaselineFinish, Width = 120, Visible = false },
        new() { Kind = GanttColumnKind.StartVariance, Width = 80, Visible = false },
        new() { Kind = GanttColumnKind.FinishVariance, Width = 80, Visible = false },
        new() { Kind = GanttColumnKind.Deadline, Width = 120, Visible = false },
        new() { Kind = GanttColumnKind.Constraint, Width = 150, Visible = false },
        new() { Kind = GanttColumnKind.ConstraintDate, Width = 120, Visible = false },
        new() { Kind = GanttColumnKind.Calendar, Width = 120, Visible = false },
        new() { Kind = GanttColumnKind.IgnoreResourceCalendars, Width = 80, Visible = false }
    ];

    public string Id => Key ?? Kind.ToString();
}
