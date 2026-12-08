namespace MusselGantt;

using static MusselGantt.ViewTestData;

public sealed class RenameViewTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public RenameViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheSelectionFollowsARenamedTask()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(6), Nov(6))], [Link("a", "b")]);
        var view = RenderView(gantt);
        await view.InvokeAsync(() => view.Instance.SelectAsync(["b", "a"], [new GanttDependencyKey("a", "b")]).AsTask());

        await view.InvokeAsync(() => gantt.RenameTask("b", "2"));

        Assert.Equal(["2", "a"], view.Instance.Selection.TaskIds);
        Assert.Equal([new GanttDependencyKey("a", "2")], view.Instance.Selection.Dependencies);
        Assert.Equal("2", view.Instance.Selection.ActiveTaskId);
        var arguments = controller.Invocations["select"][^1].Arguments;
        Assert.Equal(["2", "a"], (IEnumerable<string>)arguments[0]!);
        Assert.Equal(("2", 1), ((string?)arguments[2], (int)arguments[5]!));
        Assert.Equal(["a", "2", "c"], ShownIds(view));
    }

    [Fact]
    public async Task ACollapsedGroupStaysCollapsedUnderItsNewId()
    {
        IReadOnlyCollection<string>? reported = null;
        var gantt = Create([Task("g", Nov(2), Nov(3)), Task("a", Nov(2), Nov(3), "g"), Task("k", Nov(4), Nov(5))]);
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(p => p.CollapsedIdsChanged, x => reported = x));

        await view.InvokeAsync(() => gantt.RenameTask("g", "10"));

        Assert.Equal(["10"], reported);
        Assert.Equal(["10", "k"], ShownIds(view));
        Assert.Equal("false", view.Find(".mussel-gantt-row[data-id='10']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task RenamingAnotherTaskLeavesTheCollapsedGroupsUnreported()
    {
        var reports = 0;
        var gantt = Create([Task("g", Nov(2), Nov(3)), Task("a", Nov(2), Nov(3), "g"), Task("k", Nov(4), Nov(5))]);
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(p => p.CollapsedIdsChanged, _ => reports++));

        await view.InvokeAsync(() => gantt.RenameTask("a", "1"));

        Assert.Equal(0, reports);
        Assert.Equal(["g", "k"], ShownIds(view));
    }

    [Fact]
    public async Task AHiddenTaskStaysHiddenUnderItsNewId()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(6), Nov(6))]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "a" or "b"));

        await view.InvokeAsync(() => gantt.RenameTask("c", "3"));

        Assert.Equal(["a", "b"], ShownIds(view));
    }

    [Fact]
    public async Task AnEditStartedBeforeARenameIsRefused()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5))]);
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;

        await view.InvokeAsync(() => gantt.RenameTask("a", "1"));
        var result = await view.InvokeAsync(() => view.Instance.CommitCellAsync("b", "Name", "x", version, 0, null));

        Assert.Equal((false, "The schedule has changed. Try again."), (result.Accepted, result.Reason));
        Assert.Equal("b", gantt.Find("b")!.Name);
    }

    private static string?[] ShownIds(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id"))];

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
