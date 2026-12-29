namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class LinkIndicatorTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public LinkIndicatorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheLinkedRowsOfTheActiveTaskFollowTheSelectionWithoutRenderingTheView()
    {
        var view = RenderView(Many());
        var axis = view.Instance.Axis;
        Assert.Null(Links(view));
        var renders = view.Find(".mussel-gantt").GetAttribute("data-render");

        await Select(view, "t20");

        var ends = Links(view)!.Value;
        Assert.Equal((20, Left(axis, 4), "t20"), Read(ends.GetProperty("active")));
        Assert.Equal([(2, Left(axis, 2), "t2"), (45, Left(axis, 9), "t45")], ends.GetProperty("others").EnumerateArray().Select(Read));
        Assert.Equal(view.Find(".mussel-gantt-link[data-from='t2'][data-to='t20']").GetAttribute("d"), ends.GetProperty("others")[0].GetProperty("path").GetString());
        Assert.Equal(renders, view.Find(".mussel-gantt").GetAttribute("data-render"));

        var indicators = view.FindComponent<GanttLinkIndicators>();
        var count = indicators.RenderCount;
        view.Render(static parameters => parameters.Add(static p => p.ShowToday, false));
        Assert.Equal(count, indicators.RenderCount);
        renders = view.Find(".mussel-gantt").GetAttribute("data-render");

        await Select(view, "t2");
        Assert.Equal(["t20"], Names(view));

        await Select(view, "t3");
        Assert.Null(Links(view));
        Assert.Equal(renders, view.Find(".mussel-gantt").GetAttribute("data-render"));
    }

    [Fact]
    public async Task TheLinksFollowTheEditsOfTheTasks()
    {
        var gantt = Many();
        var view = RenderView(gantt);
        await Select(view, "t20");

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("t45")! with { Name = "renamed" }));
        Assert.Equal(["t2", "renamed"], Names(view));

        await view.InvokeAsync(() => gantt.Disconnect("t2", "t20"));
        Assert.Equal(["renamed"], Names(view));
    }

    [Fact]
    public async Task AClosedGroupCountsTheLinksOfTheTasksInsideAndHiddenOrNearRowsAreLeftOut()
    {
        var gantt = Create(
            [
                Task("before", Nov(2), Nov(3)),
                Task("g", Nov(4), Nov(4)),
                Task("x", Nov(4), Nov(5), "g"),
                Task("y", Nov(6), Nov(9), "g"),
                Task("h", Nov(10), Nov(10)),
                Task("z", Nov(10), Nov(11), "h"),
                Task("w", Nov(10), Nov(11), "h"),
                Task("last", Nov(12), Nov(13))
            ],
            [Link("before", "x"), Link("x", "y"), Link("y", "z"), Link("y", "w"), Link("z", "last")]);
        var view = RenderView(gantt);

        await Select(view, "g");
        Assert.Null(Links(view));

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));
        Assert.Equal(["before", "z", "w"], Names(view));

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("h"));
        Assert.Equal(["before", "h"], Names(view));

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id != "before"));
        Assert.Equal(["h"], Names(view));
    }

    [Fact]
    public async Task TheSettingsThatHideTheLinksOrTheIndicatorsHideTheseToo()
    {
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ShowDependencies, false))).FindAll(".mussel-gantt-link-indicators"));
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ShowOffscreenIndicators, false))).FindAll(".mussel-gantt-link-indicators"));
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources))).FindAll(".mussel-gantt-link-indicators"));
        Assert.NotNull(Links(await SelectedAsync(static parameters => parameters.Add(static p => p.ReadOnly, true))));
    }

    private static string Left(TimeAxis axis, int day) => Svg.Number(axis.X(Nov(day)));

    private static (int Row, string Left, string? Name) Read(JsonElement end) =>
        (end.GetProperty("row").GetInt32(), Svg.Number(end.GetProperty("left").GetDouble()), end.GetProperty("name").GetString());

    private static JsonElement? Links(IRenderedComponent<MusselGanttView> view) =>
        view.Find(".mussel-gantt-link-indicators").GetAttribute("data-links") is { } text ? JsonElement.Parse(text) : null;

    private static string?[] Names(IRenderedComponent<MusselGanttView> view) =>
        [.. Links(view)!.Value.GetProperty("others").EnumerateArray().Select(static x => x.GetProperty("name").GetString())];

    private static Task Select(IRenderedComponent<MusselGanttView> view, string id) =>
        view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = [id], ActiveTaskId = id }));

    private static Gantt Many() => Create(
        Enumerable.Range(0, 50).Select(static i => i switch
        {
            20 => Task("t20", Nov(4), Nov(6)),
            45 => Task("t45", Nov(9), Nov(10)),
            _ => Task($"t{i}", Nov(2), Nov(3))
        }),
        [Link("t2", "t20"), Link("t20", "t45")]);

    private async Task<IRenderedComponent<MusselGanttView>> SelectedAsync(Action<ComponentParameterCollectionBuilder<MusselGanttView>> configure)
    {
        var view = RenderView(Many(), configure);
        await Select(view, "t20").ConfigureAwait(true);
        return view;
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
