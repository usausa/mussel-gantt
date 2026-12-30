namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class FiscalYearTests : BunitContext
{
    private static readonly GanttLanguage English = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

    private static readonly GanttLanguage Japanese = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("ja-JP"));

    public FiscalYearTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(4, GanttFiscalYearNaming.EndYear, 2027, 3, 31, "FY2027", "Q4")]
    [InlineData(4, GanttFiscalYearNaming.EndYear, 2027, 4, 1, "FY2028", "Q1")]
    [InlineData(4, GanttFiscalYearNaming.StartYear, 2027, 3, 31, "FY2026", "Q4")]
    [InlineData(4, GanttFiscalYearNaming.StartYear, 2027, 4, 1, "FY2027", "Q1")]
    [InlineData(10, GanttFiscalYearNaming.EndYear, 2026, 12, 31, "FY2027", "Q1")]
    [InlineData(10, GanttFiscalYearNaming.EndYear, 2026, 9, 30, "FY2026", "Q4")]
    [InlineData(2, GanttFiscalYearNaming.EndYear, 2026, 1, 15, "FY2026", "Q4")]
    [InlineData(2, GanttFiscalYearNaming.EndYear, 2026, 4, 30, "FY2027", "Q1")]
    [InlineData(1, GanttFiscalYearNaming.EndYear, 2026, 11, 2, "2026", "Q4")]
    [InlineData(1, GanttFiscalYearNaming.StartYear, 2026, 11, 2, "2026", "Q4")]
    public void YearsAndQuartersFollowTheFirstMonth(int month, GanttFiscalYearNaming naming, int year, int dateMonth, int day, string yearLabel, string quarterLabel)
    {
        var rules = new ScaleRules(DayOfWeek.Monday, month, naming);
        var date = new DateOnly(year, dateMonth, day);

        Assert.Equal(yearLabel, TimeScale.Label(TimeUnit.Year, TimeScale.StartOf(TimeUnit.Year, date, rules), English, rules));
        Assert.Equal(quarterLabel, TimeScale.Label(TimeUnit.Quarter, TimeScale.StartOf(TimeUnit.Quarter, date, rules), English, rules));
        Assert.Equal(TimeScale.Label(TimeUnit.YearMonth, date, English, new(DayOfWeek.Monday)), TimeScale.Label(TimeUnit.YearMonth, date, English, rules));
        Assert.Equal(new DateOnly(year, dateMonth, 1), TimeScale.StartOf(TimeUnit.Month, date, rules));
    }

    [Fact]
    public void YearAndQuarterFormatsTakeTheFiscalYear()
    {
        var rules = new ScaleRules(DayOfWeek.Monday, 4, GanttFiscalYearNaming.StartYear);
        var language = English with { FiscalYearFormat = "{0}/{1}/{3}", QuarterFormat = "{0} Q{3}" };

        Assert.Equal("2026年度", TimeScale.Label(TimeUnit.Year, new DateOnly(2026, 4, 1), Japanese, rules));
        Assert.Equal("第4四半期", TimeScale.Label(TimeUnit.Quarter, new DateOnly(2027, 1, 1), Japanese, rules));
        Assert.Equal("2026/4/1", TimeScale.Label(TimeUnit.Year, new DateOnly(2026, 4, 1), language, rules));
        Assert.Equal("2026 Q4", TimeScale.Label(TimeUnit.Quarter, new DateOnly(2027, 1, 1), language, rules));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(12)]
    public void CellsFollowEachOtherFromTheFirstDateToTheLast(int month)
    {
        var rules = new ScaleRules(DayOfWeek.Monday, month);
        foreach (var unit in new[] { TimeUnit.Quarter, TimeUnit.Year })
        {
            foreach (var (first, last) in new[] { (DateOnly.MinValue, new DateOnly(3, 7, 15)), (new DateOnly(2026, 5, 20), new DateOnly(2029, 1, 10)), (new DateOnly(9997, 2, 1), DateOnly.MaxValue) })
            {
                var cells = TimeScale.Cells(unit, first, last, rules).ToList();

                Assert.True(cells[0].Start <= first);
                Assert.Equal(cells.Skip(1).Select(static x => (DateOnly?)x.Start), cells.SkipLast(1).Select(static x => x.End));
                Assert.True((cells[^1].End is null) || (cells[^1].End > last));
                Assert.All(cells.Where(static x => x.Start > DateOnly.MinValue), x => Assert.Equal((0, 1), ((x.Start.Month - month + 12) % (unit == TimeUnit.Year ? 12 : 3), x.Start.Day)));
            }
        }
    }

    [Theory]
    [InlineData(3, "2026", "2027")]
    [InlineData(1, "2026", "2027")]
    public void ScalesStartTheirYearsInJanuaryByDefault(double width, string first, string second)
    {
        var view = Show(width);

        Assert.Equal([first, second], Texts(view, "upper").TakeLast(2));
    }

    [Fact]
    public void ScalesGridLinesAndExportsFollowTheFirstMonth()
    {
        var plain = Show(1);
        var fiscal = Show(1, 4);
        var named = Show(1, 4, GanttFiscalYearNaming.StartYear);

        Assert.Contains("FY2027", Texts(fiscal, "upper"));
        Assert.Contains("FY2026", Texts(named, "upper"));
        Assert.Equal(["Q3", "Q4"], Texts(fiscal, "lower").SkipWhile(static x => x != "Q3").Take(2));
        Assert.NotEqual(Path(plain, "mussel-gantt-grid-upper"), Path(fiscal, "mussel-gantt-grid-upper"));
        Assert.Equal(Path(plain, "mussel-gantt-grid-lower"), Path(fiscal, "mussel-gantt-grid-lower"));
        Assert.NotEqual(Path(plain, "mussel-gantt-grid-lower"), Path(Show(1, 2), "mussel-gantt-grid-lower"));
    }

    [Fact]
    public void ChangingTheFirstMonthRedrawsTheScale()
    {
        var view = Show(1);

        view.Render(static parameters => parameters.Add(static p => p.FiscalYearStartMonth, 4));

        Assert.Contains("FY2027", Texts(view, "upper"));

        view.Render(static parameters => parameters.Add(static p => p.FiscalYearNaming, GanttFiscalYearNaming.StartYear));

        Assert.Contains("FY2026", Texts(view, "upper"));
        Assert.DoesNotContain("FY2028", Texts(view, "upper"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(13, 12)]
    public void MonthsOutsideTheYearAreMovedInside(int month, int used)
    {
        Assert.Equal(Texts(Show(1, used), "upper"), Texts(Show(1, month), "upper"));
    }

    private static List<string> Texts(IRenderedComponent<MusselGanttView> view, string tier) => [.. view.FindAll($".mussel-gantt-{tier} text").Select(static x => x.TextContent)];

    private static string? Path(IRenderedComponent<MusselGanttView> view, string name) => view.Find("." + name).GetAttribute("d");

    private IRenderedComponent<MusselGanttView> Show(double width, int month = 1, GanttFiscalYearNaming naming = GanttFiscalYearNaming.EndYear) =>
        Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, Sample())
            .Add(static p => p.Culture, English.Culture)
            .Add(static p => p.GridLines, GanttGridLines.Both)
            .Add(static p => p.DayWidth, width)
            .Add(static p => p.FiscalYearStartMonth, month)
            .Add(static p => p.FiscalYearNaming, naming));
}
