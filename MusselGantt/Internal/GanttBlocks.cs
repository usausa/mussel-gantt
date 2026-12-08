namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal readonly record struct TableBlockRow(TableRowData Data, int Index, bool Expanded, object Key);

internal readonly record struct BarBlockItem(BarRowData Data, int Index, object Key);

internal readonly record struct BaselineItem(string Id, int Index, double Left, double Right, bool Mark, bool OverMark, bool Dimmed, string Classes);

internal readonly record struct IndicatorItem(int Index, double Left, double Right, int Start, string Tooltip, object Key, bool Tentative);

internal readonly record struct LinkItem(GanttDependency Dependency, LinkData Data);

internal sealed record LinkData(double Low, double High, string Path, bool Bad);

internal static class BlockItems
{
    public static bool Same<T>(IReadOnlyList<T>? x, IReadOnlyList<T> y)
        where T : struct, IEquatable<T>
    {
        if ((x is null) || (x.Count != y.Count))
        {
            return false;
        }

        for (var i = 0; i < x.Count; i++)
        {
            if (!x[i].Equals(y[i]))
            {
                return false;
            }
        }

        return true;
    }
}

internal sealed class GanttTableBlock : ComponentBase
{
    private IReadOnlyList<TableBlockRow>? renderedRows;

    private ViewColumns? renderedColumns;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TableBlockRow> Rows { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public ViewColumns Columns { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() =>
        !ReferenceEquals(Columns, renderedColumns) || (RowHeight != renderedHeight) || !BlockItems.Same(renderedRows, Rows);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedRows = Rows;
        renderedColumns = Columns;
        renderedHeight = RowHeight;
        foreach (var row in Rows)
        {
            builder.OpenComponent<GanttTableRow>(0);
            builder.SetKey(row.Key);
            builder.AddComponentParameter(1, nameof(GanttTableRow.Data), row.Data);
            builder.AddComponentParameter(2, nameof(GanttTableRow.Index), row.Index);
            builder.AddComponentParameter(3, nameof(GanttTableRow.Columns), Columns);
            builder.AddComponentParameter(4, nameof(GanttTableRow.Expanded), row.Expanded);
            builder.AddComponentParameter(5, nameof(GanttTableRow.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBarBlock : ComponentBase
{
    private IReadOnlyList<BarBlockItem>? renderedBars;

    private int renderedHeight;

    private string? renderedHatch;

    private TaskPathView? renderedPath;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<BarBlockItem> Bars { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    [Parameter]
    [EditorRequired]
    public string Hatch { get; set; } = default!;

    [Parameter]
    public TaskPathView? Path { get; set; }

    protected override bool ShouldRender() =>
        (RowHeight != renderedHeight) || !ReferenceEquals(Hatch, renderedHatch) || !ReferenceEquals(Path, renderedPath) || !BlockItems.Same(renderedBars, Bars);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedBars = Bars;
        renderedHeight = RowHeight;
        renderedHatch = Hatch;
        renderedPath = Path;
        foreach (var bar in Bars)
        {
            builder.OpenComponent<GanttBarRow>(0);
            builder.SetKey(bar.Key);
            builder.AddComponentParameter(1, nameof(GanttBarRow.Data), bar.Data);
            builder.AddComponentParameter(2, nameof(GanttBarRow.Index), bar.Index);
            builder.AddComponentParameter(3, nameof(GanttBarRow.RowHeight), RowHeight);
            builder.AddComponentParameter(4, nameof(GanttBarRow.Hatch), Hatch);
            builder.AddComponentParameter(5, nameof(GanttBarRow.Dimmed), (Path is not null) && (bar.Data.Id.Length > 0) && !Path.Keeps(bar.Data.Id));
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBaselineBlock : ComponentBase
{
    private IReadOnlyList<BaselineItem>? renderedItems;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<BaselineItem> Items { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedItems, Items);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedItems = Items;
        renderedHeight = RowHeight;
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
            builder.SetKey(item.Id);
            builder.AddAttribute(1, "class", classes.ToString());
            builder.AddAttribute(2, "data-id", item.Id);
            builder.AddAttribute(3, "transform", $"translate(0,{(item.Index * RowHeight).ToString(CultureInfo.InvariantCulture)})");
            if (item.Mark)
            {
                builder.OpenElement(4, "rect");
                builder.AddAttribute(5, "class", "mussel-gantt-baseline-diamond");
                builder.AddAttribute(6, "transform", $"translate({Svg.Number((item.Left + item.Right) / 2)},0) rotate(45)");
                builder.CloseElement();
            }
            else
            {
                builder.OpenElement(7, "rect");
                builder.AddAttribute(8, "class", "mussel-gantt-baseline-bar");
                builder.AddAttribute(9, "x", Svg.Number(item.Left));
                builder.AddAttribute(10, "width", Svg.Number(item.Right - item.Left));
                builder.CloseElement();
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttIndicatorBlock : ComponentBase
{
    private IReadOnlyList<IndicatorItem>? renderedItems;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<IndicatorItem> Items { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedItems, Items);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedItems = Items;
        renderedHeight = RowHeight;
        foreach (var item in Items)
        {
            builder.OpenElement(0, "div");
            builder.SetKey(item.Key);
            builder.AddAttribute(1, "class", item.Tentative ? "mussel-gantt-indicator mussel-gantt-indicator-tentative" : "mussel-gantt-indicator");
            builder.AddAttribute(2, "data-row", item.Index);
            builder.AddAttribute(3, "data-left", Svg.Number(item.Left));
            builder.AddAttribute(4, "data-right", Svg.Number(item.Right));
            builder.AddAttribute(5, "data-start", item.Start);
            builder.AddAttribute(6, "style", $"top:{(item.Index * RowHeight).ToString(CultureInfo.InvariantCulture)}px");
            if (item.Tooltip.Length > 0)
            {
                builder.AddAttribute(7, "title", item.Tooltip);
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttLinkBlock : ComponentBase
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

    private IReadOnlyList<LinkItem>? renderedLinks;

    private LinkMarkers? renderedMarkers;

    private TaskPathView? renderedPath;

    private CriticalPathView? renderedCritical;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<LinkItem> Links { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public LinkMarkers Markers { get; set; } = default!;

    [Parameter]
    public TaskPathView? Path { get; set; }

    [Parameter]
    public CriticalPathView? Critical { get; set; }

    public static void Add(RenderTreeBuilder builder, LinkItem item, LinkMarkers markers, TaskPathView? path, CriticalPathView? critical)
    {
        var dependency = item.Dependency;
        var link = item.Data;
        var onPath = (critical is not null) && critical.Contains(dependency.Key);
        var look = path?.LookOf(dependency.Key, link.Bad, onPath) ?? TaskPathView.PlainLook(link.Bad, onPath);
        builder.OpenElement(0, "path");
        builder.SetKey(dependency.Key);
        builder.AddAttribute(1, "class", Classes[(int)look]);
        builder.AddAttribute(2, "data-from", dependency.PredecessorId);
        builder.AddAttribute(3, "data-to", dependency.SuccessorId);
        builder.AddAttribute(4, "data-type", (int)dependency.Type);
        builder.AddAttribute(5, "d", link.Path);
        builder.AddAttribute(6, "marker-end", markers.UrlOf(look));
        builder.CloseElement();
    }

    protected override bool ShouldRender() =>
        !ReferenceEquals(Markers, renderedMarkers) || !ReferenceEquals(Path, renderedPath) || !ReferenceEquals(Critical, renderedCritical) || !BlockItems.Same(renderedLinks, Links);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedLinks = Links;
        renderedMarkers = Markers;
        renderedPath = Path;
        renderedCritical = Critical;
        foreach (var item in Links)
        {
            Add(builder, item, Markers, Path, Critical);
        }
    }
}
