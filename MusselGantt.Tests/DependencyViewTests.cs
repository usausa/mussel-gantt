namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

using ViewParameters = Bunit.ComponentParameterCollectionBuilder<MusselGantt.MusselGanttView>;

public sealed class DependencyViewTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public DependencyViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void LabelsAreShownOnlyWhenTurnedOnAndNotOnAPlainDependency()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(3)), Task("b", Nov(9), Nov(10)), Task("c", Nov(9), Nov(10)), Task("d", Nov(9), Nov(10)), Task("e", Nov(9), Nov(10))],
            [
                Link("a", "b"),
                Link("a", "c") with { Lag = new GanttLag(2) },
                Link("a", "d", GanttDependencyType.StartToStart),
                Link("a", "e", GanttDependencyType.FinishToFinish) with { Lag = new GanttLag(-50, GanttLagUnit.Percent) }
            ]);
        var view = RenderView(gantt);
        Assert.Empty(view.FindAll(".mussel-gantt-link-labels"));

        view.Render(static parameters => parameters.Add(static p => p.ShowDependencyLabels, true));

        Assert.Equal(["a>c FS+2d", "a>d SS", "a>e FF-50%"], Labels(view));

        view.Render(static parameters => parameters.Add(static p => p.ShowDependencies, false));
        Assert.Empty(Labels(view));

        view.Render(static parameters => parameters.Add(static p => p.ShowDependencies, true).Add(static p => p.ViewMode, GanttViewMode.Resources));
        Assert.Empty(Labels(view));
    }

    [Theory]
    [InlineData(9, 2, false)]
    [InlineData(3, -1, true)]
    public void ALabelSitsOnTheLineBetweenTheRowsNextToTheSuccessor(int day, int lag, bool turnsBack)
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("x", Nov(2), Nov(3)), Task("b", Nov(day), Nov(10))], [Link("a", "b") with { Lag = new GanttLag(lag) }]);

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowDependencyLabels, true));

        var axis = view.Instance.Axis;
        var exit = axis.XEnd(Nov(3)) + Geometry.LineOut;
        var x = turnsBack ? (exit + axis.X(Nov(day)) - Geometry.LineOut) / 2 : exit;
        var text = view.Find(".mussel-gantt-link-label text");
        Assert.Equal((Svg.Number(x), "56"), (text.GetAttribute("x"), text.GetAttribute("y")));
        var box = view.Find(".mussel-gantt-link-label rect");
        Assert.Equal(x, Number(box, "x") + (Number(box, "width") / 2), 0.02);
        Assert.Equal(56, Number(box, "y") + (Number(box, "height") / 2), 0.02);
    }

    [Fact]
    public async Task LabelsFollowTheLagTheLanguageAndTheTaskPath()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(3)), Task("b", Nov(9), Nov(10)), Task("c", Nov(2), Nov(3)), Task("d", Nov(9), Nov(10))],
            [Link("a", "b") with { Lag = new GanttLag(1, GanttLagUnit.WorkingWeeks) }, Link("c", "d", GanttDependencyType.StartToFinish)]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowDependencyLabels, true).Add(static p => p.ShowTaskPath, true));
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["a"], ActiveTaskId = "a" }));

        Assert.Equal(["a>b FS+1w", "c>d SF"], Labels(view));
        Assert.Equal(["mussel-gantt-link-label", "mussel-gantt-link-label mussel-gantt-off-path"], view.FindAll(".mussel-gantt-link-label").Select(static x => x.GetAttribute("class")));

        await view.InvokeAsync(() => gantt.Replace(gantt.Snapshot.FindDependency("a", "b")! with { Lag = default }));
        Assert.Equal(["c>d SF"], Labels(view));

        await view.InvokeAsync(() => gantt.Replace(gantt.Snapshot.FindDependency("a", "b")! with { Lag = new GanttLag(3, GanttLagUnit.CalendarDays) }));
        Assert.Equal(["a>b FS+3ed", "c>d SF"], Labels(view));
        view.Render(static parameters => parameters.Add(static p => p.Culture, CultureInfo.GetCultureInfo("ja-JP")));
        Assert.Equal(TextFormats.Relation(gantt.Snapshot.FindDependency("a", "b")!, new MusselGanttOptions().LanguageFor(CultureInfo.GetCultureInfo("ja-JP"))), Labels(view)[0][4..]);
    }

    [Fact]
    public void TheFunctionAddsItsClassesToLinesAndArrows()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(4), Nov(5)), Task("d", Nov(4), Nov(5))],
            [Link("a", "b"), Link("a", "c"), Link("a", "d")]);

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.DependencyClass, static x => x.SuccessorId switch { "b" => "external mussel-gantt-link-bad  1bad", "c" => "late external", _ => null }));

        Assert.Equal("mussel-gantt-link external", LinkClass(view, "a", "b"));
        Assert.Equal("mussel-gantt-link late external", LinkClass(view, "a", "c"));
        Assert.Equal("mussel-gantt-link", LinkClass(view, "a", "d"));
        Assert.Equal("mussel-gantt-arrow external", MarkerClass(view, "a", "b"));
        Assert.Equal("mussel-gantt-arrow late external", MarkerClass(view, "a", "c"));
        Assert.Equal("mussel-gantt-arrow", MarkerClass(view, "a", "d"));
    }

    [Fact]
    public async Task ArrowsKeepTheColorOfAViolationThePathAndTheCriticalPath()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }, Task("x", Nov(2), Nov(3)), Task("y", Nov(4), Nov(5))],
            [Link("a", "b"), Link("a", "c"), Link("x", "y")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.DependencyClass, static _ => "app").Add(static p => p.ShowCriticalPath, true));

        Assert.Equal(("mussel-gantt-link mussel-gantt-link-bad app", "mussel-gantt-arrow mussel-gantt-arrow-bad"), (LinkClass(view, "a", "c"), MarkerClass(view, "a", "c")));
        Assert.Equal(("mussel-gantt-link mussel-gantt-link-critical app", "mussel-gantt-arrow mussel-gantt-arrow-critical"), (LinkClass(view, "x", "y"), MarkerClass(view, "x", "y")));

        view.Render(static parameters => parameters.Add(static p => p.ShowTaskPath, true).Add(static p => p.ShowCriticalPath, false));
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["b"], ActiveTaskId = "b" }));

        Assert.Equal(("mussel-gantt-link mussel-gantt-path-predecessor app", "mussel-gantt-arrow mussel-gantt-arrow-predecessor"), (LinkClass(view, "a", "b"), MarkerClass(view, "a", "b")));
        Assert.Equal(("mussel-gantt-link mussel-gantt-off-path app", "mussel-gantt-arrow app"), (LinkClass(view, "x", "y"), MarkerClass(view, "x", "y")));
    }

    [Fact]
    public async Task TheFunctionRunsOncePerShownLineUntilTheGanttOrTheFunctionChanges()
    {
        var gantt = Create(
            [.. Enumerable.Range(0, 200).Select(static i => Task($"t{i}", Nov(2), Nov(3)))],
            [Link("t0", "t1"), Link("t0", "t199", GanttDependencyType.StartToStart), Link("t150", "t151"), Link("t30", "t31")]);
        var calls = new List<string>();
        string? Track(GanttDependency dependency)
        {
            calls.Add(dependency.SuccessorId);
            return gantt.Find("t199")!.Progress > 0 ? "started" : null;
        }

        var view = RenderView(gantt, parameters => parameters.Add(static p => p.DependencyClass, Track));

        Assert.Equal(["t1", "t199", "t31"], calls.Order(StringComparer.Ordinal));

        calls.Clear();
        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 30));
        await ScrollAsync(20, 50);

        Assert.Empty(calls);

        await view.InvokeAsync(() => gantt.SetProgress("t199", 50));

        Assert.Equal(["t199", "t31"], calls.Order(StringComparer.Ordinal));
        Assert.Equal("mussel-gantt-link started", LinkClass(view, "t0", "t199"));
        Assert.Equal("mussel-gantt-link started", LinkClass(view, "t30", "t31"));

        await ScrollAsync(140, 170);

        Assert.Equal(["t151", "t199", "t31"], calls.Order(StringComparer.Ordinal));

        Task ScrollAsync(int first, int last) =>
            view.InvokeAsync(() => view.Instance.OnWindow(view.Instance.Axis.Origin.DayNumber, first, last, 0, view.Instance.Axis.DayCount - 1));
    }

    [Fact]
    public async Task AnExportHasItsOwnArrowsAndTheLabels()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5))], [Link("a", "b", GanttDependencyType.StartToStart)]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.DependencyClass, static _ => "app").Add(static p => p.ShowDependencyLabels, true));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var url = view.Find(".mussel-gantt-export .mussel-gantt-link").GetAttribute("marker-end")!;
        Assert.StartsWith("url(#mussel-gantt-export-", url, StringComparison.Ordinal);
        Assert.Equal("mussel-gantt-arrow app", view.Find($".mussel-gantt-export marker[id='{url[5..^1]}']").GetAttribute("class"));
        Assert.Equal("SS", view.Find(".mussel-gantt-export .mussel-gantt-link-label text").TextContent);
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TypesThatAreNotAllowedCannotBeCreatedByADrag()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(9), Nov(10)), Task("d", Nov(9), Nov(10))], [Link("a", "b", GanttDependencyType.StartToStart)]);
        var view = RenderView(gantt, FinishToStartOnly);

        var refused = await view.InvokeAsync(() => view.Instance.CommitConnectAsync("a", "c", GanttDependencyType.FinishToFinish, gantt.Snapshot.Version, 0, null));
        var moved = await view.InvokeAsync(() => view.Instance.CommitReconnectAsync(new GanttDependencyKey("a", "b"), false, "c", GanttDependencyType.StartToStart, gantt.Snapshot.Version, refused.Rejections, null));
        var turned = await view.InvokeAsync(() => view.Instance.CommitReconnectAsync(new GanttDependencyKey("a", "b"), false, "b", GanttDependencyType.StartToFinish, gantt.Snapshot.Version, moved.Rejections, null));
        Assert.Equal((false, "FF dependencies can't be created."), (refused.Accepted, refused.Reason));
        Assert.Equal((false, "SS dependencies can't be created."), (moved.Accepted, moved.Reason));
        Assert.Equal((false, "SF dependencies can't be created."), (turned.Accepted, turned.Reason));
        Assert.Equal("a>b SS", Links(gantt));

        var allowed = await view.InvokeAsync(() => view.Instance.CommitConnectAsync("a", "c", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, turned.Rejections, null));
        var replaced = await view.InvokeAsync(() => view.Instance.CommitReconnectAsync(new GanttDependencyKey("a", "b"), false, "b", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, allowed.Rejections, null));

        Assert.True(allowed.Accepted);
        Assert.True(replaced.Accepted);
        Assert.Equal("a>c FS a>b FS", Links(gantt));
    }

    [Fact]
    public async Task ADependencyThatIsAlreadyThereKeepsItsTypeInCellsAndTheWindow()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(9), Nov(10))], [Link("a", "c", GanttDependencyType.StartToStart)]);
        var view = RenderView(gantt, FinishToStartOnly);

        var added = await CommitAsync(view, "1SS,2SS", 0);
        var changed = await CommitAsync(view, "1FF", added.Rejections);
        Assert.Equal((false, "SS dependencies can't be created."), (added.Accepted, added.Reason));
        Assert.Equal((false, "FF dependencies can't be created."), (changed.Accepted, changed.Reason));

        var kept = await CommitAsync(view, "1SS+1d,2", changed.Rejections);
        Assert.True(kept.Accepted);
        Assert.Equal("a>c SS+1d b>c FS", Links(gantt));

        var key = new GanttDependencyKey("a", "c");
        var other = await view.InvokeAsync(() => view.Instance.CommitDependencyAsync(key, GanttDependencyType.StartToFinish, "1d", kept.Rejections, null));
        var lag = await view.InvokeAsync(() => view.Instance.CommitDependencyAsync(key, GanttDependencyType.StartToStart, "2w", other.Rejections, null));
        Assert.Equal((false, "SF dependencies can't be created."), (other.Accepted, other.Reason));
        Assert.True(lag.Accepted);
        Assert.Equal("a>c SS+2w b>c FS", Links(gantt));
    }

    [Fact]
    public async Task CommandsThatMakeFinishToStartDependenciesFollowTheAllowedTypes()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(9), Nov(10))], [Link("a", "b")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.AutoLinkEnabled, true));
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["b", "c"], ActiveTaskId = "b" }));
        var changes = 0;
        view.Instance.Commands.Changed += (_, _) => changes++;
        Assert.Equal([true, true, true], Enabled());

        view.Render(static parameters => parameters.Add(static p => p.AllowedDependencyTypes, GanttDependencyTypes.All & ~GanttDependencyTypes.FinishToStart));

        Assert.True(changes > 0);
        Assert.Equal([false, false, false], Enabled());

        view.Render(FinishToStartOnly);
        Assert.Equal([true, true, true], Enabled());

        view.Render(static parameters => parameters.Add(static p => p.AllowedDependencyTypes, GanttDependencyTypes.StartToStart));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.InsertTask, null, null));
        Assert.Equal((4, "a>b FS"), (gantt.Snapshot.Tasks.Length, Links(gantt)));

        bool[] Enabled() => [.. new[] { GanttCommands.Link, GanttCommands.InsertSuccessor, GanttCommands.InsertPredecessor }.Select(x => view.Instance.Commands[x].IsEnabled)];
    }

    private static void FinishToStartOnly(ViewParameters parameters) => parameters.Add(static p => p.AllowedDependencyTypes, GanttDependencyTypes.FinishToStart);

    private static Task<ScriptCommitResult> CommitAsync(IRenderedComponent<MusselGanttView> view, string text, int rejections) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Predecessors", text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private static string Links(Gantt gantt)
    {
        var language = new MusselGanttOptions().LanguageFor(English);
        return String.Join(' ', gantt.Snapshot.Dependencies.Select(x => $"{x.PredecessorId}>{x.SuccessorId} {TextFormats.TypeName(x.Type)}{(x.Lag.Value == 0 ? string.Empty : TextFormats.Lag(x.Lag, language))}"));
    }

    private static string[] Labels(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-link-label").Select(static x => $"{x.GetAttribute("data-from")}>{x.GetAttribute("data-to")} {x.TextContent}")];

    private static double Number(AngleSharp.Dom.IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static string? LinkClass(IRenderedComponent<MusselGanttView> view, string from, string to) =>
        view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("class");

    private static string? MarkerClass(IRenderedComponent<MusselGanttView> view, string from, string to)
    {
        var url = view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("marker-end")!;
        return view.Find($"marker[id='{url[5..^1]}']").GetAttribute("class");
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ViewParameters>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
