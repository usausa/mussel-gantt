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

    private string? renderedHatch;

    private bool renderedDimmed;

    private int renderedTop;

    private int renderedLane;

    private int renderedSlot;

    [Parameter]
    [EditorRequired]
    public BarRowData Data { get; set; } = default!;

    [Parameter]
    public int Index { get; set; }

    [Parameter]
    public int RowHeight { get; set; }

    [Parameter]
    public int Top { get; set; }

    [Parameter]
    public int Lane { get; set; }

    [Parameter]
    public int Slot { get; set; }

    [Parameter]
    public string Hatch { get; set; } = string.Empty;

    [Parameter]
    public bool Dimmed { get; set; }

    private string PatternKey => Slot > 0 ? $"{Index.ToString(CultureInfo.InvariantCulture)}-{Slot.ToString(CultureInfo.InvariantCulture)}" : Index.ToString(CultureInfo.InvariantCulture);

    protected override bool ShouldRender() =>
        !ReferenceEquals(Data, renderedData) || (Index != renderedIndex) || (RowHeight != renderedHeight) || !ReferenceEquals(Hatch, renderedHatch) || (Dimmed != renderedDimmed) || (Top != renderedTop) || (Lane != renderedLane) || (Slot != renderedSlot);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedData = Data;
        renderedIndex = Index;
        renderedHeight = RowHeight;
        renderedHatch = Hatch;
        renderedDimmed = Dimmed;
        renderedTop = Top;
        renderedLane = Lane;
        renderedSlot = Slot;
        var data = Data;
        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", ClassesOf(data, Dimmed));
        if (data.Id.Length > 0)
        {
            builder.AddAttribute(2, "data-id", data.Id);
            builder.AddAttribute(3, "data-row", Index);
            if (Lane > 0)
            {
                builder.AddAttribute(12, "data-lane", Lane);
            }
            builder.AddAttribute(4, "data-start", data.StartDay);
            builder.AddAttribute(5, "data-finish", data.FinishDay);
            builder.AddAttribute(6, "data-progress", data.Progress);
            if (data.Calendar is { } calendar)
            {
                builder.AddAttribute(153, "data-calendar", calendar);
            }

            if (data.Times is { } times)
            {
                builder.AddAttribute(154, "data-times", times);
            }

            if (data.Permissions != GanttTaskPermissions.All)
            {
                builder.AddAttribute(7, "data-perm", (int)data.Permissions);
            }
        }

        builder.AddAttribute(8, "transform", $"translate(0,{Top.ToString(CultureInfo.InvariantCulture)})");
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

        switch (data.Shape)
        {
            case BarShape.Bar:
                AddBar(builder);
                break;
            case BarShape.Dot:
                AddDot(builder);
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

        if (data.Critical)
        {
            builder.OpenElement(110, "rect");
            builder.AddAttribute(111, "class", "mussel-gantt-critical-mark");
            builder.AddAttribute(112, "x", Svg.Number(data.Left));
            builder.AddAttribute(113, "width", Svg.Number(data.Right - data.Left));
            builder.CloseElement();
        }

        if (data.SlackEnd is { } end)
        {
            AddSlack(builder, end);
        }

        if (data.DeadlineX is { } deadline)
        {
            AddDeadline(builder, deadline, data.DeadlineMissed);
        }

        if (data.ConstraintX is { } constraint)
        {
            AddConstraint(builder, constraint, data.ConstraintSide, data.ConstraintBad);
        }

        builder.CloseElement();
    }

    public static string ClassesOf(BarRowData data, bool dimmed)
    {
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

        if (dimmed)
        {
            classes.Append(" mussel-gantt-off-path");
        }

        if (data.Tentative)
        {
            classes.Append(" mussel-gantt-tentative");
        }

        if (data.Classes.Length > 0)
        {
            classes.Append(' ').Append(data.Classes);
        }

        return classes.ToString();
    }

    private void AddConstraint(RenderTreeBuilder builder, double x, ConstraintSide side, bool bad)
    {
        var top = Svg.Number(Geometry.ConstraintInset);
        var bottom = Svg.Number(RowHeight - Geometry.ConstraintInset);
        var center = Svg.Number(x);
        var before = Svg.Number(x - Geometry.ConstraintTick);
        var after = Svg.Number(x + Geometry.ConstraintTick);
        builder.OpenElement(150, "path");
        builder.AddAttribute(151, "class", bad ? "mussel-gantt-constraint mussel-gantt-constraint-bad" : "mussel-gantt-constraint");
        builder.AddAttribute(152, "d", side switch
        {
            ConstraintSide.Lower => $"M{after} {top}H{center}V{bottom}H{after}",
            ConstraintSide.Upper => $"M{before} {top}H{center}V{bottom}H{before}",
            _ => $"M{before} {top}H{after}M{center} {top}V{bottom}M{before} {bottom}H{after}"
        });
        builder.CloseElement();
    }

    private void AddDeadline(RenderTreeBuilder builder, double x, bool missed)
    {
        builder.OpenElement(140, "g");
        builder.AddAttribute(141, "class", missed ? "mussel-gantt-deadline mussel-gantt-missed" : "mussel-gantt-deadline");
        builder.OpenElement(142, "line");
        builder.AddAttribute(143, "class", "mussel-gantt-deadline-line");
        builder.AddAttribute(144, "x1", Svg.Number(x));
        builder.AddAttribute(145, "x2", Svg.Number(x));
        builder.AddAttribute(146, "y2", RowHeight);
        builder.CloseElement();
        builder.OpenElement(147, "path");
        builder.AddAttribute(148, "class", "mussel-gantt-deadline-mark");
        builder.AddAttribute(149, "d", $"M{Svg.Number(x - Geometry.DeadlineHalf)} 0.5H{Svg.Number(x + Geometry.DeadlineHalf)}L{Svg.Number(x)} 5.5z");
        builder.CloseElement();
        builder.CloseElement();
    }

    private void AddSlack(RenderTreeBuilder builder, double end)
    {
        var id = Hatch + "slack-" + PatternKey;
        builder.OpenElement(120, "pattern");
        builder.AddAttribute(121, "id", id);
        builder.AddAttribute(122, "class", "mussel-gantt-slack-dashes");
        builder.AddAttribute(123, "patternUnits", "userSpaceOnUse");
        builder.AddAttribute(124, "width", "5");
        builder.AddAttribute(125, "height", "8");
        builder.OpenElement(126, "rect");
        builder.AddAttribute(127, "class", "mussel-gantt-slack-dash");
        builder.AddAttribute(128, "width", "3");
        builder.AddAttribute(129, "height", "8");
        builder.CloseElement();
        builder.CloseElement();
        builder.OpenElement(130, "rect");
        builder.AddAttribute(131, "class", "mussel-gantt-slack");
        builder.AddAttribute(132, "x", Svg.Number(Data.Right));
        builder.AddAttribute(133, "width", Svg.Number(end - Data.Right));
        builder.AddAttribute(134, "fill", $"url(#{id})");
        builder.CloseElement();
        builder.OpenElement(135, "rect");
        builder.AddAttribute(136, "class", "mussel-gantt-slack-end");
        builder.AddAttribute(137, "x", Svg.Number(end - 1.5));
        builder.AddAttribute(138, "width", "1.5");
        builder.CloseElement();
    }

    private void AddBar(RenderTreeBuilder builder)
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

        if ((data.LateEnd is { } end) && (end > data.Done))
        {
            var hatch = AddHatch(builder, true);
            builder.OpenElement(20, "rect");
            builder.AddAttribute(21, "class", "mussel-gantt-late");
            builder.AddAttribute(22, "x", Svg.Number(data.Done));
            builder.AddAttribute(23, "width", Svg.Number(end - data.Done));
            builder.AddAttribute(24, "fill", hatch);
            builder.CloseElement();
        }

        builder.OpenElement(25, "rect");
        builder.AddAttribute(26, "class", "mussel-gantt-frame");
        builder.AddAttribute(27, "x", x);
        builder.AddAttribute(28, "width", Svg.Number(data.Right - data.Left));
        builder.CloseElement();
    }

    private void AddDot(RenderTreeBuilder builder)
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

        if (data.LateEnd is { } end)
        {
            var width = data.Right - data.Left;
            var cut = width > 0 ? 100 * (data.Right - end) / width : 0;
            var hatch = AddHatch(builder, true);
            builder.OpenElement(37, "circle");
            builder.AddAttribute(38, "class", "mussel-gantt-late");
            builder.AddAttribute(39, "cx", center);
            builder.AddAttribute(40, "fill", hatch);
            builder.AddAttribute(41, "style", $"clip-path:inset(0 {Svg.Number(cut)}% 0 {data.Progress.ToString(CultureInfo.InvariantCulture)}%)");
            builder.CloseElement();
        }

        builder.OpenElement(42, "circle");
        builder.AddAttribute(43, "class", "mussel-gantt-frame");
        builder.AddAttribute(44, "cx", center);
        builder.CloseElement();
    }

    private void AddDiamond(RenderTreeBuilder builder)
    {
        var data = Data;
        var transform = $"translate({Svg.Number((data.Left + data.Right) / 2)},{Svg.Number(RowHeight / 2.0)}) rotate(45)";
        builder.OpenElement(50, "rect");
        builder.AddAttribute(51, "class", "mussel-gantt-diamond");
        builder.AddAttribute(52, "transform", transform);
        builder.CloseElement();
        if (data.LateEnd is not null)
        {
            var hatch = AddHatch(builder, false);
            builder.OpenElement(53, "rect");
            builder.AddAttribute(54, "class", "mussel-gantt-diamond-late");
            builder.AddAttribute(55, "transform", transform);
            builder.AddAttribute(56, "fill", hatch);
            builder.CloseElement();
        }
    }

    private string AddHatch(RenderTreeBuilder builder, bool turned)
    {
        var id = Hatch + PatternKey;
        builder.OpenElement(90, "pattern");
        builder.AddAttribute(91, "id", id);
        builder.AddAttribute(92, "class", "mussel-gantt-hatch");
        builder.AddAttribute(93, "patternUnits", "userSpaceOnUse");
        builder.AddAttribute(94, "width", "6");
        builder.AddAttribute(95, "height", "6");
        if (turned)
        {
            builder.AddAttribute(96, "patternTransform", "rotate(45)");
        }

        builder.OpenElement(97, "rect");
        builder.AddAttribute(98, "class", "mussel-gantt-stripe");
        builder.AddAttribute(99, "width", "3");
        builder.AddAttribute(100, "height", "6");
        builder.CloseElement();
        builder.CloseElement();
        return $"url(#{id})";
    }
}
