namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class MarkerTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public MarkerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void WithoutMarkersNothingIsDrawn()
    {
        var view = RenderView(Sample(), null);

        Assert.Empty(view.FindAll(".mussel-gantt-markers, .mussel-gantt-marker-flag, .mussel-gantt-period-flag"));
    }

    [Fact]
    public void AMarkerDrawsALineAtTheMiddleOfTheDayAndAFlagInTheScale()
    {
        var view = RenderView(Sample(), [new GanttMarker { Start = S(Nov(4)), Text = "Review" }]);
        var x = Svg.Number(view.Instance.Axis.X(Nov(4)) + 12);

        var line = view.Find(".mussel-gantt-chart .mussel-gantt-markers line.mussel-gantt-marker-line");
        Assert.Equal((x, x), (line.GetAttribute("x1"), line.GetAttribute("x2")));
        Assert.Equal(("0", Svg.Number((view.Instance.RenderLast + 1) * view.Instance.RowHeight)), (line.GetAttribute("y1"), line.GetAttribute("y2")));
        Assert.False(line.HasAttribute("style"));
        var flag = view.Find(".mussel-gantt-scale g.mussel-gantt-marker-flag");
        Assert.Equal("Review", flag.QuerySelector("title")!.TextContent);
        var rect = flag.QuerySelector("rect")!;
        Assert.Equal((x, Svg.Number(TimeScale.TextWidth("Review", 12) + 8)), (rect.GetAttribute("x"), rect.GetAttribute("width")));
        var clip = flag.QuerySelector("svg")!;
        Assert.Equal((x, rect.GetAttribute("width")), (clip.GetAttribute("x"), clip.GetAttribute("width")));
        Assert.Equal("Review", clip.QuerySelector("text")!.TextContent);
        Assert.Empty(view.FindAll(".mussel-gantt-period, .mussel-gantt-period-flag"));
    }

    [Fact]
    public void APeriodDrawsABandBehindTheLinksAndALabelAcrossTheBand()
    {
        var view = RenderView(Sample(), [new GanttMarker { Start = S(Nov(9)), Finish = F(Nov(13)), Text = "Sprint" }]);
        var axis = view.Instance.Axis;
        var left = Svg.Number(axis.X(Nov(9)));
        var right = Svg.Number(axis.XEnd(Nov(13)));
        var width = Svg.Number(axis.XEnd(Nov(13)) - axis.X(Nov(9)));
        var bottom = Svg.Number((view.Instance.RenderLast + 1) * view.Instance.RowHeight);

        var band = view.Find(".mussel-gantt-markers rect.mussel-gantt-period");
        Assert.Equal((left, "0", width, bottom), (band.GetAttribute("x"), band.GetAttribute("y"), band.GetAttribute("width"), band.GetAttribute("height")));
        Assert.Equal($"M{left} 0V{bottom}M{right} 0V{bottom}", view.Find(".mussel-gantt-markers path.mussel-gantt-period-edge").GetAttribute("d"));
        var layers = view.Find(".mussel-gantt-chart").Children.Select(static x => x.ClassName).ToList();
        Assert.True(layers.IndexOf("mussel-gantt-off-days") < layers.IndexOf("mussel-gantt-markers"));
        Assert.True(layers.IndexOf("mussel-gantt-markers") < layers.IndexOf("mussel-gantt-links"));
        var flag = view.Find(".mussel-gantt-scale g.mussel-gantt-period-flag");
        Assert.Equal("Sprint", flag.QuerySelector("title")!.TextContent);
        Assert.Equal((left, width), (flag.QuerySelector("rect")!.GetAttribute("x"), flag.QuerySelector("rect")!.GetAttribute("width")));
        Assert.Equal((left, width), (flag.QuerySelector("svg")!.GetAttribute("x"), flag.QuerySelector("svg")!.GetAttribute("width")));
        Assert.Empty(view.FindAll(".mussel-gantt-marker-line, .mussel-gantt-marker-flag"));
    }

    [Fact]
    public void LaterMarkersAreDrawnOnTopAndTheStatusFlagStaysOnTop()
    {
        var gantt = Sample();
        gantt.SetStatusDate(F(Nov(6)));
        gantt.ClearHistory();
        var view = RenderView(gantt, [new GanttMarker { Start = S(Nov(9)), Finish = F(Nov(13)), Text = "Sprint" }, new GanttMarker { Start = S(Nov(10)), Text = "Demo" }]);

        var layers = view.Find(".mussel-gantt-scale").Children.Select(static x => x.ClassName).ToList();
        Assert.True(layers.IndexOf("mussel-gantt-period-flag") < layers.IndexOf("mussel-gantt-marker-flag"));
        Assert.True(layers.IndexOf("mussel-gantt-marker-flag") < layers.IndexOf("mussel-gantt-status-flag"));
    }

    [Fact]
    public void ColorsGoToEachMarkerAndOtherValuesAreIgnored()
    {
        var view = RenderView(
            Sample(),
            [
                new GanttMarker { Start = S(Nov(4)), Text = "a", Color = "#cf222e" },
                new GanttMarker { Start = S(Nov(9)), Finish = F(Nov(10)), Text = "b", Color = "var(--app-sprint)" },
                new GanttMarker { Start = S(Nov(5)), Text = "c", Color = "red;fill:blue" }
            ]);

        var lines = view.FindAll(".mussel-gantt-marker-line");
        Assert.Equal("--mussel-gantt-mark:#cf222e", lines[0].GetAttribute("style"));
        Assert.False(lines[1].HasAttribute("style"));
        Assert.Equal("--mussel-gantt-mark:var(--app-sprint)", view.Find(".mussel-gantt-period").GetAttribute("style"));
        var flags = view.FindAll(".mussel-gantt-marker-flag");
        Assert.Equal("--mussel-gantt-mark:#cf222e", flags[0].GetAttribute("style"));
        Assert.False(flags[1].HasAttribute("style"));
        Assert.Equal("--mussel-gantt-mark:var(--app-sprint)", view.Find(".mussel-gantt-period-flag").GetAttribute("style"));
    }

    [Fact]
    public void MarkersWithoutTextHaveNoFlagAndReversedOrDistantOnesAreSkipped()
    {
        var view = RenderView(
            Sample(),
            [
                new GanttMarker { Start = S(Nov(4)) },
                new GanttMarker { Start = S(Nov(9)), Finish = F(Nov(10)) },
                new GanttMarker { Start = S(Nov(12)), Finish = F(Nov(10)), Text = "reversed" },
                new GanttMarker { Start = S(Nov(4)).AddYears(3), Text = "distant" }
            ]);

        Assert.Single(view.FindAll(".mussel-gantt-marker-line"));
        Assert.Single(view.FindAll(".mussel-gantt-period"));
        Assert.Empty(view.FindAll(".mussel-gantt-marker-flag, .mussel-gantt-period-flag"));
    }

    [Fact]
    public void ALongFlagIsCutAndTheTooltipKeepsTheWholeText()
    {
        var text = new string('x', 100);
        var view = RenderView(Sample(), [new GanttMarker { Start = S(Nov(4)), Text = text }]);

        var flag = view.Find(".mussel-gantt-marker-flag");
        Assert.Equal(("160", "160"), (flag.QuerySelector("rect")!.GetAttribute("width"), flag.QuerySelector("svg")!.GetAttribute("width")));
        Assert.Equal(text, flag.QuerySelector("title")!.TextContent);
        Assert.Equal(text, flag.QuerySelector("text")!.TextContent);

        view.InvokeAsync(() => view.Instance.OnTextSize(15));

        Assert.Equal("200", view.Find(".mussel-gantt-marker-flag rect").GetAttribute("width"));
    }

    [Fact]
    public void NewMarkersRedrawTheChartAndTheScale()
    {
        var view = RenderView(Sample(), [new GanttMarker { Start = S(Nov(4)), Text = "Review" }]);

        view.Render(static parameters => parameters.Add(static p => p.Markers, [new GanttMarker { Start = S(Nov(5)), Finish = F(Nov(6)), Text = "Freeze" }]));

        Assert.Empty(view.FindAll(".mussel-gantt-marker-line, .mussel-gantt-marker-flag"));
        Assert.Equal("Freeze", view.Find(".mussel-gantt-period-flag title").TextContent);
        Assert.Equal(Svg.Number(view.Instance.Axis.X(Nov(5))), view.Find(".mussel-gantt-period").GetAttribute("x"));
    }

    [Fact]
    public async Task TheExportDrawsTheMarkersAndPinsAPeriodLabelToTheLeftEdge()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample(), [new GanttMarker { Start = S(new DateOnly(2026, 10, 29)), Finish = F(Nov(3)), Text = "Sprint" }, new GanttMarker { Start = S(Nov(10)), Text = "Demo" }]);

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync();
        });

        var axis = view.Instance.Axis;
        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(Svg.Number(axis.X(new DateOnly(2026, 10, 29))), svg.QuerySelector("svg.mussel-gantt-chart .mussel-gantt-period")!.GetAttribute("x"));
        Assert.Equal(Svg.Number(axis.X(Nov(10)) + 12), svg.QuerySelector("svg.mussel-gantt-chart .mussel-gantt-marker-line")!.GetAttribute("x1"));
        var label = svg.QuerySelector(".mussel-gantt-period-flag rect")!;
        Assert.Equal((Svg.Number(axis.X(Nov(1))), Svg.Number(axis.XEnd(Nov(3)) - axis.X(Nov(1)))), (label.GetAttribute("x"), label.GetAttribute("width")));
        Assert.Equal("Demo", svg.QuerySelector(".mussel-gantt-marker-flag text")!.TextContent);
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, IReadOnlyList<GanttMarker>? markers) =>
        Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, gantt)
            .Add(static p => p.Culture, English)
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0))
            .Add(static p => p.Markers, markers));
}
