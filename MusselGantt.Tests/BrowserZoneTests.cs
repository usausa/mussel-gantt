namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class BrowserZoneTests : BunitContext
{
    private static readonly int ServerOffset = (int)TimeZoneInfo.Local.GetUtcOffset(DateTimeOffset.UtcNow).TotalMinutes;

    private static readonly int FarOffset = ServerOffset > 0 ? ServerOffset - (12 * 60) : ServerOffset + (12 * 60);

    public BrowserZoneTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData("Asia/Tokyo", 540)]
    [InlineData("America/New_York", -300)]
    [InlineData("Asia/Kathmandu", 345)]
    public void AKnownNameGivesItsZoneAlsoWithAnotherOffset(string id, int offset)
    {
        var zone = BrowserZone.Find(id, 60);

        Assert.Equal(TimeSpan.FromMinutes(offset), zone.GetUtcOffset(new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal(id == "America/New_York", zone.SupportsDaylightSavingTime);
    }

    [Theory]
    [InlineData("Nowhere/City", 540)]
    [InlineData("", 345)]
    [InlineData(null, -210)]
    [InlineData("../etc/passwd", 0)]
    [InlineData("a\0b", 840)]
    [InlineData(null, -840)]
    public void AnUnknownNameGivesAZoneOfTheOffset(string? id, int offset)
    {
        var zone = BrowserZone.Find(id, offset);

        Assert.Equal((TimeSpan.FromMinutes(offset), false), (zone.BaseUtcOffset, zone.SupportsDaylightSavingTime));
    }

    [Theory]
    [InlineData(841)]
    [InlineData(-841)]
    [InlineData(Int32.MaxValue)]
    [InlineData(Int32.MinValue)]
    public void AnOffsetOutOfRangeLeavesTheZoneOfTheServer(int offset) => Assert.Same(TimeZoneInfo.Local, BrowserZone.Find(null, offset));

    [Fact]
    public async Task TheTodayLineMovesToTheTimeOfTheBrowserOnceItIsKnown()
    {
        var view = RenderView();
        AssertNow(view, ServerOffset);

        await Locate(view, FarOffset);

        AssertNow(view, FarOffset);
    }

    [Theory]
    [InlineData(840)]
    [InlineData(-840)]
    public async Task TodayIsTheDayOfTheBrowser(int offset)
    {
        var view = RenderView();

        await Locate(view, offset);

        Assert.Equal(DateOnly.FromDateTime(TimeOf(offset)).DayNumber.ToString(CultureInfo.InvariantCulture), view.Find(".mussel-gantt").GetAttribute("data-today"));
    }

    [Fact]
    public async Task TheSameOffsetDrawsNothingAgain()
    {
        var view = RenderView();
        var count = view.RenderCount;

        await Locate(view, ServerOffset);

        Assert.Equal(count, view.RenderCount);
    }

    [Fact]
    public async Task TheTimeProviderOfTheAppWinsAlsoWhenItIsGivenLater()
    {
        var clock = new FixedTime(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(9).AddMinutes(30), TimeSpan.Zero));
        var view = RenderView(parameters => parameters.Add(static p => p.TimeProvider, clock));
        var shown = NowLine(view);
        var count = view.RenderCount;
        await Locate(view, FarOffset);
        Assert.Equal((shown, count), (NowLine(view), view.RenderCount));

        view.Render(static parameters => parameters.Add(static p => p.TimeProvider, null));
        AssertNow(view, FarOffset);

        view.Render(parameters => parameters.Add(static p => p.TimeProvider, clock));
        Assert.Equal(shown, NowLine(view));
    }

    private static DateTime TimeOf(int offset) => DateTime.UtcNow.AddMinutes(offset);

    private static double NowLine(IRenderedComponent<MusselGanttView> view) => Double.Parse(view.Find("line.mussel-gantt-today").GetAttribute("x1")!, CultureInfo.InvariantCulture);

    private static void AssertNow(IRenderedComponent<MusselGanttView> view, int offset)
    {
        var x = view.Instance.Axis.X(TimeOf(offset));
        Assert.InRange(NowLine(view), x - 0.4, x + 0.1);
    }

    private static Task Locate(IRenderedComponent<MusselGanttView> view, int offset) =>
        view.InvokeAsync(() => new GanttScriptBridge(view.Instance).SetZone(null, offset));

    private IRenderedComponent<MusselGanttView> RenderView(Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, Create([Task("a", today.AddDays(-5), today.AddDays(5))])).Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 240)
                .Add(static p => p.ScrollPosition, new GanttScrollPosition(today.AddDays(-1).ToDateTime(TimeOnly.MinValue), 0));
            configure?.Invoke(parameters);
        });
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
