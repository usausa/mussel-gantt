namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal readonly record struct BaselineItem(string Id, BaseShapes Shapes, bool OverMark, bool Dimmed, string Classes, object Key, int Top);

internal readonly record struct IndicatorItem(int Index, double Left, double Right, string Tooltip, object Key, bool Tentative, int Top);

internal readonly record struct BandItem(double Left, double Width, int Top, int Height, string? Color);

internal readonly record struct LoadItem(double Left, double Width, double Top, double Height, int Percent, bool Over, bool Mark, bool Text, string Tooltip);

internal readonly record struct LinkItem(GanttDependency Dependency, LinkData Data, LinkLook Look, string Marker);

internal readonly record struct LinkLabelItem(GanttDependencyKey Key, LinkLabel Label, bool Dimmed);

internal readonly record struct LineInputs(TaskNode From, TaskNode To, int FromTop, int ToTop, bool Critical);

internal readonly record struct LineItem(GanttLink Link, LineInputs Inputs, LinkData Data);

internal sealed record LinkData(double Low, double High, string Path, bool Bad, bool Critical, string? Names, LinkLabel? Label);

internal sealed record LinkLabel(string Text, double X, double Y, double Width, double Height);

internal static class BlockItems
{
    public static T[] Merge<T>(T[]? before, T[] after)
    {
        if (before is null)
        {
            return after;
        }

        var same = before.Length == after.Length;
        for (var i = 0; i < Math.Min(before.Length, after.Length); i++)
        {
            if (EqualityComparer<T>.Default.Equals(before[i], after[i]))
            {
                after[i] = before[i];
            }
            else
            {
                same = false;
            }
        }

        return same ? before : after;
    }
}

internal sealed class GanttTableBlock : GanttItems<TableRowItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var row in Items)
        {
            builder.OpenComponent<GanttTableRow>(0);
            builder.SetKey(row.Key);
            builder.AddComponentParameter(1, nameof(GanttTableRow.Items), row);
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBandBlock : GanttItems<BandItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var item in Items)
        {
            builder.OpenElement(0, "rect");
            builder.AddAttribute(1, "class", "mussel-gantt-band");
            builder.AddAttribute(2, "x", Svg.Number(item.Left));
            builder.AddAttribute(3, "y", Svg.Number(item.Top));
            builder.AddAttribute(4, "width", Svg.Number(item.Width));
            builder.AddAttribute(5, "height", item.Height);
            if (item.Color is { } color)
            {
                builder.AddAttribute(6, "style", $"--mussel-gantt-c:{color}");
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttBarBlock : GanttItems<BarRowItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var bar in Items)
        {
            builder.OpenComponent<GanttBarRow>(0);
            builder.SetKey(bar.Key);
            builder.AddComponentParameter(1, nameof(GanttBarRow.Items), bar);
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBaselineBlock : GanttItems<BaselineItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var item in Items)
        {
            var classes = new StringBuilder("mussel-gantt-baseline");
            if (item.OverMark)
            {
                classes.Append(" mussel-gantt-over-mark");
            }

            if (item.Dimmed)
            {
                classes.Append(" mussel-gantt-off-path");
            }

            if (item.Classes.Length > 0)
            {
                classes.Append(' ').Append(item.Classes);
            }

            builder.OpenElement(0, "g");
            builder.SetKey(item.Key);
            builder.AddAttribute(1, "class", classes.ToString());
            builder.AddAttribute(2, "data-id", item.Id);
            builder.AddAttribute(3, "transform", $"translate(0,{item.Top.ToString(CultureInfo.InvariantCulture)})");
            AddShape(builder, 4, item.Shapes.First, string.Empty);
            AddShape(builder, 20, item.Shapes.Second, " mussel-gantt-baseline-2");
            AddShape(builder, 40, item.Shapes.Third, " mussel-gantt-baseline-3");
            builder.CloseElement();
        }
    }

    private static void AddShape(RenderTreeBuilder builder, int sequence, BaseShape? shape, string place)
    {
        if (shape is not { } data)
        {
            return;
        }

        builder.OpenRegion(sequence);
        if (data.Mark)
        {
            builder.OpenElement(0, "rect");
            builder.AddAttribute(1, "class", "mussel-gantt-baseline-diamond" + place);
            builder.AddAttribute(2, "transform", $"translate({Svg.Number((data.Left + data.Right) / 2)},0) rotate(45)");
            builder.CloseElement();
        }
        else
        {
            builder.OpenElement(3, "rect");
            builder.AddAttribute(4, "class", "mussel-gantt-baseline-bar" + place);
            builder.AddAttribute(5, "x", Svg.Number(data.Left));
            builder.AddAttribute(6, "width", Svg.Number(data.Right - data.Left));
            builder.CloseElement();
        }

        builder.CloseRegion();
    }
}

internal sealed class GanttIndicatorBlock : GanttItems<IndicatorItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var item in Items)
        {
            builder.OpenElement(0, "div");
            builder.SetKey(item.Key);
            builder.AddAttribute(1, "class", item.Tentative ? "mussel-gantt-indicator mussel-gantt-indicator-tentative" : "mussel-gantt-indicator");
            builder.AddAttribute(2, "data-row", item.Index);
            builder.AddAttribute(3, "data-left", Svg.Number(item.Left));
            builder.AddAttribute(4, "data-right", Svg.Number(item.Right));
            builder.AddAttribute(6, "style", $"top:{item.Top.ToString(CultureInfo.InvariantCulture)}px");
            if (item.Tooltip.Length > 0)
            {
                builder.AddAttribute(7, "title", item.Tooltip);
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttLinkIndicators : ComponentBase
{
    private string? rendered;

    [Parameter]
    [EditorRequired]
    public Func<string?> Ends { get; set; } = default!;

    public void Refresh() => StateHasChanged();

    protected override bool ShouldRender() => !String.Equals(Ends(), rendered, StringComparison.Ordinal);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        rendered = Ends();
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "mussel-gantt-link-indicators");
        builder.AddAttribute(2, "data-links", rendered);
        builder.AddMarkupContent(3, "<div class=\"mussel-gantt-link-indicator\" data-edge=\"up\"></div><div class=\"mussel-gantt-link-indicator\" data-edge=\"down\"></div>");
        builder.CloseElement();
    }
}

internal sealed class GanttLoadBlock : GanttItems<LoadItem[]>
{
    private const double MarkHeight = 3;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var item in Items)
        {
            if (item.Mark)
            {
                builder.OpenElement(0, "rect");
                builder.AddAttribute(1, "class", "mussel-gantt-over-mark");
                builder.AddAttribute(2, "x", Svg.Number(item.Left));
                builder.AddAttribute(3, "y", Svg.Number(item.Top));
                builder.AddAttribute(4, "width", Svg.Number(item.Width));
                builder.AddAttribute(5, "height", Svg.Number(MarkHeight));
                AddTitle(builder, item.Tooltip);
                builder.CloseElement();
                continue;
            }

            builder.OpenElement(10, "rect");
            builder.AddAttribute(11, "class", item.Over ? "mussel-gantt-load mussel-gantt-load-over" : "mussel-gantt-load");
            builder.AddAttribute(12, "x", Svg.Number(item.Left));
            builder.AddAttribute(13, "y", Svg.Number(item.Top));
            builder.AddAttribute(14, "width", Svg.Number(item.Width));
            builder.AddAttribute(15, "height", Svg.Number(item.Height));
            if (!item.Over)
            {
                builder.AddAttribute(16, "fill-opacity", Svg.Number(0.15 + (0.5 * Math.Min(item.Percent, 100) / 100.0)));
            }

            AddTitle(builder, item.Tooltip);
            builder.CloseElement();
            if (item.Text)
            {
                builder.OpenElement(20, "text");
                builder.AddAttribute(21, "class", "mussel-gantt-load-text");
                builder.AddAttribute(22, "x", Svg.Number(item.Left + (item.Width / 2)));
                builder.AddAttribute(23, "y", Svg.Number(item.Top + (item.Height / 2)));
                builder.AddContent(24, item.Percent.ToString(CultureInfo.InvariantCulture) + "%");
                builder.CloseElement();
            }
        }
    }

    private static void AddTitle(RenderTreeBuilder builder, string tooltip)
    {
        builder.OpenElement(30, "title");
        builder.AddContent(31, tooltip);
        builder.CloseElement();
    }
}

internal sealed class GanttLinkBlock : GanttItems<LinkItem[]>
{
    private static readonly string[] Classes =
    [
        "mussel-gantt-link",
        "mussel-gantt-link mussel-gantt-link-bad",
        "mussel-gantt-link mussel-gantt-path-predecessor",
        "mussel-gantt-link mussel-gantt-path-predecessor mussel-gantt-path-slack",
        "mussel-gantt-link mussel-gantt-path-successor",
        "mussel-gantt-link mussel-gantt-path-successor mussel-gantt-path-slack",
        "mussel-gantt-link mussel-gantt-off-path",
        "mussel-gantt-link mussel-gantt-link-bad mussel-gantt-off-path",
        "mussel-gantt-link mussel-gantt-link-critical",
        "mussel-gantt-link mussel-gantt-link-critical mussel-gantt-off-path"
    ];

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var item in Items)
        {
            var dependency = item.Dependency;
            builder.OpenElement(0, "path");
            builder.SetKey(dependency.Key);
            builder.AddAttribute(1, "class", item.Data.Names is { } names ? $"{Classes[(int)item.Look]} {names}" : Classes[(int)item.Look]);
            builder.AddAttribute(2, "data-from", dependency.PredecessorId);
            builder.AddAttribute(3, "data-to", dependency.SuccessorId);
            builder.AddAttribute(4, "data-type", (int)dependency.Type);
            builder.AddAttribute(5, "d", item.Data.Path);
            builder.AddAttribute(6, "marker-end", item.Marker);
            builder.CloseElement();
        }
    }
}

internal sealed class GanttLinkLabelBlock : GanttItems<LinkLabelItem[]>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var (key, label, dimmed) in Items)
        {
            builder.OpenElement(0, "g");
            builder.SetKey(key);
            builder.AddAttribute(1, "class", dimmed ? "mussel-gantt-link-label mussel-gantt-off-path" : "mussel-gantt-link-label");
            builder.AddAttribute(2, "data-from", key.PredecessorId);
            builder.AddAttribute(3, "data-to", key.SuccessorId);
            builder.OpenElement(4, "rect");
            builder.AddAttribute(5, "x", Svg.Number(label.X - (label.Width / 2)));
            builder.AddAttribute(6, "y", Svg.Number(label.Y - (label.Height / 2)));
            builder.AddAttribute(7, "width", Svg.Number(label.Width));
            builder.AddAttribute(8, "height", Svg.Number(label.Height));
            builder.CloseElement();
            builder.OpenElement(9, "text");
            builder.AddAttribute(10, "x", Svg.Number(label.X));
            builder.AddAttribute(11, "y", Svg.Number(label.Y));
            builder.AddContent(12, label.Text);
            builder.CloseElement();
            builder.CloseElement();
        }
    }
}
