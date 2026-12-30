namespace MusselGantt.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttTableHead : ComponentBase
{
    private ViewColumns? renderedColumns;

    private IReadOnlyList<string>? renderedTexts;

    private (string? Id, GanttSortMode Mode) renderedSort;

    [Parameter]
    [EditorRequired]
    public ViewColumns Columns { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<string> Texts { get; set; } = default!;

    [Parameter]
    public string? SortBy { get; set; }

    [Parameter]
    public GanttSortMode SortMode { get; set; }

    protected override bool ShouldRender() => !ReferenceEquals(Columns, renderedColumns) || !ReferenceEquals(Texts, renderedTexts) || (renderedSort != (SortBy, SortMode));

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedColumns = Columns;
        renderedTexts = Texts;
        renderedSort = (SortBy, SortMode);
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "mussel-gantt-header");
        builder.AddAttribute(2, "role", "row");
        builder.AddAttribute(3, "aria-rowindex", 1);
        builder.OpenElement(4, "div");
        builder.AddAttribute(5, "class", "mussel-gantt-frozen");
        for (var i = 0; i < Columns.FrozenCount; i++)
        {
            AddCell(builder, i);
        }

        builder.CloseElement();
        builder.OpenElement(6, "div");
        builder.AddAttribute(7, "class", "mussel-gantt-flowclip");
        builder.OpenElement(8, "div");
        builder.AddAttribute(9, "class", "mussel-gantt-flow");
        for (var i = Columns.FrozenCount; i < Columns.Shown.Count; i++)
        {
            AddCell(builder, i);
        }

        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
    }

    private void AddCell(RenderTreeBuilder builder, int index)
    {
        var column = Columns.Shown[index];
        builder.OpenElement(10, "div");
        builder.SetKey(column.Id);
        builder.AddAttribute(11, "class", "mussel-gantt-colhead");
        builder.AddAttribute(12, "role", "columnheader");
        builder.AddAttribute(13, "aria-colindex", index + 1);
        builder.AddAttribute(14, "data-col", column.Id);
        builder.AddAttribute(15, "data-kind", column.Kind.ToString());
        builder.AddAttribute(16, "style", Columns.Styles[index]);
        builder.OpenElement(17, "span");
        builder.AddAttribute(18, "class", "mussel-gantt-colhead-text");
        builder.AddContent(19, Texts[index]);
        builder.CloseElement();
        if (String.Equals(column.Id, SortBy, StringComparison.Ordinal))
        {
            builder.OpenElement(20, "span");
            builder.AddAttribute(21, "class", SortMode == GanttSortMode.Descending ? "mussel-gantt-sort mussel-gantt-sort-descending" : "mussel-gantt-sort");
            builder.CloseElement();
        }

        builder.OpenElement(22, "span");
        builder.AddAttribute(23, "class", "mussel-gantt-resize");
        builder.AddAttribute(24, "data-resize", column.Id);
        builder.CloseElement();
        builder.CloseElement();
    }
}
