namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttTableRow : GanttItems<TableRowItem>
{
    private readonly CellText number = new();

    private readonly CellText predecessors = new();

    private TableRowData? styled;

    private string classes = string.Empty;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        var task = base.SetParametersAsync(parameters);
        number.Show(Items.Head.Number);
        predecessors.Show(Items.Head.Predecessors);
        return task;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var (data, head, columns, _) = Items;
        if (!ReferenceEquals(data, styled))
        {
            styled = data;
            classes = ClassesOf(data);
        }

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", classes);
        builder.AddAttribute(2, "role", "row");
        builder.AddAttribute(3, "aria-rowindex", head.Index + 2);
        if (data.Task is { } task)
        {
            builder.AddAttribute(4, "aria-level", data.Level + 1);
            builder.AddAttribute(5, "aria-setsize", head.SetSize);
            builder.AddAttribute(6, "aria-posinset", head.Position);
            if (data.Toggle)
            {
                builder.AddAttribute(7, "aria-expanded", head.Expanded ? "true" : "false");
            }

            builder.AddAttribute(8, "data-id", task.Id);
        }
        else if (data.Kind is RowKind.Resource or RowKind.Unassigned or RowKind.Heading)
        {
            builder.AddAttribute(9, "aria-level", data.Level + 1);
            if (data.Toggle)
            {
                builder.AddAttribute(10, "aria-expanded", head.Expanded ? "true" : "false");
            }
        }

        if (data.ResourceId is { } resourceId)
        {
            builder.AddAttribute(11, "data-resource", resourceId);
        }

        if (StyleOf(data, head.Height) is { } style)
        {
            builder.AddAttribute(12, "style", style);
        }

        builder.OpenComponent<GanttTableCells>(13);
        builder.AddComponentParameter(14, nameof(GanttTableCells.Data), data);
        builder.AddComponentParameter(15, nameof(GanttTableCells.Columns), columns);
        builder.AddComponentParameter(16, nameof(GanttTableCells.Number), number);
        builder.AddComponentParameter(17, nameof(GanttTableCells.Predecessors), predecessors);
        builder.CloseComponent();
        builder.CloseElement();
    }

    private static string? StyleOf(TableRowData data, int height)
    {
        var tall = height > 0 ? $"height:{height.ToString(CultureInfo.InvariantCulture)}px" : null;
        return data.Color is not { } color ? tall : tall is null ? $"--mussel-gantt-c:{color}" : $"{tall};--mussel-gantt-c:{color}";
    }

    private static string ClassesOf(TableRowData data)
    {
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
        else if (data.Kind == RowKind.Heading)
        {
            classes.Append(" mussel-gantt-heading");
        }
        else if (data.Kind == RowKind.Empty)
        {
            classes.Append(" mussel-gantt-new");
        }

        if (data.Classes.Length > 0)
        {
            classes.Append(' ').Append(data.Classes);
        }

        return classes.ToString();
    }
}
