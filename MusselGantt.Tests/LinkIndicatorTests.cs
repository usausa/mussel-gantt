namespace MusselGantt;

using System.Text.Json;

using Microsoft.AspNetCore.Components;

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
    public async Task ATaskUnderAClosedHeadingIsShownAtTheHeading()
    {
        var gantt = Create(
            [
                Task("a", Nov(4), Nov(5)) with { Notes = "blue" },
                Task("b", Nov(2), Nov(3)) with { Notes = "blue" },
                Task("c", Nov(9), Nov(10)) with { Notes = "red" },
                Task("d", Nov(11), Nov(12))
            ],
            [Link("a", "c"), Link("c", "d")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.GroupBy, static x => x.Notes));
        var axis = view.Instance.Axis;
        await Select(view, "c");
        Assert.Equal([(1, Left(axis, 4), "a"), (6, Left(axis, 11), "d")], Links(view)!.Value.GetProperty("others").EnumerateArray().Select(Read));

        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync("blue"));

        Assert.Equal((2, Left(axis, 9), "c"), Read(Links(view)!.Value.GetProperty("active")));
        Assert.Equal([(0, Left(axis, 2), "blue"), (4, Left(axis, 11), "d")], Links(view)!.Value.GetProperty("others").EnumerateArray().Select(Read));

        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync(string.Empty));

        Assert.Equal([(0, Left(axis, 2), "blue"), (3, Left(axis, 11), "(None)")], Links(view)!.Value.GetProperty("others").EnumerateArray().Select(Read));

        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
        try
        {
            view.Render();

            Assert.Equal(["blue", "(なし)"], Names(view));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        view.Render();
        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync("red"));

        Assert.True((Links(view) is not { } ends) || (Read(ends.GetProperty("active")) == (1, Left(axis, 9), "red")));
    }

    [Fact]
    public async Task TheSettingsThatHideTheLinksOrTheIndicatorsHideTheseToo()
    {
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ShowDependencies, false))).FindAll(".mussel-gantt-link-indicators"));
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ShowOffscreenIndicators, false))).FindAll(".mussel-gantt-link-indicators"));
        Assert.Empty((await SelectedAsync(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources))).FindAll(".mussel-gantt-link-indicators"));
        Assert.NotNull(Links(await SelectedAsync(static parameters => parameters.Add(static p => p.ReadOnly, true))));
    }

    [Fact]
    public async Task ATaskIsSelectedWhileItsResourceIsClosedAfterTheTasksWereShown()
    {
        var gantt = Many();
        gantt.Add(new GanttResource { Id = "p1", Name = "Aoki" });
        gantt.Replace(gantt.Find("t20")! with { Assignments = [new GanttAssignment("p1")] });
        gantt.Replace(gantt.Find("t45")! with { Assignments = [new GanttAssignment("p1")] });
        var view = RenderView(gantt);
        await Select(view, "t2");
        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.CollapsedResourceIds, ["p1"]));

        await Select(view, "t20");

        Assert.Equal("t20", view.Instance.Selection.ActiveTaskId);
        Assert.Empty(view.FindAll(".mussel-gantt-link-indicators"));

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));
        Assert.Equal(["t2", "t45"], Names(view));

        await Select(view, "t2");
        Assert.Equal(["t20"], Names(view));
    }

    [Fact]
    public async Task TheLinkedRowsAreNotReadWhileTheyAreHidden()
    {
        await AssertNotRead(static parameters => parameters.Add(static p => p.ShowDependencies, false));
        await AssertNotRead(static parameters => parameters.Add(static p => p.ShowOffscreenIndicators, false));
        await AssertNotRead(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));
        await AssertNotRead(static parameters => parameters.Add(static p => p.Layout, GanttLayout.Table));
    }

    private async Task AssertNotRead(Action<ComponentParameterCollectionBuilder<MusselGanttView>> hide)
    {
        var view = RenderView(Many());
        var reads = 0;
        var indicators = view.FindComponent<GanttLinkIndicators>().Instance;
        await view.InvokeAsync(() => indicators.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(GanttLinkIndicators.Ends)] = new Func<string?>(() =>
            {
                reads++;
                return null;
            })
        }))).ConfigureAwait(true);
        var before = reads;
        await Select(view, "t2").ConfigureAwait(true);
        Assert.Equal(before + 1, reads);

        view.Render(hide);
        before = reads;
        await Select(view, "t20").ConfigureAwait(true);

        Assert.Equal(before, reads);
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
