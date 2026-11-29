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

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<BarBlockItem> Bars { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedBars, Bars);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedBars = Bars;
        renderedHeight = RowHeight;
        foreach (var bar in Bars)
        {
            builder.OpenComponent<GanttBarRow>(0);
            builder.SetKey(bar.Key);
            builder.AddComponentParameter(1, nameof(GanttBarRow.Data), bar.Data);
            builder.AddComponentParameter(2, nameof(GanttBarRow.Index), bar.Index);
            builder.AddComponentParameter(3, nameof(GanttBarRow.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttLinkBlock : ComponentBase
{
    private IReadOnlyList<LinkItem>? renderedLinks;

    private string? renderedArrow;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<LinkItem> Links { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public string Arrow { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public string BadArrow { get; set; } = default!;

    public static void Add(RenderTreeBuilder builder, LinkItem item, string arrow, string badArrow)
    {
        var dependency = item.Dependency;
        var link = item.Data;
        builder.OpenElement(0, "path");
        builder.SetKey(dependency.Key);
        builder.AddAttribute(1, "class", link.Bad ? "mussel-gantt-link mussel-gantt-link-bad" : "mussel-gantt-link");
        builder.AddAttribute(2, "data-from", dependency.PredecessorId);
        builder.AddAttribute(3, "data-to", dependency.SuccessorId);
        builder.AddAttribute(4, "data-type", (int)dependency.Type);
        builder.AddAttribute(5, "d", link.Path);
        builder.AddAttribute(6, "marker-end", link.Bad ? badArrow : arrow);
        builder.CloseElement();
    }

    protected override bool ShouldRender() => !ReferenceEquals(Arrow, renderedArrow) || !BlockItems.Same(renderedLinks, Links);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedLinks = Links;
        renderedArrow = Arrow;
        foreach (var item in Links)
        {
            Add(builder, item, Arrow, BadArrow);
        }
    }
}
