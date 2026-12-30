namespace MusselGantt;

using AngleSharp.Dom;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class HiddenDaysTests : BunitContext
{
    private static readonly GanttTimeRange TwoWeeks = new(S(Nov(1)), F(Nov(15)));

    public HiddenDaysTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void TheDaysOffLeaveTheScaleAndTheirShade()
    {
        var gantt = Create([Task("a", Nov(5), Nov(10))]);
        var view = RenderView(gantt);

        Assert.Equal(["2", "3", "4", "5", "6", "9", "10", "11", "12", "13"], Days(view));
        Assert.Empty(view.FindAll(".mussel-gantt-off-days"));
        Assert.Equal("240", view.Find("svg.mussel-gantt-scale").GetAttribute("width"));
        Assert.Equal(("10", "0", "9"), (Data(view, "days"), Data(view, "first-day"), Data(view, "last-day")));
        Assert.Equal((72, 96), Bar(view, "a"));

        Show(view, false);

        Assert.Equal(15, Days(view).Length);
        Assert.NotEmpty(view.FindAll(".mussel-gantt-off-days"));
        Assert.Equal((96, 144), Bar(view, "a"));
    }

    [Fact]
    public void TheExceptionsOfTheCalendarDecideWhatIsHidden()
    {
        var gantt = Create([Task("a", Nov(2), Nov(2))]);
        var view = RenderView(gantt);

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(7), Kind = GanttDayKind.Working }, new GanttCalendarDay { Date = Nov(10), Kind = GanttDayKind.NonWorking, Name = "holiday" }] });

        view.WaitForAssertion(() => Assert.Equal(["2", "3", "4", "5", "6", "7", "9", "11", "12", "13"], Days(view)));
    }

    [Fact]
    public void WhatIsOnADayOffStandsAtItsBoundary()
    {
        var gantt = Create(
        [
            Task("off", Nov(7), Nov(8)) with { Mode = GanttTaskMode.Manual },
            Task("one", Nov(7), Nov(7)) with { Mode = GanttTaskMode.Manual },
            Milestone("mark", Nov(8)) with { Mode = GanttTaskMode.Manual },
            Task("due", Nov(2), Nov(3)) with { Deadline = F(Nov(7)) }
        ]);
        gantt.SetStatusDate(F(Nov(8)));
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.TimeProvider, new FixedTime(At(Nov(7), 12)))
            .Add(static p => p.Markers, [new GanttMarker { Start = S(Nov(7)) }, new GanttMarker { Start = S(Nov(7)), Finish = F(Nov(8)) }]));

        Assert.Equal((119, 2), Bar(view, "off"));
        Assert.Equal((119, 2), Bar(view, "one"));
        var mark = view.Instance.Place.Point(gantt.Find("mark")!);
        Assert.Equal(120, mark);
        Assert.Equal("120", view.Find(".mussel-gantt-today").GetAttribute("x1"));
        Assert.Equal("120", view.Find(".mussel-gantt-status").GetAttribute("x1"));
        Assert.Equal("120", view.Find(".mussel-gantt-marker-line").GetAttribute("x1"));
        Assert.Equal(("119", "2"), (view.Find(".mussel-gantt-period").GetAttribute("x"), view.Find(".mussel-gantt-period").GetAttribute("width")));
        Assert.Equal(120, view.Instance.Place.End(F(Nov(7))));
    }

    [Fact]
    public void AnItemOnADayOffAtTheEndOfTheTimelineStaysInIt()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3))]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TimeProvider, new FixedTime(At(Nov(15), 12))));
        Assert.Equal("240", view.Find(".mussel-gantt-today").GetAttribute("x1"));

        view.Render(static parameters => parameters.Add(static p => p.TimeRange, new GanttTimeRange(S(Nov(7)), F(Nov(9)))).Add(static p => p.TimeProvider, new FixedTime(At(Nov(7), 12))));
        Assert.Equal("0", view.Find(".mussel-gantt-today").GetAttribute("x1"));
        Assert.Equal(["9"], Days(view));
    }

    [Fact]
    public void ATimelineOfDaysOffOnlyHasOneEmptyDay()
    {
        var view = RenderView(Create([Task("a", Nov(2), Nov(3))]), range: new GanttTimeRange(S(Nov(7)), F(Nov(8))));

        Assert.Empty(Days(view));
        Assert.Equal(("1", "0", "0"), (Data(view, "days"), Data(view, "first-day"), Data(view, "last-day")));
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(1, 3, 3)]
    [InlineData(4, 6, 8)]
    [InlineData(5, 7, 9)]
    [InlineData(9, 13, 15)]
    public void AShownDayCoversTheHiddenDaysBesideIt(int day, int first, int last)
    {
        var axis = new TimeAxis(Nov(1), 15, 24, WorkCalendar.For(new GanttCalendar()));

        Assert.Equal((Nov(first), Nov(last)), (axis.FirstDateAt(day), axis.LastDateAt(day)));
        Assert.Equal(day * 24, axis.X(axis.FirstDateAt(day)));
        Assert.Equal((day + 1) * 24, axis.XEnd(axis.LastDateAt(day)));
    }

    [Fact]
    public void AnItemWithoutWidthKeepsItsPlaceWhileEveryDayIsShown()
    {
        var place = new TimePlace(new TimeAxis(Nov(1), 15, 240), true);

        Assert.Equal((340, 340), place.Span(At(Nov(2), 10), At(Nov(2), 10)));
    }

    [Fact]
    public async Task TheExportLeavesOutTheDaysOffAndEndsAtTheLastShownDay()
    {
        var module = JSInterop.SetupModule(MusselGanttView.ModulePath);
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = Create([Task("a", Nov(6), Nov(13))]);
        gantt.SetStatusDate(F(Nov(13)));
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.GridLines, GanttGridLines.Both));

        await view.InvokeAsync(() => { _ = view.Instance.ExportSvgAsync(); });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(["5", "6", "9", "10", "11", "12", "13"], svg.QuerySelectorAll(".mussel-gantt-day > tspan:not(.mussel-gantt-weekday)").Select(static x => x.TextContent));
        Assert.StartsWith("72 0 168 ", svg.QuerySelector("svg.mussel-gantt-chart")!.GetAttribute("viewBox"), StringComparison.Ordinal);
        Assert.Empty(svg.QuerySelectorAll(".mussel-gantt-off-days"));
        await view.InvokeAsync(() => export.SetResult("""{"empty":true,"tooLarge":false}"""));
    }

    [Fact]
    public async Task TheExportOfALongLabelEndsAtTheLastShownDay()
    {
        var module = JSInterop.SetupModule(MusselGanttView.ModulePath);
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = Create([Task("a", Nov(12), Nov(13)) with { Name = new string('x', 80) }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.BarLabels, GanttBarLabels.Name));

        await view.InvokeAsync(() => { _ = view.Instance.ExportSvgAsync(); });

        var box = view.Find(".mussel-gantt-export svg.mussel-gantt-chart").GetAttribute("viewBox")!.Split(' ');
        Assert.Equal(240, Int32.Parse(box[0], CultureInfo.InvariantCulture) + Int32.Parse(box[2], CultureInfo.InvariantCulture));
        await view.InvokeAsync(() => export.SetResult("""{"empty":true,"tooLarge":false}"""));
    }

    [Fact]
    public void TheLoadOnAHiddenDayIsNotDrawn()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([new GanttCalendar { Id = "project" }, new GanttCalendar { Id = "all", WeekDays = [Working(DayOfWeek.Saturday), Working(DayOfWeek.Sunday)] }], "project");
        gantt.Add(new GanttResource { Id = "r", Name = "r", CalendarId = "all" });
        gantt.Add(new GanttTask { Id = "a", Name = "a", Start = S(Nov(6)), Finish = F(Nov(9)), CalendarId = "all", Assignments = [new GanttAssignment("r")] });
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        Assert.Equal(["96", "120"], view.FindAll(".mussel-gantt-load").Select(static x => x.GetAttribute("x")));

        Show(view, false);
        Assert.Equal(4, view.FindAll(".mussel-gantt-load").Count);
    }

    [Fact]
    public void TheLinesAndTheArrowsFollowWhenTheHiddenDaysChange()
    {
        var gantt = Create([Task("a", Nov(2), Nov(2)), Task("b", Nov(12), Nov(12))], [new GanttDependency { PredecessorId = "a", SuccessorId = "b" }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.GridLines, GanttGridLines.Both));
        var (lines, link) = (view.Find("path.mussel-gantt-grid-lower").GetAttribute("d"), view.Find("path.mussel-gantt-link").GetAttribute("d"));

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(5), Kind = GanttDayKind.NonWorking }] });
        view.WaitForAssertion(() => Assert.DoesNotContain("5", Days(view)));
        Assert.NotEqual(lines, view.Find("path.mussel-gantt-grid-lower").GetAttribute("d"));
        Assert.NotEqual(link, view.Find("path.mussel-gantt-link").GetAttribute("d"));

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(5), Kind = GanttDayKind.NonWorking }, new GanttCalendarDay { Date = Nov(7), Kind = GanttDayKind.Working }] });

        view.WaitForAssertion(() => Assert.Contains("7", Days(view)));
        Assert.Equal(lines, view.Find("path.mussel-gantt-grid-lower").GetAttribute("d"));
        Assert.Equal(link, view.Find("path.mussel-gantt-link").GetAttribute("d"));
    }

    [Theory]
    [InlineData(24, GanttPrecision.Day)]
    [InlineData(6, GanttPrecision.Day)]
    [InlineData(2.5, GanttPrecision.Day)]
    [InlineData(1, GanttPrecision.Day)]
    [InlineData(700, GanttPrecision.Hour)]
    [InlineData(2400, GanttPrecision.Hour)]
    public void EveryLineOfTheScaleHasItsOwnPlace(double width, GanttPrecision precision)
    {
        var range = precision == GanttPrecision.Hour ? new GanttTimeRange(S(Nov(6)), F(Nov(9))) : new GanttTimeRange(S(Nov(1)), F(Nov(30)));
        var view = RenderView(Create([Task("a", Nov(6), Nov(9))]), parameters => parameters.Add(static p => p.DayWidth, width).Add(static p => p.Precision, precision).Add(static p => p.GridLines, GanttGridLines.Both), range);

        var axis = view.Instance.Axis;
        var band = TimeScale.Band(axis.DayWidth, 12, precision == GanttPrecision.Hour, axis.WeekDays);
        foreach (var (selector, unit) in new[] { ("path.mussel-gantt-grid-lower", TimeScale.Lower(band)), ("path.mussel-gantt-grid-upper", TimeScale.Upper(band)) })
        {
            var lines = Lines(view.Find(selector));
            Assert.Equal(lines.Length, lines.Distinct().Count());
            if (unit == TimeUnit.Hour)
            {
                Assert.Equal(48, lines.Length);
            }
        }
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(19.9, 1)]
    [InlineData(8.4, 1)]
    [InlineData(8.3, 2)]
    [InlineData(2.1, 2)]
    [InlineData(2.05, 3)]
    public void AShortWeekNeedsWiderDaysToShowTheSameScale(double width, int band)
    {
        Assert.Equal(band, TimeScale.Band(width, 12, false, 5));
        Assert.Equal(band, TimeScale.Band(width, 12, true, 5));
        var view = RenderView(Create([Task("a", Nov(6), Nov(9))]), parameters => parameters.Add(static p => p.DayWidth, width));
        Assert.Equal(band.ToString(CultureInfo.InvariantCulture), Data(view, "band"));
    }

    [Fact]
    public void TheHoursOfADayStayAndOnlyWholeDaysAreHidden()
    {
        var gantt = Create([Task("a", Nov(6), Nov(9)) with { Start = At(Nov(6), 13), Finish = At(Nov(9), 10) }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 240));

        Assert.Equal((1090, 210), Bar(view, "a"));
        var hours = Assert.Single(view.FindAll(".mussel-gantt-off-days"));
        Assert.Equal(30, Lines(hours).Length);
        Assert.DoesNotContain("h240", hours.GetAttribute("d"), StringComparison.Ordinal);
        Assert.Equal(1200, view.Instance.Axis.X(At(Nov(7), 12)));
        Assert.Equal(1200, view.Instance.Axis.X(At(Nov(9), 0)));
    }

    [Fact]
    public async Task ThePlacesOfTheScriptAreCountedInShownDays()
    {
        var view = RenderView(Create([Task("a", Nov(2), Nov(30))]), range: new GanttTimeRange(S(Nov(1)), F(Nov(30))));

        await view.InvokeAsync(() => view.Instance.OnWindow(Nov(1).DayNumber, 0, 5, 4, 5));
        Assert.Equal((Nov(6), Nov(9)), (view.Instance.Axis.DateAt(view.Instance.FirstDay), view.Instance.Axis.DateAt(view.Instance.LastDay)));

        await view.InvokeAsync(() => view.Instance.OnZoomAsync(Nov(1).DayNumber, 30, 5, 10));
        Assert.Equal((Nov(9), Nov(16)), (view.Instance.Axis.DateAt(view.Instance.FirstDay), view.Instance.Axis.DateAt(view.Instance.LastDay)));
    }

    [Fact]
    public void ATaskOfAPersonWhoWorksOnADayOffCountsItsProgressAcrossTheBoundary()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([new GanttCalendar { Id = "project" }, new GanttCalendar { Id = "all", WeekDays = [Working(DayOfWeek.Saturday), Working(DayOfWeek.Sunday)] }], "project");
        gantt.Add(new GanttTask { Id = "a", Name = "a", Start = S(Nov(6)), Finish = F(Nov(9)), CalendarId = "all", Progress = 40 });
        var view = RenderView(gantt);

        Assert.Equal((96, 48), Bar(view, "a"));
        Assert.Equal(24, Double.Parse(view.Find("[data-id='a'] .mussel-gantt-done").GetAttribute("width")!, CultureInfo.InvariantCulture));
    }

    private static GanttCalendarWeekDay Working(DayOfWeek day) => new() { Day = day, WorkingTimes = new GanttCalendar().WorkingTimes };

    private static void Show(IRenderedComponent<MusselGanttView> view, bool hide) => view.Render(parameters => parameters.Add(static p => p.HideNonWorkingDays, hide));

    private static string? Data(IRenderedComponent<MusselGanttView> view, string name) => view.Find(".mussel-gantt").GetAttribute("data-" + name);

    private static string[] Days(IRenderedComponent<MusselGanttView> view) => [.. view.FindAll(".mussel-gantt-day > tspan:not(.mussel-gantt-weekday)").Select(static x => x.TextContent)];

    private static string[] Lines(IElement path) => path.GetAttribute("d")!.Split('M', StringSplitOptions.RemoveEmptyEntries);

    private static (double X, double Width) Bar(IRenderedComponent<MusselGanttView> view, string id)
    {
        var bar = view.Find($".mussel-gantt-chart [data-id='{id}'] rect.mussel-gantt-frame");
        return (Double.Parse(bar.GetAttribute("x")!, CultureInfo.InvariantCulture), Double.Parse(bar.GetAttribute("width")!, CultureInfo.InvariantCulture));
    }

    private sealed class FixedTime(DateTime now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(now, TimeSpan.Zero);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null, GanttTimeRange? range = null) => Render<MusselGanttView>(parameters =>
    {
        parameters.Add(static p => p.Gantt, gantt).Add(static p => p.HideNonWorkingDays, true).Add(static p => p.TimeRange, range ?? TwoWeeks);
        configure?.Invoke(parameters);
    });
}
