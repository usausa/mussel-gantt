namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class RollupTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

    private readonly BunitJSModuleInterop module;

    public RollupTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void NothingIsDrawnUntilItIsAskedForAndOnlyOverClosedGroups()
    {
        var view = RenderView(Nested(), static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]), false);
        Assert.Empty(view.FindAll("[class*='mussel-gantt-rollup']"));

        view.Render(static parameters => parameters.Add(static p => p.ShowRollup, true));
        Assert.Equal(["g"], RowsOf(view));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedIds, ["h"]));
        Assert.Equal(["h"], RowsOf(view));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedIds, []));
        Assert.Empty(view.FindAll("[class*='mussel-gantt-rollup']"));
    }

    [Fact]
    public void TheTasksOfInnerGroupsStandOverTheOutermostClosedGroup()
    {
        var view = RenderView(Nested(), static parameters => parameters.Add(static p => p.CollapsedIds, ["g", "h"]));

        Assert.Equal([Bar(view, 2, 4), Bar(view, 5, 6), Bar(view, 11, 13)], Bars(view, "g"));
        var mark = view.Instance.Axis.X(Nov(16)) + 12;
        Assert.Equal([$"M{Svg.Number(mark - 5.04)} 14l5.04 -5.04l5.04 5.04l-5.04 5.04z"], [.. Paths(view, "g").Skip(1).Select(static x => x.GetAttribute("d"))]);
        Assert.Equal(["title", "rest", "mussel-gantt-frame", "edge", "bars", "edge", "marks", "label"], Kinds(view, "g"));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedIds, ["h"]));

        Assert.Equal([Bar(view, 2, 4), Bar(view, 5, 6)], Bars(view, "h"));
    }

    [Fact]
    public void FilteredOutTasksAreLeftOut()
    {
        var view = RenderView(Nested(), static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]).Add(static p => p.TaskFilter, static x => x.Id is "b" or "c"));

        Assert.Equal([Bar(view, 5, 6), Bar(view, 11, 13)], Bars(view, "g"));

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id == "c"));

        Assert.Equal([Bar(view, 11, 13)], Bars(view, "g"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HeadingsAndResourceRowsHaveNoBarsOverThem(bool grouped)
    {
        var gantt = Nested();
        gantt.Add(new GanttResource { Id = "r", Name = "r" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]).Add(static p => p.CollapsedGroups, ["x"]).Add(static p => p.CollapsedResourceIds, ["r"]));
        Assert.NotEmpty(view.FindAll(".mussel-gantt-rollup"));

        view.Render(parameters => _ = grouped ? parameters.Add(static p => p.GroupBy, static _ => "x") : parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        Assert.Empty(view.FindAll("[class*='mussel-gantt-rollup']"));
    }

    [Fact]
    public void TheColorsTheStatesAndTheClassesOfTheTasksAreOnTheirBars()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(3), "g") with { Progress = 100 },
                Task("b", Nov(4), Nov(5), "g") with { Progress = 10, Color = "#ff0000" },
                Task("c", Nov(9), Nov(20), "g"),
                Task("d", Nov(9), Nov(10), "g") with { Progress = 60 },
                Task("e", Nov(12), Nov(13), "g") with { Progress = 30 }
            ]);
        gantt.SetStatusDate(F(Nov(6)));
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(static p => p.ShowCriticalPath, true)
            .Add(static p => p.ShowLateTasks, true)
            .Add(static p => p.TaskClass, static x => x.Id == "e" ? "outsourced mussel-gantt-bar" : null));

        Assert.Equal(
            [
                "mussel-gantt-rollup mussel-gantt-is-complete",
                "mussel-gantt-rollup mussel-gantt-is-in-progress mussel-gantt-is-late",
                "mussel-gantt-rollup mussel-gantt-is-not-started mussel-gantt-is-critical",
                "mussel-gantt-rollup mussel-gantt-is-in-progress mussel-gantt-is-ahead",
                "mussel-gantt-rollup mussel-gantt-is-in-progress mussel-gantt-is-ahead outsourced"
            ],
            Paths(view, "g").Select(static x => x.GetAttribute("class")));
        Assert.Equal([false, true, false, false, false], Paths(view, "g").Select(static x => x.GetAttribute("style") == "--mussel-gantt-c:#ff0000"));
        Assert.Equal([false, false, true, false, false], view.FindAll(".mussel-gantt-rollup-edge").Select(static x => x.ClassList.Contains("mussel-gantt-rollup-critical")));
    }

    [Fact]
    public void AChangedParameterIsFollowedWithoutAWrite()
    {
        var gantt = Nested();
        gantt.SetStatusDate(F(Nov(5)));
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]).Add(static p => p.TaskClass, static _ => "first"));
        Assert.All(Paths(view, "g"), static x => Assert.Contains("first", x.ClassList));
        Assert.Contains(Paths(view, "g"), static x => x.ClassList.Contains("mussel-gantt-is-late"));
        Assert.Contains(" 11H", Paths(view, "g")[0].GetAttribute("d"), StringComparison.Ordinal);

        view.Render(static parameters => parameters.Add(static p => p.RowHeight, 40));
        Assert.Contains(" 16H", Paths(view, "g")[0].GetAttribute("d"), StringComparison.Ordinal);

        view.Render(static parameters => parameters.Add(static p => p.TaskClass, static _ => "second"));
        Assert.All(Paths(view, "g"), static x => Assert.Contains("second", x.ClassList));

        view.Render(static parameters => parameters.Add(static p => p.ProgressDate, GanttProgressDate.Today).Add(static p => p.TimeProvider, new FixedTime(At(Nov(2), 9))));
        Assert.DoesNotContain(Paths(view, "g"), static x => x.ClassList.Contains("mussel-gantt-is-late"));
    }

    [Fact]
    public void BarsOfTheSameLookShareOnePathAndTheOverlappingOnesBecomeOne()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(4), "g"),
                Task("b", Nov(3), Nov(6), "g"),
                Task("e", Nov(4), Nov(5), "g"),
                Task("c", Nov(9), Nov(10), "g"),
                Task("d", Nov(11), Nov(12), "g")
            ]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        Assert.Equal([Bar(view, 2, 6), Bar(view, 9, 10), Bar(view, 11, 12)], Bars(view, "g"));
        Assert.Single(Paths(view, "g"));

        view.Render(static parameters => parameters.Add(static p => p.HideNonWorkingDays, true));

        Assert.Equal([Bar(view, 2, 6), Bar(view, 9, 10), Bar(view, 11, 12)], Bars(view, "g"));
        Assert.Equal(view.Instance.Axis.XEnd(Nov(6)), view.Instance.Axis.X(Nov(9)));
    }

    [Fact]
    public void ManyTasksNarrowerThanAPixelBecomeFewBars()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), .. Enumerable.Range(0, 2000).Select(static i => new GanttTask { Id = $"t{i}", Name = $"t{i}", ParentId = "g", Mode = GanttTaskMode.Manual, Start = At(Nov(2 + (i % 5)), 8).AddMinutes(i % 500), Finish = At(Nov(2 + (i % 5)), 8).AddMinutes((i % 500) + 20) })]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]).Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 24));

        Assert.InRange(Bars(view, "g").Length, 1, 5);
        Assert.Single(Paths(view, "g"));
    }

    [Fact]
    public void ARowOutsideTheShownDaysDrawsOnlyTheBarsInside()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", new DateOnly(2028, 5, 1), new DateOnly(2028, 5, 3), "g")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        Assert.Equal([Bar(view, 2, 3)], Bars(view, "g"));
    }

    [Fact]
    public async Task TheExportDrawsTheBarsOverTheClosedGroups()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Nested(), static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        Assert.Equal(2, view.FindAll(".mussel-gantt-export svg .mussel-gantt-task[data-id='g'] path.mussel-gantt-rollup").Count);

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private sealed class FixedTime(DateTime now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(now, TimeSpan.Zero);
    }

    private static Gantt Nested() => Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("h", Nov(2), Nov(2), "g"),
            Task("a", Nov(2), Nov(4), "h"),
            Task("b", Nov(5), Nov(6), "h"),
            Task("c", Nov(11), Nov(13), "g"),
            Milestone("m", Nov(16), "g"),
            Task("z", Nov(2), Nov(20))
        ]);

    private static (double Left, double Right) Bar(IRenderedComponent<MusselGanttView> view, int first, int last) => (view.Instance.Axis.X(Nov(first)) + 1, view.Instance.Axis.XEnd(Nov(last)) - 1);

    private static string?[] RowsOf(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-bars .mussel-gantt-task:has(.mussel-gantt-rollup)").Select(static x => x.GetAttribute("data-id"))];

    private static IReadOnlyList<AngleSharp.Dom.IElement> Paths(IRenderedComponent<MusselGanttView> view, string id) =>
        view.FindAll($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] .mussel-gantt-rollup");

    private static (double Left, double Right)[] Bars(IRenderedComponent<MusselGanttView> view, string id) =>
        [.. Paths(view, id).Select(static x => x.GetAttribute("d")!).Where(static x => x.Contains('H', StringComparison.Ordinal)).SelectMany(static x => x.Split('M', StringSplitOptions.RemoveEmptyEntries)).Select(static x => (Number(x.Split(' ')[0]), Number(x.Split('H', 'V')[1])))];

    private static IEnumerable<string> Kinds(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}']").Children
            .Select(static x => x.GetAttribute("class") switch
            {
                "mussel-gantt-rest" => "rest",
                "mussel-gantt-done" => "done",
                "mussel-gantt-rollup-edge" => "edge",
                { } name when name.StartsWith("mussel-gantt-rollup ", StringComparison.Ordinal) => x.GetAttribute("d")!.Contains('H', StringComparison.Ordinal) ? "bars" : "marks",
                { } name when name.Contains("label", StringComparison.Ordinal) => "label",
                { } name => name,
                _ => x.LocalName
            });

    private static double Number(string text) => Double.Parse(text, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>> configure, bool shown = true) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.ShowRollup, shown).Add(static p => p.Gantt, gantt).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)).Add(static p => p.TimeRange, new GanttTimeRange(S(Nov(1)), S(Nov(30))));
            configure(parameters);
        });
}
