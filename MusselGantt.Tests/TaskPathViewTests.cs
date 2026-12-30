namespace MusselGantt;

using static MusselGantt.ViewTestData;

public sealed class TaskPathViewTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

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
    public async Task TheTooltipsTellWhatSetsTheDatesOnlyWhileThePathIsShown()
    {
        var gantt = Create(
            [
                Task("first", Nov(2), Nov(3)),
                Task("second", Nov(2), Nov(3)),
                Task("both", Nov(4), Nov(5)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(4))) },
                Task("manual", Nov(4), Nov(5)) with { Mode = GanttTaskMode.Manual },
                Task("started", Nov(4), Nov(5)) with { Progress = 10 },
                Task("g", Nov(2), Nov(2)),
                Task("x", Nov(2), Nov(3), "g"),
                Task("y", Nov(4), Nov(5), "g")
            ],
            [Link("second", "both"), Link("first", "both")]);
        var view = RenderView(gantt);
        Assert.DoesNotContain("Scheduling factors", view.Markup, StringComparison.Ordinal);

        view.Render(static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        Assert.Null(Reasons(view, "first"));
        Assert.Equal("1,2,Start No Earlier Than", Reasons(view, "both"));
        Assert.Equal("Manually Scheduled", Reasons(view, "manual"));
        Assert.Equal("In progress", Reasons(view, "started"));
        Assert.Equal("7 (Start),8 (Finish)", Reasons(view, "g"));

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("first")! with { Finish = F(Nov(2)) }));
        Assert.Equal("2,Start No Earlier Than", Reasons(view, "both"));

        view.Render(static parameters => parameters.Add(static p => p.ShowTaskPath, false));
        Assert.DoesNotContain("Scheduling factors", view.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTooltipOfALateTaskNamesTheSuccessorsThatHoldIt()
    {
        var gantt = Create(
            [Task("late", Nov(2), Nov(3)) with { Mode = GanttTaskMode.AsLateAsPossible }, Task("next", Nov(12), Nov(13)), Task("same", Nov(10), Nov(16))],
            [Link("late", "next"), Link("late", "same", GanttDependencyType.StartToStart)]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "late"));
        Assert.Equal("2 (successor),3SS (successor)", Reasons(view, "late"));
    }

    [Theory]
    [InlineData(9, "2 (Start),3 (Start),4 (Start),5 (Start),6 (Start),7 (Start),8 (Start),9 (Start),10 (Start),10 (Finish)")]
    [InlineData(10, "2 (Start),3 (Start),4 (Start),5 (Start),6 (Start),7 (Start),8 (Start),9 (Start),10 (Start),11 (Start),…")]
    public void TheReasonsOfAGroupStopAtTen(int children, string expected)
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), .. Enumerable.Range(1, children).Select(x => Task($"c{x}", Nov(2), x == children ? Nov(4) : Nov(3), "g"))], []);

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        Assert.Equal(expected, Reasons(view, "g"));
    }

    [Theory]
    [InlineData(9, "1,2,3,4,5,6,7,8,9,Start No Earlier Than")]
    [InlineData(10, "1,2,3,4,5,6,7,8,9,10,…")]
    public void ThePredecessorsCountTowardsTheTenReasons(int predecessors, string expected)
    {
        var names = Enumerable.Range(1, predecessors).Select(static x => $"p{x}").ToList();
        var gantt = Create([.. names.Select(static x => Task(x, Nov(2), Nov(3))), Task("next", Nov(4), Nov(5)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(4))) }], [.. names.Select(static x => Link(x, "next"))]);

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTaskPath, true));

        Assert.Equal(expected, Reasons(view, "next"));
    }

    [Fact]
    public void ATooltipOfTheAppHasNoReasons()
    {
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowTaskPath, true).Add(static p => p.TooltipText, static x => x.Id));

        Assert.Equal("build", view.Find(".mussel-gantt-task[data-id='build'] title").TextContent);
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
        view.InvokeAsync(() => view.Instance.SelectAsync(ids));

    private static string? Reasons(IRenderedComponent<MusselGanttView> view, string id)
    {
        const string label = "Scheduling factors: ";
        return view.Find($".mussel-gantt-task[data-id='{id}'] title").TextContent.Split('\n').FirstOrDefault(static x => x.StartsWith(label, StringComparison.Ordinal))?[label.Length..];
    }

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
