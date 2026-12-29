namespace MusselGantt;

using static MusselGantt.ViewTestData;

public sealed class TimeRangeTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public TimeRangeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task StoppingNearAnEdgeAddsAYearOnThatSide()
    {
        var view = RenderView();
        var (start, end) = Range(view);

        await Stop(view, end.DayNumber + 1 - 40 - 9, 40);
        Assert.Equal((start, end.AddYears(1)), Range(view));

        await Stop(view, start.DayNumber + 9, 40);
        Assert.Equal((start.AddYears(-1), end.AddYears(1)), Range(view));
    }

    [Theory]
    [InlineData(40, 10)]
    [InlineData(2000, 183)]
    public async Task TheEdgeIsNearWithinAQuarterOfTheViewUpToHalfAYear(int shown, int near)
    {
        var view = RenderView(gantt: Create([Task("a", Nov(2), new DateOnly(2046, 11, 2))]));
        var before = Range(view);

        await Stop(view, before.Start.DayNumber + near, shown);
        await Stop(view, before.End.DayNumber + 1 - near - shown, shown);
        Assert.Equal(before, Range(view));

        await Stop(view, before.Start.DayNumber + near - 1, shown);
        await Stop(view, before.End.DayNumber + 1 - near - shown + 1, shown);
        Assert.Equal((before.Start.AddYears(-1), before.End.AddYears(1)), Range(view));
    }

    [Fact]
    public async Task APlaceReportedWithoutTheShownDaysKeepsTheRange()
    {
        var view = RenderView();
        var before = Range(view);

        await view.InvokeAsync(() => view.Instance.OnScrolledAsync(before.Start.DayNumber, 0, 0));

        Assert.Equal(before, Range(view));
    }

    [Fact]
    public async Task AGivenRangeAndTheTableOnlyLayoutStayAsTheyAre()
    {
        var given = RenderView(static parameters => parameters.Add(static p => p.TimeRange, new GanttTimeRange(S(Nov(1)), F(Nov(30)))));
        var table = RenderView(static parameters => parameters.Add(static p => p.Layout, GanttLayout.Table));
        var before = Range(table);

        await Stop(given, Nov(1).DayNumber, 10);
        await Stop(table, before.Start.DayNumber, 10);

        Assert.Equal((Nov(1), Nov(30)), Range(given));
        Assert.Equal(before, Range(table));

        given.Render(static parameters => parameters.Add(static p => p.TimeRange, null));
        Assert.Equal(before, Range(given));
    }

    [Fact]
    public async Task TheRangeStopsAtTheWidestTimelineEvenAtTheLargestDayWidth()
    {
        var view = RenderView(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour));
        var start = Range(view).Start;
        for (var i = 0; i < 5; i++)
        {
            await Stop(view, Range(view).End.DayNumber + 1 - 2, 2);
        }

        var limit = (1 << 22) / 3456;
        Assert.Equal((start, start.AddDays(limit - 1)), Range(view));

        await Stop(view, start.DayNumber, 2);
        Assert.Equal((start, start.AddDays(limit - 1)), Range(view));
    }

    [Fact]
    public async Task ALargerDayWidthTakesBackWhatNoLongerFits()
    {
        var view = RenderView();
        var (start, end) = Range(view);
        for (var i = 0; i < 5; i++)
        {
            await Stop(view, Range(view).End.DayNumber + 1 - 40, 40);
        }

        Assert.Equal(end.AddYears(5), Range(view).End);

        view.Render(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour));

        Assert.Equal((start, (1 << 22) / 3456), (view.Instance.Axis.Origin, view.Instance.Axis.DayCount));
    }

    [Fact]
    public async Task TheAddedYearsStayWhenTheTasksMoveAndGoWithAnotherSchedule()
    {
        var gantt = Sample();
        var view = RenderView(gantt: gantt);
        var before = Range(view);
        await Stop(view, before.End.DayNumber + 1 - 40, 40);

        await view.InvokeAsync(() => gantt.Add(Task("late", new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 5))));
        Assert.Equal((before.Start, before.End.AddYears(1)), Range(view));

        view.Render(static parameters => parameters.Add(static p => p.Gantt, Sample()));
        Assert.Equal(before, Range(view));
    }

    [Fact]
    public async Task TheSideThatWasNotExtendedStillFollowsTheTasks()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(2), Nov(30))]);
        var view = RenderView(gantt: gantt);
        var start = Range(view).Start;
        await Stop(view, start.DayNumber, 40);

        await view.InvokeAsync(() => gantt.Delete(["b"]));

        Assert.Equal((start.AddYears(-1), Nov(3).AddYears(1)), Range(view));

        var other = Create([Task("a", Nov(9), Nov(10)), Task("b", Nov(2), Nov(10))]);
        var second = RenderView(gantt: other);
        var end = Range(second).End;
        await Stop(second, end.DayNumber + 1 - 40, 40);

        await second.InvokeAsync(() => other.Delete(["b"]));

        Assert.Equal((Nov(9).AddYears(-1), end.AddYears(1)), Range(second));
    }

    [Fact]
    public async Task TheRangeEndsAtTheLastDayOfTheCalendar()
    {
        var gantt = Create([Task("a", new DateOnly(9998, 6, 1), new DateOnly(9998, 6, 2))]);
        var view = RenderView(gantt: gantt);

        await Stop(view, Range(view).End.DayNumber + 1 - 40, 40);
        await Stop(view, Range(view).End.DayNumber + 1 - 40, 40);

        Assert.Equal(DateOnly.MaxValue, Range(view).End);
    }

    private static (DateOnly Start, DateOnly End) Range(IRenderedComponent<MusselGanttView> view)
    {
        var axis = view.Instance.Axis;
        return (axis.Origin, axis.Origin.AddDays(axis.DayCount - 1));
    }

    private static Task Stop(IRenderedComponent<MusselGanttView> view, int left, int shown) =>
        view.InvokeAsync(() => view.Instance.OnScrolledAsync(left, 0, 0, shown));

    private IRenderedComponent<MusselGanttView> RenderView(Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null, Gantt? gantt = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt ?? Sample()).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
