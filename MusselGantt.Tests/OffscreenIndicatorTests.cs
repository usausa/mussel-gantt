namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class OffscreenIndicatorTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public OffscreenIndicatorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task EveryShownRowWithABarHasAHiddenIndicatorWithThePlaceAndTheTooltipOfTheBar()
    {
        var view = RenderView(Sample(), static parameters => parameters
            .Add(static p => p.ShowTotalRow, true)
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(Nov(2), 0)));
        var axis = view.Instance.Axis;

        var indicators = view.FindAll(".mussel-gantt-indicators .mussel-gantt-indicator");
        Assert.Equal(["0", "1", "2", "3", "4", "5"], indicators.Select(static x => x.GetAttribute("data-row")));
        Assert.All(indicators, static x => Assert.Null(x.GetAttribute("data-side")));
        var task = indicators[2];
        Assert.Equal((Svg.Number(axis.X(Nov(2))), Svg.Number(axis.XEnd(Nov(6)))), (task.GetAttribute("data-left"), task.GetAttribute("data-right")));
        Assert.Equal(Nov(2).DayNumber.ToString(CultureInfo.InvariantCulture), task.GetAttribute("data-start"));
        Assert.Equal("top:56px", task.GetAttribute("style"));
        Assert.Equal(view.Find(".mussel-gantt-task[data-id='a'] title").TextContent, task.GetAttribute("title"));
        var total = indicators[0];
        Assert.Equal(Nov(2).DayNumber.ToString(CultureInfo.InvariantCulture), total.GetAttribute("data-start"));
        Assert.Equal("Project", total.GetAttribute("title"));
        var milestone = indicators[4];
        var middle = (Double.Parse(milestone.GetAttribute("data-left")!, CultureInfo.InvariantCulture) + Double.Parse(milestone.GetAttribute("data-right")!, CultureInfo.InvariantCulture)) / 2;
        Assert.Equal(axis.X(Nov(10)) + (axis.DayWidth / 2), middle, 3);

        await view.InvokeAsync(() => view.Instance.OnWindow(axis.Origin.DayNumber, 0, 10, 0, 10));

        Assert.Empty(view.FindAll(".mussel-gantt-bars .mussel-gantt-task"));
        Assert.Equal(6, view.FindAll(".mussel-gantt-indicators .mussel-gantt-indicator").Count);
    }

    [Fact]
    public async Task OnlyTheBlockOfAChangedRowRendersAgain()
    {
        var gantt = Many(40);
        var view = RenderView(gantt);
        var blocks = view.FindComponents<GanttIndicatorBlock>();
        var before = blocks.Select(static x => x.RenderCount).ToArray();

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("t35")! with { Name = "renamed" }));

        Assert.Equal([before[0], before[1], before[2] + 1], blocks.Select(static x => x.RenderCount));
        Assert.StartsWith("renamed\n", view.Find(".mussel-gantt-indicator[data-row='35']").GetAttribute("title"), StringComparison.Ordinal);
    }

    [Fact]
    public void BarsOutsideTheTimeRangeHaveNoIndicator()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.TimeRange, new GanttTimeRange(Nov(7), Nov(10))));

        Assert.Equal(["0", "2", "3"], view.FindAll(".mussel-gantt-indicator").Select(static x => x.GetAttribute("data-row")));
    }

    [Fact]
    public void TheParameterAndTheTableOnlyLayoutLeaveTheIndicatorsOutButReadOnlyKeepsThem()
    {
        Assert.Empty(RenderView(Sample(), static parameters => parameters.Add(static p => p.ShowOffscreenIndicators, false)).FindAll(".mussel-gantt-indicators"));
        Assert.Empty(RenderView(Sample(), static parameters => parameters.Add(static p => p.Layout, GanttLayout.Table)).FindAll(".mussel-gantt-indicators"));
        Assert.Equal(5, RenderView(Sample(), static parameters => parameters.Add(static p => p.Layout, GanttLayout.Timeline)).FindAll(".mussel-gantt-indicator").Count);
        Assert.Equal(5, RenderView(Sample(), static parameters => parameters.Add(static p => p.ReadOnly, true)).FindAll(".mussel-gantt-indicator").Count);
        Assert.Empty(RenderView(new Gantt(), static parameters => parameters.Add(static p => p.ReadOnly, true)).FindAll(".mussel-gantt-indicator"));
    }

    [Fact]
    public async Task TheExportLeavesTheIndicatorsOut()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        Assert.Equal(5, view.Find(".mussel-gantt-export svg").QuerySelectorAll(".mussel-gantt-task").Length);
        Assert.Empty(view.FindAll(".mussel-gantt-export .mussel-gantt-indicator"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
