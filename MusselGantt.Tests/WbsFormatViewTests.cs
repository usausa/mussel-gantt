namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class WbsFormatViewTests : BunitContext
{
    private static readonly GanttWbsFormat Format = new() { Prefix = "P-", Levels = [new(GanttWbsCharacters.UppercaseLetters) { Separator = string.Empty }, new() { Length = 2 }] };

    public WbsFormatViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task NumbersAndPredecessorsUseTheFormatForDisplayInputAndPasting()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(4), "g"), Task("c", Nov(9), Nov(9))]);
        var view = Show(gantt);

        Assert.Equal(["P-A", "P-A01", "P-A02", "P-B"], Texts(view, "Number"));

        var committed = await view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Predecessors", "p-a01ss+1d,P-A02", gantt.Snapshot.Version, 0, null));
        var pasted = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(2, "Predecessors", [["P-A01FF"]], Stamp(view), committed.Rejections, null));
        var refused = await view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Predecessors", "1", gantt.Snapshot.Version, pasted.Rejections, null));

        Assert.True(committed.Accepted && pasted.Accepted);
        Assert.Equal([string.Empty, string.Empty, "P-A01FF", "P-A01SS+1d,P-A02"], Texts(view, "Predecessors"));
        Assert.Contains("P-A01SS+1d,P-A02", view.Instance.CopyCells(0, 3, "Number", "Predecessors"), StringComparison.Ordinal);
        Assert.Equal("Task 1 doesn't exist.", refused.Reason);
    }

    [Fact]
    public void ANewFormatRedrawsTheNumbersAndTheSameValuesDoNot()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(4))], [Link("a", "b")]);
        var view = Show(gantt);

        view.Render(static parameters => parameters.Add(static p => p.WbsFormat, new GanttWbsFormat { Prefix = "X" }));

        Assert.Equal(["X1", "X2"], Texts(view, "Number"));
        Assert.Equal([string.Empty, "X1"], Texts(view, "Predecessors"));

        view.Render(static parameters => parameters.Add(static p => p.WbsFormat, null));

        Assert.Equal(["1", "2"], Texts(view, "Number"));

        view.Render(static parameters => parameters.Add(static p => p.WbsFormat, new GanttWbsFormat { Prefix = "X" }).Add(static p => p.Numbering, GanttNumbering.Row));

        Assert.Equal(["1", "2"], Texts(view, "Number"));
    }

    private static List<string> Texts(IRenderedComponent<MusselGanttView> view, string column) =>
        [.. view.FindAll($".mussel-gantt-table .mussel-gantt-row[data-id] [data-col='{column}']").Select(static x => x.TextContent.Trim())];

    private IRenderedComponent<MusselGanttView> Show(Gantt gantt) =>
        Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, gantt)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(static p => p.Numbering, GanttNumbering.Wbs)
            .Add(static p => p.WbsFormat, Format));
}
