namespace MusselGantt;

using System.Text.RegularExpressions;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class TextSizeTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public TextSizeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData(24, 12, 0)]
    [InlineData(24, 14, 0)]
    [InlineData(24, 16, 1)]
    [InlineData(8, 16, 1)]
    [InlineData(7.99, 16, 2)]
    public void BandsGrowWithTheTextSize(double width, double textSize, int band)
    {
        Assert.Equal(band, TimeScale.Band(width, textSize, false));
    }

    [Fact]
    public void WeekLabelsShortenForLargerText()
    {
        var english = MusselGanttOptions.Default.LanguageFor(English);

        Assert.Equal("W45 11/2", TimeScale.Fit(TimeUnit.Week, Nov(2), 70, 12, english, new(DayOfWeek.Monday)));
        Assert.Equal("11/2", TimeScale.Fit(TimeUnit.Week, Nov(2), 70, 16, english, new(DayOfWeek.Monday)));
    }

    [Fact]
    public void TheScaleFollowsTheMeasuredTextSize()
    {
        var gantt = Sample();
        gantt.SetStatusDate(F(Nov(4)));
        gantt.ClearHistory();
        var view = RenderView(gantt);

        Assert.Equal("0", view.Find(".mussel-gantt").GetAttribute("data-band"));
        Assert.NotEmpty(view.FindAll(".mussel-gantt-scale .mussel-gantt-day"));
        Assert.Equal("36", view.Find(".mussel-gantt-status-flag rect").GetAttribute("width"));

        view.InvokeAsync(() => view.Instance.OnTextSize(14));

        Assert.Equal("0", view.Find(".mussel-gantt").GetAttribute("data-band"));
        Assert.Equal(Svg.Number((4 * 7 * 14 / 12.0) + 8), view.Find(".mussel-gantt-status-flag rect").GetAttribute("width"));

        view.InvokeAsync(() => view.Instance.OnTextSize(16));

        Assert.Equal("1", view.Find(".mussel-gantt").GetAttribute("data-band"));
        Assert.Empty(view.FindAll(".mussel-gantt-scale .mussel-gantt-day"));
    }

    [Fact]
    public void WeekLabelsInTheScaleShortenForLargerText()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.DayWidth, 10));

        Assert.Contains(view.FindAll(".mussel-gantt-lower text"), static x => x.TextContent == "W45 11/2");

        view.InvokeAsync(() => view.Instance.OnTextSize(16));

        Assert.Contains(view.FindAll(".mussel-gantt-lower text"), static x => x.TextContent == "11/2");
        Assert.DoesNotContain(view.FindAll(".mussel-gantt-lower text"), static x => x.TextContent == "W45 11/2");
    }

    [Fact]
    public async Task TheExportMeasuresTextWithTheMeasuredSize()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = Create([Task("a", Nov(2), Nov(6)), Task("b", Nov(4), Nov(5)) with { Mode = GanttTaskMode.Manual }], [Link("a", "b")]);
        var view = RenderView(gantt);
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() => view.Instance.OnTextSize(16));
        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        var line = Regex.Match(svg.QuerySelector(".mussel-gantt-export-issue")!.GetAttribute("d")!, @"^M(\S+) (\S+)H(\S+)$");
        var left = Double.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture);
        var y = Double.Parse(line.Groups[2].Value, CultureInfo.InvariantCulture);
        var right = Double.Parse(line.Groups[3].Value, CultureInfo.InvariantCulture);
        var date = svg.QuerySelectorAll(".mussel-gantt-export-text").Single(x => (x.GetAttribute("x") == line.Groups[1].Value) && (Math.Abs(Double.Parse(x.GetAttribute("y")!, CultureInfo.InvariantCulture) + 10 - y) < 0.01));
        Assert.Equal(TimeScale.TextWidth(date.TextContent, 16), right - left, 3);

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
