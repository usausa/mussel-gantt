namespace MusselGantt;

using System.Text.Json;

using static MusselGantt.ViewTestData;

public sealed class SelectionRowTests : BunitContext
{
    private readonly BunitJSModuleInterop controller;

    public SelectionRowTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
    }

    [Fact]
    public async Task ACommandThatMovesTheRowsSendsTheSelectionAgain()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        await SelectRange(view, 1, 2);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.MoveDown, null, null));

        Assert.Equal("a,d,b,c,e", Order(gantt));
        Assert.Equal(["b", "c"], LastSelected());
    }

    [Fact]
    public async Task ARowAddedAboveByTheAppSendsTheSelectionAgain()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        await SelectRange(view, 1, 2);

        await view.InvokeAsync(() => gantt.Add(Task("new", Nov(2), Nov(3)), "a"));

        Assert.Equal(["b", "c"], LastSelected());
        Assert.Equal((2, 3), SentRange());
    }

    [Fact]
    public async Task RowsMovedByAParameterSendTheSelectionAgain()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        await SelectRange(view, 1, 2);

        view.Render(static parameters => parameters.Add(static p => p.ShowTotalRow, true));

        Assert.Equal(["b", "c"], LastSelected());
        Assert.Equal((2, 3), SentRange());
    }

    [Fact]
    public async Task RowsApartAreSentWithoutARange()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        await SelectRange(view, 1, 2);

        await view.InvokeAsync(() => gantt.Add(Task("new", Nov(2), Nov(3)), "c"));

        Assert.Equal(["b", "c"], LastSelected());
        Assert.Equal((-1, -1), SentRange());
    }

    [Fact]
    public async Task ASelectionMadeOnTheRowsBeforeTheChangeIsSentAgain()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        var stamp = Stamp(view);
        await view.InvokeAsync(() => gantt.Add(Task("new", Nov(2), Nov(3)), "a"));
        Assert.Empty(controller.Invocations["select"]);

        using var json = JsonDocument.Parse($$"""{"tasks":["b"],"links":[],"active":"b","column":"Name","rows":false,"from":-1,"to":-1,"stamp":{{stamp}},"turn":7,"excluded":[]}""");
        await view.InvokeAsync(() => view.Instance.OnScriptSelectionAsync(json.RootElement));

        Assert.Equal(["b"], LastSelected());
        Assert.Equal(7, (int)controller.Invocations["select"][^1].Arguments[8]!);
    }

    [Fact]
    public async Task ChangesThatKeepTheRowsDoNotSendTheSelection()
    {
        var gantt = Flat();
        var view = RenderView(gantt);
        await SelectRange(view, 1, 2);

        await view.InvokeAsync(() => gantt.SetProgress("a", 50));
        await view.InvokeAsync(() => gantt.SetDates("a", S(Nov(4)), F(Nov(5))));

        Assert.Empty(controller.Invocations["select"]);
    }

    [Fact]
    public async Task RowsMovedWithoutASelectionSendNothing()
    {
        var gantt = Flat();
        var view = RenderView(gantt);

        await view.InvokeAsync(() => gantt.Delete(["a"]));

        Assert.Empty(controller.Invocations["select"]);
    }

    [Fact]
    public async Task ATaskHiddenByTheToggleLeavesTheSelection()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(2), Nov(3))]);
        var view = RenderView(gantt);
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]));
        Assert.True(view.Instance.Commands[GanttCommands.Delete].IsEnabled);

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        Assert.Empty(view.Instance.Selection.TaskIds);
        Assert.Empty(LastSelected());
        Assert.False(view.Instance.Commands[GanttCommands.Delete].IsEnabled);
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.Delete));
        Assert.Equal("g,a,b", Order(gantt));
    }

    [Fact]
    public async Task ATaskHiddenByTheToggleOfItsResourceLeavesTheSelection()
    {
        var gantt = Flat();
        gantt.Add(new GanttResource { Id = "team", Name = "Team" });
        gantt.Add(new GanttResource { Id = "r", Name = "Kim", ParentId = "team" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new GanttAssignment("r")] });
        var view = RenderView(gantt);
        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]));

        await view.InvokeAsync(() => view.Instance.OnToggleResourceAsync("r"));
        Assert.Equal(["a"], view.Instance.Selection.TaskIds);

        await view.InvokeAsync(() => view.Instance.OnToggleResourceAsync("team"));

        Assert.Empty(view.Instance.Selection.TaskIds);
        Assert.False(view.Instance.Commands[GanttCommands.Delete].IsEnabled);
    }

    private static Gantt Flat() => Create("abcde".Select(static x => Task(x.ToString(), Nov(2), Nov(3))));

    private static string Order(Gantt gantt) => String.Join(',', gantt.Snapshot.Tasks.Select(static x => x.Id));

    private static Task SelectRange(IRenderedComponent<MusselGanttView> view, int from, int to)
    {
        var json = JsonSerializer.Deserialize<JsonElement>($$"""{"tasks":[],"links":[],"active":"c","column":"Name","rows":true,"from":{{from}},"to":{{to}},"stamp":{{Stamp(view)}},"turn":1,"excluded":[]}""");
        return view.InvokeAsync(() => view.Instance.OnScriptSelectionAsync(json));
    }

    private IEnumerable<string> LastSelected() => (IEnumerable<string>)controller.Invocations["select"][^1].Arguments[0]!;

    private (int First, int Last) SentRange()
    {
        var arguments = controller.Invocations["select"][^1].Arguments;
        return ((int)arguments[6]!, (int)arguments[7]!);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt) =>
        Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US")));
}
