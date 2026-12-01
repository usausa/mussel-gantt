namespace MusselGantt.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal readonly record struct TableBlockRow(TableRowData Data, int Index, bool Expanded, object Key);

internal readonly record struct BarBlockItem(BarRowData Data, int Index, object Key);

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
