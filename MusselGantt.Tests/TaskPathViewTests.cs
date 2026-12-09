namespace MusselGantt;

using static MusselGantt.ViewTestData;

public sealed class TaskPathViewTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public TaskPathViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task ThePathStaysHiddenUntilItIsTurnedOn()
    {
        var view = RenderView(Chain());

        await Select(view, "build");

        Assert.Empty(view.FindAll(".mussel-gantt-off-path, .mussel-gantt-path-predecessor, .mussel-gantt-path-successor"));
        Assert.False(view.Instance.Commands[GanttCommands.TaskPath].IsChecked);
    }

    [Fact]
    public async Task ThePathColorsItsLinksAndDimsTheRest()
    {
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        await Select(view, "build");

        Assert.Equal("mussel-gantt-link mussel-gantt-path-predecessor", LinkClass(view, "needs", "design"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-predecessor mussel-gantt-path-slack", LinkClass(view, "survey", "design"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-predecessor", LinkClass(view, "design", "build"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor", LinkClass(view, "build", "test"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor mussel-gantt-path-slack", LinkClass(view, "test", "launch"));
        Assert.Equal("mussel-gantt-link mussel-gantt-off-path", LinkClass(view, "other", "extra"));
        Assert.Equal("mussel-gantt-arrow mussel-gantt-arrow-predecessor mussel-gantt-arrow-slack", MarkerClass(view, "survey", "design"));
        Assert.Equal("mussel-gantt-arrow mussel-gantt-arrow-successor", MarkerClass(view, "build", "test"));
        Assert.Equal("mussel-gantt-arrow", MarkerClass(view, "other", "extra"));
        Assert.Equal(["other", "extra"], DimmedBars(view));
    }

    [Fact]
    public async Task ThePathFollowsTheActiveTaskOnly()
    {
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowTaskPath, true));
        await Select(view, "build");

        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["build", "other"], ActiveTaskId = "other" }));

        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor", LinkClass(view, "other", "extra"));
        Assert.Equal("mussel-gantt-link mussel-gantt-off-path", LinkClass(view, "design", "build"));
        Assert.Equal(["needs", "survey", "design", "build", "test", "launch"], DimmedBars(view));
    }

    [Fact]
    public async Task TheLinksInsideTheChosenGroupStayPlain()
    {
        var gantt = Create(
            [
                Task("before", Nov(2), Nov(4)),
                Task("g", Nov(5), Nov(5)),
                Task("x", Nov(5), Nov(6), "g"),
                Task("y", Nov(9), Nov(10), "g"),
                Task("after", Nov(11), Nov(12))
            ],
            [Link("before", "g"), Link("x", "y"), Link("g", "after")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        await Select(view, "g");

        Assert.Equal("mussel-gantt-link mussel-gantt-path-predecessor", LinkClass(view, "before", "g"));
        Assert.Equal("mussel-gantt-link", LinkClass(view, "x", "y"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor", LinkClass(view, "g", "after"));
        Assert.Empty(DimmedBars(view));
    }

    [Fact]
    public async Task TheCommandAndTheMenuTurnThePathOnAndOff()
    {
        var changes = new List<bool>();
        var view = RenderView(Chain(), parameters => parameters.Add(static p => p.ShowTaskPathChanged, changes.Add));
        await Select(view, "build");

        var before = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.TaskPath, null, null));
        var after = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));

        Assert.False(before.Single(static x => x.Name == GanttCommands.TaskPath).Checked);
        Assert.All(before.Where(static x => x.Name is not (GanttCommands.TaskPath or GanttCommands.CriticalPath or GanttCommands.ChangePreview)), static x => Assert.Null(x.Checked));
        Assert.True(after.Single(static x => x.Name == GanttCommands.TaskPath).Checked);
        Assert.Equal("Task Path", after.Single(static x => x.Name == GanttCommands.TaskPath).Label);
        Assert.Equal([true], changes);
        Assert.True(view.Instance.Commands[GanttCommands.TaskPath].IsChecked);
        Assert.Equal(["other", "extra"], DimmedBars(view));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.TaskPath, null, null));

        Assert.Equal([true, false], changes);
        Assert.False(view.Instance.Commands[GanttCommands.TaskPath].IsChecked);
        Assert.Empty(view.FindAll(".mussel-gantt-off-path, .mussel-gantt-path-predecessor"));
    }

    [Fact]
    public async Task TheParameterTurnsThePathOn()
    {
        var view = RenderView(Chain());
        await Select(view, "build");

        view.Render(static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        Assert.True(view.Instance.Commands[GanttCommands.TaskPath].IsChecked);
        Assert.Equal(["other", "extra"], DimmedBars(view));
    }

    [Fact]
    public async Task TheExportLeavesThePathOut()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowTaskPath, true));
        await Select(view, "build");
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Empty(svg.QuerySelectorAll(".mussel-gantt-off-path, .mussel-gantt-path-predecessor, .mussel-gantt-path-successor"));
        Assert.Equal(2, svg.QuerySelectorAll("marker").Length);
        Assert.Equal(["other", "extra"], DimmedBars(view));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private static Gantt Chain() => Create(
        [
            Task("needs", Nov(2), Nov(4)),
            Task("survey", Nov(2), Nov(3)),
            Task("design", Nov(5), Nov(6)),
            Task("build", Nov(9), Nov(11)),
            Task("test", Nov(12), Nov(13)),
            new GanttTask { Id = "launch", Name = "launch", Kind = GanttTaskKind.Milestone, Start = F(Nov(18)), Finish = F(Nov(18)) },
            Task("other", Nov(4), Nov(6)),
            Task("extra", Nov(9), Nov(10))
        ],
        [Link("needs", "design"), Link("survey", "design"), Link("design", "build"), Link("build", "test"), Link("test", "launch"), Link("other", "extra")]);

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids).AsTask());

    private static string? LinkClass(IRenderedComponent<MusselGanttView> view, string from, string to) =>
        view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("class");

    private static string? MarkerClass(IRenderedComponent<MusselGanttView> view, string from, string to)
    {
        var url = view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("marker-end")!;
        return view.Find($"marker[id='{url[5..^1]}']").GetAttribute("class");
    }

    private static string[] DimmedBars(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-bars .mussel-gantt-off-path").Select(static x => x.GetAttribute("data-id")!)];

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
