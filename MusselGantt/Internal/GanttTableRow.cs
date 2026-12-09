namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttTableRow : ComponentBase
{
    private TableRowData? renderedData;

    private int renderedIndex = -1;

    private ViewColumns? renderedColumns;

    private bool renderedExpanded;

    private int renderedTop = -1;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public TableRowData Data { get; set; } = default!;

    [Parameter]
    public int Index { get; set; }

    [Parameter]
    [EditorRequired]
    public ViewColumns Columns { get; set; } = default!;

    [Parameter]
    public bool Expanded { get; set; }

    [Parameter]
    public int Top { get; set; }

    [Parameter]
    public int Height { get; set; }

    protected override bool ShouldRender() =>
        !ReferenceEquals(Data, renderedData) || (Index != renderedIndex) || !ReferenceEquals(Columns, renderedColumns) || (Expanded != renderedExpanded) || (Top != renderedTop) || (Height != renderedHeight);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedData = Data;
        renderedIndex = Index;
        renderedColumns = Columns;
        renderedExpanded = Expanded;
        renderedTop = Top;
        renderedHeight = Height;
        var data = Data;
        var classes = new StringBuilder("mussel-gantt-row");
        if (data.Group)
        {
            classes.Append(" mussel-gantt-group");
        }

        if (data.Kind is RowKind.Resource or RowKind.Unassigned)
        {
            classes.Append(data.Overallocated ? " mussel-gantt-resource mussel-gantt-overallocated" : " mussel-gantt-resource");
        }

        if (data.Kind == RowKind.Total)
        {
            classes.Append(" mussel-gantt-total");
        }
        else if (data.Kind == RowKind.Empty)
        {
            classes.Append(" mussel-gantt-new");
        }

        if (data.Classes.Length > 0)
        {
            classes.Append(' ').Append(data.Classes);
        }

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", classes.ToString());
        builder.AddAttribute(2, "role", "row");
        builder.AddAttribute(3, "aria-rowindex", Index + 2);
        if (data.Task is { } task)
        {
            builder.AddAttribute(4, "aria-level", data.Level + 1);
            builder.AddAttribute(5, "aria-setsize", data.SetSize);
            builder.AddAttribute(6, "aria-posinset", data.Position);
            if (data.Toggle)
            {
                builder.AddAttribute(7, "aria-expanded", Expanded ? "true" : "false");
            }

            builder.AddAttribute(8, "data-id", task.Id);
        }
        else if (data.Kind is RowKind.Resource or RowKind.Unassigned)
        {
            builder.AddAttribute(35, "aria-level", data.Level + 1);
            if (data.Toggle)
            {
                builder.AddAttribute(36, "aria-expanded", Expanded ? "true" : "false");
            }
        }

        if (data.ResourceId is { } resourceId)
        {
            builder.AddAttribute(37, "data-resource", resourceId);
        }

        var style = Height > 0 ? $"top:{Top.ToString(CultureInfo.InvariantCulture)}px;height:{Height.ToString(CultureInfo.InvariantCulture)}px" : $"top:{Top.ToString(CultureInfo.InvariantCulture)}px";
        if (data.Color is { } color)
        {
            style += $";--mussel-gantt-c:{color}";
        }

        builder.AddAttribute(9, "style", style);
        builder.OpenElement(10, "div");
        builder.AddAttribute(11, "class", "mussel-gantt-frozen");
        for (var i = 0; i < Columns.FrozenCount; i++)
        {
            AddCell(builder, i);
        }

        builder.CloseElement();
        builder.OpenElement(12, "div");
        builder.AddAttribute(13, "class", "mussel-gantt-flowclip");
        builder.OpenElement(14, "div");
        builder.AddAttribute(15, "class", "mussel-gantt-flow");
        for (var i = Columns.FrozenCount; i < Columns.Shown.Count; i++)
        {
            AddCell(builder, i);
        }

        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
    }

    private static void AddText(RenderTreeBuilder builder, string text) => builder.AddContent(41, text);

    private static void AddIssue(RenderTreeBuilder builder, string? issue)
    {
        if (issue is not null)
        {
            builder.AddAttribute(28, "title", issue);
        }
    }

    private string NameStyle(int index)
    {
        var data = Data;
        var indent = 4 + (data.Level * 16) + (data.Toggle || (data.Kind == RowKind.Total) ? 0 : 16);
        return $"{Columns.Styles[index]};padding-left:{indent.ToString(CultureInfo.InvariantCulture)}px";
    }

    private void AddCell(RenderTreeBuilder builder, int index)
    {
        var column = Columns.Shown[index];
        var data = Data;
        var kind = column.Kind;
        var classes = kind switch
        {
            GanttColumnKind.Number => "mussel-gantt-cell mussel-gantt-number",
            GanttColumnKind.Name => "mussel-gantt-cell mussel-gantt-name",
            GanttColumnKind.Progress => "mussel-gantt-cell mussel-gantt-end mussel-gantt-progress-cell",
            GanttColumnKind.Duration or GanttColumnKind.Slack or GanttColumnKind.StartVariance or GanttColumnKind.FinishVariance => "mussel-gantt-cell mussel-gantt-end",
            _ => "mussel-gantt-cell"
        };
        var issue = kind switch
        {
            GanttColumnKind.Start => data.StartIssue,
            GanttColumnKind.Finish => data.FinishIssue,
            GanttColumnKind.Deadline => data.DeadlineIssue,
            _ => null
        };
        if (issue is not null)
        {
            classes += " mussel-gantt-issue";
        }

        var tentative = kind switch
        {
            GanttColumnKind.Start => TentativeCells.Start,
            GanttColumnKind.Finish => TentativeCells.Finish,
            GanttColumnKind.Duration => TentativeCells.Duration,
            _ => TentativeCells.None
        };
        if ((data.Tentative & tentative) != TentativeCells.None)
        {
            classes += " mussel-gantt-tentative";
        }

        if ((kind == GanttColumnKind.Progress) && (data.Late is not null))
        {
            classes += " mussel-gantt-late";
        }

        builder.OpenElement(20, "div");
        builder.SetKey(column.Id);
        builder.AddAttribute(21, "class", classes);
        builder.AddAttribute(22, "role", "gridcell");
        builder.AddAttribute(16, "aria-colindex", index + 1);
        if (!Editable(kind))
        {
            builder.AddAttribute(23, "aria-readonly", "true");
        }

        if (issue is not null)
        {
            builder.AddAttribute(17, "aria-invalid", "true");
        }

        if ((kind == GanttColumnKind.Mode) && (data.Kind == RowKind.Task))
        {
            builder.AddAttribute(18, "aria-label", data.ModeText);
        }

        if ((kind == GanttColumnKind.Name) && (data.Late is { } late) && !Columns.HasProgress)
        {
            builder.AddAttribute(19, "aria-description", late);
        }

        builder.AddAttribute(24, "data-col", column.Id);
        builder.AddAttribute(25, "style", kind == GanttColumnKind.Name ? NameStyle(index) : Columns.Styles[index]);
        if ((data.Kind == RowKind.Task) && (EditText(kind) is { } edit))
        {
            builder.AddAttribute(26, "data-edit", edit);
            if (kind is GanttColumnKind.Start or GanttColumnKind.Finish or GanttColumnKind.Deadline or GanttColumnKind.ConstraintDate)
            {
                builder.AddAttribute(27, "data-day", kind switch
                {
                    GanttColumnKind.Start => data.StartDay,
                    GanttColumnKind.Finish => data.FinishDay,
                    GanttColumnKind.Deadline => data.DeadlineDay,
                    _ => data.ConstraintDay
                });
                builder.AddAttribute(33, "data-time", kind switch
                {
                    GanttColumnKind.Start => data.StartClock,
                    GanttColumnKind.Finish => data.FinishClock,
                    GanttColumnKind.Deadline => data.DeadlineClock,
                    _ => data.ConstraintClock
                });
            }
        }
        if ((data.Kind is RowKind.Resource or RowKind.Unassigned) && (kind == GanttColumnKind.Name))
        {
            AddName(builder);
        }
        else if (data.Kind is RowKind.Task or RowKind.Total)
        {
            switch (kind)
            {
                case GanttColumnKind.Number:
                    builder.AddContent(32, data.Number);
                    break;
                case GanttColumnKind.Name:
                    AddName(builder);
                    break;
                case GanttColumnKind.Duration:
                    AddText(builder, data.Duration);
                    break;
                case GanttColumnKind.Start:
                    AddIssue(builder, issue);
                    builder.AddContent(29, data.Start);
                    break;
                case GanttColumnKind.Finish:
                    AddIssue(builder, issue);
                    builder.AddContent(30, data.Finish);
                    break;
                case GanttColumnKind.Predecessors:
                    AddText(builder, data.Predecessors);
                    break;
                case GanttColumnKind.Resources:
                    AddText(builder, data.Resources);
                    break;
                case GanttColumnKind.Progress:
                    AddProgress(builder);
                    break;
                case GanttColumnKind.Mode:
                    AddMode(builder);
                    break;
                case GanttColumnKind.Notes:
                    AddText(builder, data.Notes);
                    break;
                case GanttColumnKind.Slack:
                    AddText(builder, data.Slack);
                    break;
                case GanttColumnKind.BaselineStart:
                    AddText(builder, data.BaselineStart);
                    break;
                case GanttColumnKind.BaselineFinish:
                    AddText(builder, data.BaselineFinish);
                    break;
                case GanttColumnKind.StartVariance:
                    AddText(builder, data.StartVariance);
                    break;
                case GanttColumnKind.FinishVariance:
                    AddText(builder, data.FinishVariance);
                    break;
                case GanttColumnKind.Deadline:
                    AddIssue(builder, issue);
                    builder.AddContent(34, data.Deadline);
                    break;
                case GanttColumnKind.Constraint:
                    AddText(builder, data.Constraint);
                    break;
                case GanttColumnKind.ConstraintDate:
                    AddText(builder, data.ConstraintDate);
                    break;
                case GanttColumnKind.Calendar:
                    AddText(builder, data.Calendar);
                    break;
                case GanttColumnKind.IgnoreResourceCalendars:
                    AddText(builder, data.IgnoreResourceCalendars);
                    break;
                default:
                    if ((column.Template is { } template) && (data.Task is { } task))
                    {
                        builder.AddContent(31, template(task));
                    }

                    break;
            }
        }

        builder.CloseElement();
    }

    private bool Editable(GanttColumnKind kind)
    {
        var data = Data;
        if (data.Kind is RowKind.Total or RowKind.Resource or RowKind.Unassigned)
        {
            return false;
        }

        var permissions = data.Permissions;
        return kind switch
        {
            GanttColumnKind.Name or GanttColumnKind.Resources or GanttColumnKind.Mode or GanttColumnKind.Notes or GanttColumnKind.Deadline => (permissions & GanttTaskPermissions.Other) != 0,
            GanttColumnKind.Duration or GanttColumnKind.Start or GanttColumnKind.Finish => !data.Group && ((permissions & GanttTaskPermissions.Dates) != 0),
            GanttColumnKind.Progress => !data.Group && ((permissions & GanttTaskPermissions.Progress) != 0),
            GanttColumnKind.Predecessors => (permissions & GanttTaskPermissions.Dependencies) != 0,
            GanttColumnKind.Constraint => !data.Group && ((permissions & GanttTaskPermissions.Constraints) != 0),
            GanttColumnKind.ConstraintDate => !data.Group && (data.Constraint.Length > 0) && ((permissions & GanttTaskPermissions.Constraints) != 0),
            GanttColumnKind.Calendar or GanttColumnKind.IgnoreResourceCalendars => !data.Group && ((permissions & GanttTaskPermissions.Dates) != 0),
            _ => false
        };
    }

    private string? EditText(GanttColumnKind kind) => kind switch
    {
        GanttColumnKind.Start => Data.StartEdit,
        GanttColumnKind.Finish => Data.FinishEdit,
        GanttColumnKind.Mode => Data.ModeText,
        GanttColumnKind.Notes => Data.NotesText,
        GanttColumnKind.Deadline => Data.DeadlineEdit,
        GanttColumnKind.Constraint => Data.Constraint,
        GanttColumnKind.ConstraintDate => Data.ConstraintDateEdit,
        GanttColumnKind.Calendar => Data.Calendar,
        GanttColumnKind.IgnoreResourceCalendars => Data.IgnoreResourceCalendars,
        GanttColumnKind.Progress => Data.Progress.ToString(CultureInfo.InvariantCulture),
        _ => null
    };

    private void AddName(RenderTreeBuilder builder)
    {
        var data = Data;
        if (data.Toggle && (data.Task is { } task))
        {
            builder.OpenElement(54, "span");
            builder.AddAttribute(55, "class", "mussel-gantt-toggle");
            builder.AddAttribute(56, "data-toggle", task.Id);
            builder.CloseElement();
        }
        else if (data.Toggle && (data.Kind == RowKind.Resource))
        {
            builder.OpenElement(61, "span");
            builder.AddAttribute(62, "class", "mussel-gantt-toggle");
            builder.AddAttribute(63, "data-toggle-resource", data.ResourceId);
            builder.CloseElement();
        }

        builder.OpenElement(58, "span");
        builder.AddAttribute(59, "class", "mussel-gantt-text");
        builder.AddContent(60, data.Name);
        builder.CloseElement();
    }

    private void AddProgress(RenderTreeBuilder builder)
    {
        var data = Data;
        var progress = data.Progress.ToString(CultureInfo.InvariantCulture);
        if (data.Late is { } late)
        {
            builder.AddAttribute(69, "title", late);
        }

        builder.OpenElement(70, "span");
        builder.AddAttribute(71, "class", "mussel-gantt-meter");
        builder.OpenElement(72, "span");
        builder.AddAttribute(73, "style", $"width:{progress}%");
        builder.CloseElement();
        builder.CloseElement();
        if (data.Late is not null)
        {
            builder.OpenElement(74, "span");
            builder.AddAttribute(75, "class", "mussel-gantt-late-mark");
            builder.AddAttribute(76, "aria-hidden", "true");
            builder.AddContent(77, "!");
            builder.CloseElement();
        }

        builder.OpenElement(78, "span");
        builder.AddAttribute(79, "class", "mussel-gantt-percent");
        builder.AddContent(80, progress + "%");
        builder.CloseElement();
    }

    private void AddMode(RenderTreeBuilder builder)
    {
        var data = Data;
        if (!data.Manual && !data.Asap)
        {
            return;
        }

        builder.OpenElement(80, "svg");
        builder.AddAttribute(81, "class", "mussel-gantt-pin");
        builder.AddAttribute(82, "viewBox", "0 0 16 16");
        builder.AddAttribute(83, "aria-hidden", "true");
        builder.OpenElement(84, "path");
        builder.AddAttribute(85, "d", data.Manual ? ModeMarks.Pin : ModeMarks.Asap);
        builder.CloseElement();
        builder.CloseElement();
    }
}
