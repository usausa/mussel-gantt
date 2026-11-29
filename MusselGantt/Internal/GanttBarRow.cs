namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttBarRow : ComponentBase
{
    private BarRowData? renderedData;

    private int renderedIndex = -1;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public BarRowData Data { get; set; } = default!;

    [Parameter]
    public int Index { get; set; }

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => !ReferenceEquals(Data, renderedData) || (Index != renderedIndex) || (RowHeight != renderedHeight);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedData = Data;
        renderedIndex = Index;
        renderedHeight = RowHeight;
        var data = Data;
        var classes = new StringBuilder("mussel-gantt-task");
        if (data.Group)
        {
            classes.Append(" mussel-gantt-group");
        }

        if (data.Manual)
        {
            classes.Append(" mussel-gantt-manual");
        }

        if (data.Violated)
        {
            classes.Append(" mussel-gantt-bad");
        }

        if (data.Shape == BarShape.Diamond)
        {
            classes.Append(data.Filled ? " mussel-gantt-milestone mussel-gantt-filled" : " mussel-gantt-milestone");
        }
        else if (data.Shape == BarShape.Dot)
        {
            classes.Append(" mussel-gantt-dot");
        }

        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", classes.ToString());
        if (data.Id.Length > 0)
        {
            builder.AddAttribute(2, "data-id", data.Id);
            builder.AddAttribute(3, "data-row", Index);
            builder.AddAttribute(4, "data-start", data.StartDay);
            builder.AddAttribute(5, "data-finish", data.FinishDay);
            builder.AddAttribute(6, "data-progress", data.Progress);
            if (data.Permissions != GanttTaskPermissions.All)
            {
                builder.AddAttribute(7, "data-perm", (int)data.Permissions);
            }
        }

        builder.AddAttribute(8, "transform", $"translate(0,{(Index * RowHeight).ToString(CultureInfo.InvariantCulture)})");
        if (data.Color is { } color)
        {
            builder.AddAttribute(9, "style", $"--mussel-gantt-c:{color}");
        }

        if (data.Tooltip.Length > 0)
        {
            builder.OpenElement(10, "title");
            builder.AddContent(11, data.Tooltip);
            builder.CloseElement();
        }

        var framed = data.Group || data.Manual || data.Violated;
        switch (data.Shape)
        {
            case BarShape.Bar:
                AddBar(builder, framed);
                break;
            case BarShape.Dot:
                AddDot(builder, framed);
                break;
            default:
                AddDiamond(builder);
                break;
        }

        if (data.Label.Length > 0)
        {
            builder.OpenElement(60, "text");
            builder.AddAttribute(61, "class", "mussel-gantt-label");
            builder.AddAttribute(62, "x", Svg.Number(data.LabelX));
            builder.AddAttribute(63, "y", Svg.Number(RowHeight / 2.0));
            builder.AddContent(64, data.Label);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private void AddBar(RenderTreeBuilder builder, bool framed)
    {
        var data = Data;
        var x = Svg.Number(data.Left);
        builder.OpenElement(12, "rect");
        builder.AddAttribute(13, "class", "mussel-gantt-rest");
        builder.AddAttribute(14, "x", x);
        builder.AddAttribute(15, "width", Svg.Number(data.Right - data.Left));
        builder.CloseElement();
        if (data.Done > data.Left)
        {
            builder.OpenElement(16, "rect");
            builder.AddAttribute(17, "class", "mussel-gantt-done");
            builder.AddAttribute(18, "x", x);
            builder.AddAttribute(19, "width", Svg.Number(data.Done - data.Left));
            builder.CloseElement();
        }

        if (framed)
        {
            builder.OpenElement(20, "rect");
            builder.AddAttribute(21, "class", "mussel-gantt-frame");
            builder.AddAttribute(22, "x", x);
            builder.AddAttribute(23, "width", Svg.Number(data.Right - data.Left));
            builder.CloseElement();
        }
    }

    private void AddDot(RenderTreeBuilder builder, bool framed)
    {
        var data = Data;
        var center = Svg.Number((data.Left + data.Right) / 2);
        builder.OpenElement(30, "circle");
        builder.AddAttribute(31, "class", "mussel-gantt-rest");
        builder.AddAttribute(32, "cx", center);
        builder.CloseElement();
        if (data.Progress > 0)
        {
            builder.OpenElement(33, "circle");
            builder.AddAttribute(34, "class", "mussel-gantt-done");
            builder.AddAttribute(35, "cx", center);
            if (data.Progress < 100)
            {
                builder.AddAttribute(36, "style", $"clip-path:inset(0 {(100 - data.Progress).ToString(CultureInfo.InvariantCulture)}% 0 0)");
            }

            builder.CloseElement();
        }

        if (framed)
        {
            builder.OpenElement(37, "circle");
            builder.AddAttribute(38, "class", "mussel-gantt-frame");
            builder.AddAttribute(39, "cx", center);
            builder.CloseElement();
        }
    }

    private void AddDiamond(RenderTreeBuilder builder)
    {
        var data = Data;
        builder.OpenElement(40, "rect");
        builder.AddAttribute(41, "class", "mussel-gantt-diamond");
        builder.AddAttribute(42, "transform", $"translate({Svg.Number((data.Left + data.Right) / 2)},{Svg.Number(RowHeight / 2.0)}) rotate(45)");
        builder.CloseElement();
    }
}
