namespace MusselGantt;

using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ViewTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public ViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void HeadersFollowTheColumnsAndTheLanguage()
    {
        var view = RenderView(Sample());

        Assert.Equal(["#", "Task Name", "Duration", "Start", "Finish", "Predecessors", "Resource Names", "% Complete"], view.FindAll(".mussel-gantt-colhead-text").Select(static x => x.TextContent));
    }

    [Fact]
    public void HeadersUseTheUserInterfaceLanguage()
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
        try
        {
            var view = RenderView(Sample());

            Assert.Equal("タスク名", view.FindAll(".mussel-gantt-colhead-text")[1].TextContent);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void HiddenColumnsAreLeftOutButTheNumberColumnStays()
    {
        var view = RenderView(Sample(), parameters => parameters.Add(static p => p.Columns,
        [
            new GanttColumn { Kind = GanttColumnKind.Number, Visible = false },
            new GanttColumn { Kind = GanttColumnKind.Name, Visible = false },
            new GanttColumn { Kind = GanttColumnKind.Start }
        ]));

        Assert.Equal(["Number", "Start"], view.FindAll(".mussel-gantt-colhead").Select(static x => x.GetAttribute("data-col")));
    }

    [Fact]
    public void FrozenColumnsAreCountedFromTheListIncludingHiddenOnes()
    {
        var view = RenderView(Sample(), parameters => parameters
            .Add(static p => p.Columns,
            [
                new GanttColumn { Kind = GanttColumnKind.Number },
                new GanttColumn { Kind = GanttColumnKind.Name, Visible = false },
                new GanttColumn { Kind = GanttColumnKind.Duration },
                new GanttColumn { Kind = GanttColumnKind.Start }
            ])
            .Add(static p => p.FrozenColumns, 2));

        var header = view.Find(".mussel-gantt-header");
        Assert.Equal(["Number"], header.QuerySelectorAll(".mussel-gantt-frozen .mussel-gantt-colhead").Select(static x => x.GetAttribute("data-col")));
        Assert.Equal(["Duration", "Start"], header.QuerySelectorAll(".mussel-gantt-flow .mussel-gantt-colhead").Select(static x => x.GetAttribute("data-col")));
    }

    [Fact]
    public void CellsShowTheValuesInTheGivenCulture()
    {
        var view = RenderView(Sample());

        var row = view.Find(".mussel-gantt-row[data-id='a']");
        Assert.Equal(["2", "a", "5d", "Mon 11/2/2026", "Fri 11/6/2026", string.Empty, string.Empty, "40%"], row.QuerySelectorAll(".mussel-gantt-cell").Select(static x => x.TextContent));
        Assert.Equal("2", view.Find(".mussel-gantt-row[data-id='b'] .mussel-gantt-cell[data-col='Predecessors']").TextContent);
        Assert.Equal("true", view.Find(".mussel-gantt-row[data-id='g']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void OnlyRowsInTheWindowAreRendered()
    {
        var view = RenderView(Many(200));

        Assert.InRange(view.FindAll(".mussel-gantt-table .mussel-gantt-row").Count, 30, 50);
        view.InvokeAsync(() => view.Instance.OnWindow(view.Instance.Axis.Origin.DayNumber, 100, 120, 0, 10));

        var rows = view.FindAll(".mussel-gantt-table .mussel-gantt-row");
        Assert.Equal(32, rows.Count);
        Assert.Equal("t96", rows[0].GetAttribute("data-id"));
        Assert.Equal(("98", "top:2688px"), (rows[0].GetAttribute("aria-rowindex"), rows[0].ParentElement!.GetAttribute("style")));
        Assert.Equal(("96", "translate(0,2688)"), (view.Find(".mussel-gantt-bars > g").GetAttribute("data-block"), view.Find(".mussel-gantt-bars > g").GetAttribute("transform")));
        Assert.Equal(("96", "127"), (view.Find(".mussel-gantt").GetAttribute("data-first"), view.Find(".mussel-gantt").GetAttribute("data-last")));
    }

    [Fact]
    public async Task CollapsedGroupsHideTheirDescendantsAndTogglingIsReported()
    {
        IReadOnlyCollection<string>? reported = null;
        var view = RenderView(Sample(), parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(p => p.CollapsedIdsChanged, x => reported = x));

        Assert.Equal(["g", "c"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id")));
        Assert.Equal("false", view.Find(".mussel-gantt-row[data-id='g']").GetAttribute("aria-expanded"));

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        Assert.Empty(reported!);
        Assert.Equal(5, view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Count);
    }

    [Fact]
    public void TheTotalRowAndTheEmptyRowFollowTheParameters()
    {
        var editable = RenderView(Sample(), parameters => parameters.Add(static p => p.ShowTotalRow, true));
        var rows = editable.FindAll(".mussel-gantt-table .mussel-gantt-row");
        Assert.Contains("mussel-gantt-total", rows[0].ClassName, StringComparison.Ordinal);
        Assert.Equal("Project", rows[0].QuerySelector(".mussel-gantt-text")!.TextContent);
        Assert.Equal("0", rows[0].QuerySelector(".mussel-gantt-number")!.TextContent);
        Assert.Contains("mussel-gantt-new", rows[^1].ClassName, StringComparison.Ordinal);

        var readOnly = RenderView(Sample(), parameters => parameters.Add(static p => p.ReadOnly, true));
        Assert.Empty(readOnly.FindAll(".mussel-gantt-new"));
    }

    [Theory]
    [InlineData(24, "Nov 2026", "2")]
    [InlineData(12, "Nov 2026", "W45 11/2")]
    [InlineData(3, "2026", "Nov")]
    [InlineData(1, "2026", "Q4")]
    public void HeaderUnitsFollowTheDayWidth(double width, string upper, string lower)
    {
        var view = RenderView(Sample(), parameters => parameters.Add(static p => p.DayWidth, width).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Contains(upper, view.FindAll(".mussel-gantt-upper text").Select(static x => x.TextContent));
        Assert.Contains(lower, view.FindAll(".mussel-gantt-lower text").Select(static x => x.QuerySelector("tspan")?.TextContent ?? x.TextContent));
    }

    [Fact]
    public void NarrowWeeksShowOnlyTheirFirstDay()
    {
        var view = RenderView(Sample(), parameters => parameters.Add(static p => p.DayWidth, 6).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Contains("11/2", view.FindAll(".mussel-gantt-lower text").Select(static x => x.TextContent));
    }

    [Fact]
    public void BarsTakeTheShapeOfTheTask()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(6), "g"),
                Task("one", Nov(9), Nov(9), "g"),
                new GanttTask { Id = "m", Name = "m", Kind = GanttTaskKind.Milestone, Start = F(Nov(10)), Finish = F(Nov(10)), ParentId = "g", Progress = 100 },
                Task("hand", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }
            ],
            [Link("a", "hand")]);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Equal("120", view.Find(".mussel-gantt-task[data-id='a'] rect.mussel-gantt-rest").GetAttribute("width"));
        Assert.NotNull(view.Find(".mussel-gantt-task[data-id='one'] circle.mussel-gantt-rest"));
        Assert.Contains("mussel-gantt-filled", view.Find(".mussel-gantt-task[data-id='m']").ClassName, StringComparison.Ordinal);
        Assert.NotNull(view.Find(".mussel-gantt-task[data-id='m'] .mussel-gantt-diamond"));
        Assert.NotNull(view.Find(".mussel-gantt-task[data-id='g'] .mussel-gantt-frame"));
        var hand = view.Find(".mussel-gantt-task[data-id='hand']");
        Assert.Contains("mussel-gantt-manual", hand.ClassName, StringComparison.Ordinal);
        Assert.Contains("mussel-gantt-bad", hand.ClassName, StringComparison.Ordinal);
        Assert.Contains("mussel-gantt-issue", view.Find(".mussel-gantt-row[data-id='hand'] .mussel-gantt-cell[data-col='Start']").ClassName, StringComparison.Ordinal);

        var bars = RenderView(gantt, parameters => parameters.Add(static p => p.SingleDayBars, true).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));
        Assert.Equal("24", bars.Find(".mussel-gantt-task[data-id='one'] rect.mussel-gantt-rest").GetAttribute("width"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheScriptKnowsWhetherOneDayTasksAreBars(bool bars)
    {
        RenderView(Sample(), parameters => parameters.Add(static p => p.SingleDayBars, bars));

        var state = ((JsonElement)module.Invocations["attach"][0].Arguments[3]!).GetProperty("state");
        Assert.Equal(bars, state.GetProperty("singleDayBars").GetBoolean());
    }

    [Fact]
    public void LabelsAndTooltipsDescribeTheTask()
    {
        var gantt = Sample();
        gantt.Add(new GanttResource { Id = "r", Name = "Aoki" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        var bar = view.Find(".mussel-gantt-task[data-id='a']");
        Assert.Equal("40% Aoki", bar.QuerySelector(".mussel-gantt-label")!.TextContent);
        Assert.Equal("a\nMon 11/2/2026 – Fri 11/6/2026\nDuration: 5d\n% Complete: 40%\nResource Names: Aoki", bar.QuerySelector("title")!.TextContent);

        var custom = RenderView(gantt, parameters => parameters
            .Add(static p => p.TooltipText, static task => $"<{task.Name}>")
            .Add(static p => p.BarLabels, GanttBarLabels.Name)
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));
        Assert.Equal("<a>", custom.Find(".mussel-gantt-task[data-id='a'] title").TextContent);
        Assert.Equal("a", custom.Find(".mussel-gantt-task[data-id='a'] .mussel-gantt-label").TextContent);
    }

    [Fact]
    public void LinesFollowTheRouteRulesAndShowViolations()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(3)), Task("b", Nov(5), Nov(6)), Task("c", Nov(2), Nov(2)) with { Mode = GanttTaskMode.Manual }],
            [Link("a", "b"), Link("b", "c")]);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));
        var origin = view.Instance.Axis.Origin;
        var x = new TimeAxis(origin, 1000, 24);

        var forward = view.Find("path.mussel-gantt-link[data-from='a']");
        Assert.Equal($"M{Svg.Number(x.XEnd(Nov(3)))} 14H{Svg.Number(x.XEnd(Nov(3)) + 12)}V42H{Svg.Number(x.X(Nov(5)))}", forward.GetAttribute("d"));
        var back = view.Find("path.mussel-gantt-link[data-from='b']");
        Assert.Contains("mussel-gantt-link-bad", back.ClassName, StringComparison.Ordinal);
        Assert.Equal(5, back.GetAttribute("d")!.Count(static c => c is 'H' or 'V'));
        Assert.Contains("mussel-gantt-arrow-bad", back.GetAttribute("marker-end"), StringComparison.Ordinal);
    }

    [Fact]
    public void LinesOfHiddenTasksMoveToTheVisibleGroup()
    {
        var view = RenderView(Sample(), parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Empty(view.FindAll("path.mussel-gantt-link"));

        var gantt = Sample();
        gantt.Connect(Link("m", "c"));
        var moved = RenderView(gantt, parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));
        var path = moved.Find("path.mussel-gantt-link[data-from='m']").GetAttribute("d");
        Assert.Contains(" 14H", path, StringComparison.Ordinal);
        Assert.EndsWith("V42H" + Svg.Number(moved.Instance.Axis.X(Nov(11))), path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ViewStateChangesAreReported()
    {
        var widths = new List<double>();
        var days = new List<double>();
        IReadOnlyList<GanttColumn>? columns = null;
        GanttScrollPosition? position = null;
        var view = RenderView(Sample(), parameters => parameters
            .Add(p => p.TableWidthChanged, widths.Add)
            .Add(p => p.DayWidthChanged, days.Add)
            .Add(p => p.ColumnsChanged, x => columns = x)
            .Add(p => p.ScrollPositionChanged, x => position = x));
        var origin = view.Instance.Axis.Origin.DayNumber;

        await view.InvokeAsync(() => view.Instance.OnTableWidthAsync(400));
        await view.InvokeAsync(() => view.Instance.OnColumnWidthAsync("Name", 300));
        var applied = await view.InvokeAsync(() => view.Instance.OnZoomAsync(origin, 100, 0, 10));
        await view.InvokeAsync(() => view.Instance.OnScrolledAsync(origin, 5.5, 56));

        Assert.Equal([400d], widths);
        Assert.Equal(300, columns!.Single(static x => x.Kind == GanttColumnKind.Name).Width);
        Assert.Equal([64d], days);
        Assert.Equal(64, applied);
        Assert.Equal(new GanttScrollPosition(DateOnly.FromDayNumber(origin + 5).ToDateTime(TimeOnly.MinValue), 56), position);
        Assert.Contains("--mussel-gantt-table-width:400px", view.Find(".mussel-gantt").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal("64", view.Find(".mussel-gantt").GetAttribute("data-day-width"));
    }

    [Fact]
    public async Task APlaceReportedBeforeIsShownAgainAfterAnotherWasAsked()
    {
        var view = RenderView(Sample());
        var origin = view.Instance.Axis.Origin;
        await view.InvokeAsync(() => view.Instance.OnScrolledAsync(origin.DayNumber, 40, 56));
        var reported = new GanttScrollPosition(origin.AddDays(40).ToDateTime(TimeOnly.MinValue), 56);

        view.Render(parameters => parameters.Add(static p => p.ScrollPosition, reported));
        var before = view.Find(".mussel-gantt").GetAttribute("data-scroll");
        view.Render(parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(reported.Date.AddDays(60), 0)));
        view.Render(parameters => parameters.Add(static p => p.ScrollPosition, reported));

        Assert.StartsWith("1 ", before, StringComparison.Ordinal);
        Assert.Equal($"3 {TimePlace.Days(reported.Date)} 56", view.Find(".mussel-gantt").GetAttribute("data-scroll"));
    }

    [Fact]
    public async Task AddingRemovingAndIndentingARowKeepTheContentsOfTheOthers()
    {
        var gantt = Create(
            Enumerable.Range(0, 60).Select(static i => Task($"t{i}", Nov(2 + (i % 5)), Nov(12))),
            Enumerable.Range(0, 59).Where(static i => i % 3 == 0).Select(static i => Link($"t{i}", $"t{i + 1}", GanttDependencyType.FinishToFinish)));
        var view = RenderView(gantt);
        await CheckAsync(() => gantt.Add(Task("new", Nov(2), Nov(3)), beforeId: "t5"), "new");
        await CheckAsync(() => gantt.Delete(["new"]));
        await CheckAsync(() => gantt.Move("t9", "t8"), "t8", "t9");

        async Task CheckAsync(Action write, params string[] changed)
        {
            var cells = Cells();
            var bars = Bars();
            var counts = bars.ToDictionary(static x => x.Key, static x => x.Value.RenderCount, StringComparer.Ordinal);

            await view.InvokeAsync(write).ConfigureAwait(true);

            string[] kept = [.. counts.Keys.Intersect(Bars().Keys, StringComparer.Ordinal).Except(changed, StringComparer.Ordinal)];
            var (cellsAfter, barsAfter) = (Cells(), Bars());
            Assert.InRange(kept.Length, 40, 60);
            Assert.All(kept, x => Assert.Same(cells[x].Instance, cellsAfter[x].Instance));
            Assert.All(kept, x => Assert.Same(bars[x].Instance, barsAfter[x].Instance));
            Assert.All(kept.Where(static x => Int32.Parse(x[1..], CultureInfo.InvariantCulture) >= RowBlocks.Size), x => Assert.Equal(counts[x], barsAfter[x].RenderCount));
        }

        Dictionary<string, IRenderedComponent<GanttTableCells>> Cells() =>
            view.FindComponents<GanttTableCells>().Where(static x => x.Instance.Data.Task is not null).ToDictionary(static x => x.Instance.Data.Task!.Id, StringComparer.Ordinal);

        Dictionary<string, IRenderedComponent<GanttBarRow>> Bars() =>
            view.FindComponents<GanttBarRow>().ToDictionary(static x => x.Instance.Items.Data.Id, StringComparer.Ordinal);
    }

    [Fact]
    public void OnlyChangedRowsRenderAgain()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var rows = view.FindComponents<GanttTableCells>().ToDictionary(static x => x.Instance.Data.Task?.Id ?? string.Empty, static x => x);
        var bars = view.FindComponents<GanttBarRow>().ToDictionary(static x => x.Instance.Items.Data.Id, static x => x);
        var before = rows.ToDictionary(static x => x.Key, static x => x.Value.RenderCount);
        var barsBefore = bars.ToDictionary(static x => x.Key, static x => x.Value.RenderCount);

        view.InvokeAsync(() => gantt.Replace(gantt.Find("c")! with { Name = "renamed" }));

        Assert.Equal(before["c"] + 1, rows["c"].RenderCount);
        Assert.All(rows.Where(static x => x.Key is not ("c" or "")), x => Assert.Equal(before[x.Key], x.Value.RenderCount));
        Assert.All(bars.Where(static x => x.Key != "c"), x => Assert.Equal(barsBefore[x.Key], x.Value.RenderCount));
    }

    [Fact]
    public void TheScriptStartsAtTheProjectStart()
    {
        var view = RenderView(Sample());

        var options = (JsonElement)module.Invocations["attach"][0].Arguments[2]!;
        Assert.Equal($"1 {Nov(2).AddDays(-2).DayNumber} 0", view.Find(".mussel-gantt").GetAttribute("data-scroll"));
        Assert.Equal([20d, 6d, 1.5d], options.GetProperty("bandLimits").EnumerateArray().Select(static x => x.GetDouble()));
    }

    [Theory]
    [InlineData(GanttViewMode.Tasks)]
    [InlineData(GanttViewMode.Resources)]
    public void TasksOnTheLastDayOfTheCalendarAreDrawn(GanttViewMode mode)
    {
        var last = DateOnly.MaxValue;
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r", Name = "r" });
        gantt.Add(Task("open", Nov(2), last) with { Assignments = [new GanttAssignment("r")] });
        gantt.Add(Task("late", last, last) with { Assignments = [new GanttAssignment("r")] });
        gantt.Add(Milestone("end", last) with { Assignments = [new GanttAssignment("r")] });

        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ViewMode, mode).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(last, 0), 0)));

        Assert.Equal(["open", "late", "end"], view.FindAll(".mussel-gantt-bars .mussel-gantt-task[data-id]").Select(static x => x.GetAttribute("data-id")));
    }

    [Fact]
    public void AnotherGanttStartsAtItsProjectStart()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(20), 0), 56)));

        view.Render(static parameters => parameters.Add(static p => p.Gantt, Sample()));

        Assert.Equal($"2 {Nov(2).AddDays(-2).DayNumber} 0", view.Find(".mussel-gantt").GetAttribute("data-scroll"));
    }

    [Fact]
    public void TheScriptStartsWithTheStateTheTextsAndTheCommandsAndTheyAreNotSentAgain()
    {
        var controller = module.SetupModule("attach", static _ => true);
        RenderView(Sample());

        var initial = (JsonElement)module.Invocations["attach"][0].Arguments[3]!;
        Assert.False(initial.GetProperty("state").GetProperty("readOnly").GetBoolean());
        Assert.Equal("Cell input", initial.GetProperty("texts").GetProperty("cellInputLabel").GetString());
        Assert.Contains(initial.GetProperty("commands").EnumerateArray(), static x => x.GetProperty("name").GetString() == GanttCommands.Undo);
        Assert.Equal(JsonValueKind.Object, initial.GetProperty("calendar").ValueKind);
        Assert.Equal(JsonValueKind.Array, initial.GetProperty("resources").ValueKind);
        Assert.Equal(JsonValueKind.Array, initial.GetProperty("calendarNames").ValueKind);
        Assert.All(["setState", "setCalendar", "setResources", "setCalendarNames", "setTexts", "setCommands", "changeCommands"], x => Assert.Empty(controller.Invocations[x]));
    }

    [Fact]
    public async Task ThePageAndTheScriptAgreeOnTheCalendar()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var view = RenderView(gantt);
        var start = ((JsonElement)module.Invocations["attach"][0].Arguments[3]!).GetProperty("calendarStamp").GetInt32();
        Assert.Equal(start, Shown());

        view.Render(static parameters => parameters.Add(static p => p.ShowToday, false));
        Assert.Equal(start, Shown());

        var other = gantt.Snapshot.Calendar with { WeekDays = [new() { Day = DayOfWeek.Sunday }] };
        await view.InvokeAsync(() => gantt.SetCalendar(other));
        Assert.Equal(start + 1, Shown());
        Assert.Equal([start + 1], Sent());

        controller.SetupVoid("setState", static _ => true);
        view.Render(parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.ReadOnly, true));
        view.Render(parameters => parameters.Add(static p => p.Gantt, gantt));
        Assert.Equal(start + 3, Shown());
        Assert.Equal(start + 3, Sent()[^1]);

        int Shown() => Int32.Parse(view.Find(".mussel-gantt").GetAttribute("data-calendar-stamp")!, CultureInfo.InvariantCulture);

        int[] Sent() => [.. controller.Invocations["setCalendar"].Select(static x => (int)x.Arguments[1]!)];
    }

    [Theory]
    [InlineData("setState")]
    [InlineData("setCalendar")]
    [InlineData("setTaskCalendars")]
    [InlineData("setResources")]
    [InlineData("setCalendarNames")]
    [InlineData("setTexts")]
    public async Task DisposingTheViewWhileItSendsSendsNothingMore(string held)
    {
        var instance = new LateModule { Hold = held };
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var view = RenderView(Sample());
        await view.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await view.WaitForAssertionAsync(() => Assert.Contains("attach", runtime.Module.Calls));

        var next = Create([]);
        next.SetCalendars([new GanttCalendar { Id = "week", WeekDays = [] }, new GanttCalendar { Id = "short", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }], "week");
        next.Add(new GanttResource { Id = "k", Name = "Kim" });
        next.Add(Task("a", Nov(9), Nov(9)) with { CalendarId = "short" });
        view.Render(parameters => parameters.Add(static p => p.Gantt, next).Add(static p => p.Culture, CultureInfo.GetCultureInfo("ja-JP")).Add(static p => p.ReadOnly, true));
        Assert.Equal(held, instance.Calls[^1]);

        await view.InvokeAsync(() => view.Instance.DisposeAsync().AsTask());
        await view.InvokeAsync(instance.Resume.SetResult);

        Assert.Equal("dispose", instance.Calls[^1]);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public void TheLegendListsTheColorSources()
    {
        var gantt = Create([Task("x", Nov(2), Nov(2)), Task("x1", Nov(2), Nov(3), "x"), Task("y", Nov(2), Nov(2)) with { Color = "#123456" }, Task("y1", Nov(2), Nov(3), "y")]);
        var view = RenderView(gantt);

        var legend = view.Instance.GetLegend();
        Assert.Equal(["x", "y"], legend.Select(static x => x.Id));
        Assert.Equal(["x", "y"], legend.Select(static x => x.Name));
        Assert.Equal(["var(--mussel-gantt-palette-1)", "#123456"], legend.Select(static x => x.Color));
    }

    [Fact]
    public void TheLegendGivesThePaletteColorsSoTheyWorkOutsideTheView()
    {
        var gantt = Create([Task("x", Nov(2), Nov(2)), Task("x1", Nov(2), Nov(3), "x"), Task("y", Nov(2), Nov(2)), Task("y1", Nov(2), Nov(3), "y"), Task("z", Nov(2), Nov(2)), Task("z1", Nov(2), Nov(3), "z")]);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Palette, ["#ff0000", "not a color", "#00ff00"]));

        Assert.Equal(["#ff0000", "var(--mussel-gantt-palette-2)", "#00ff00"], view.Instance.GetLegend().Select(static x => x.Color));
    }

    [Fact]
    public void ColorsArePassedAsVariables()
    {
        var gantt = Create([Task("x", Nov(2), Nov(2)), Task("x1", Nov(2), Nov(3), "x")]);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Palette, ["#ff0000", "not a color"]));

        Assert.Contains("--mussel-gantt-palette-1:#ff0000;", view.Find(".mussel-gantt").GetAttribute("style"), StringComparison.Ordinal);
        Assert.DoesNotContain("not a color", view.Find(".mussel-gantt").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Contains("--mussel-gantt-c:var(--mussel-gantt-palette-1)", view.Find(".mussel-gantt-row[data-id='x1']").GetAttribute("style"), StringComparison.Ordinal);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
