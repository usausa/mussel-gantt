namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class LayoutTests
{
    private static readonly GanttLanguage English = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

    [Theory]
    [InlineData(64, 0)]
    [InlineData(20, 0)]
    [InlineData(19.99, 1)]
    [InlineData(6, 1)]
    [InlineData(5.99, 2)]
    [InlineData(1.5, 2)]
    [InlineData(1.49, 3)]
    [InlineData(0.5, 3)]
    public void BandsFollowTheDayWidth(double width, int band)
    {
        Assert.Equal(band, TimeScale.Band(width));
    }

    [Theory]
    [InlineData(2026, 12, 28, DayOfWeek.Monday, 53)]
    [InlineData(2027, 1, 4, DayOfWeek.Monday, 1)]
    [InlineData(2026, 12, 27, DayOfWeek.Sunday, 1)]
    [InlineData(2026, 12, 20, DayOfWeek.Sunday, 52)]
    [InlineData(2027, 1, 3, DayOfWeek.Sunday, 2)]
    public void WeeksAreNumberedByTheFirstDay(int year, int month, int day, DayOfWeek start, int week)
    {
        Assert.Equal(week, TimeScale.WeekNumber(new DateOnly(year, month, day), start));
    }

    [Fact]
    public void CellsCoverTheRangeFromTheStartOfTheirUnit()
    {
        var weeks = TimeScale.Cells(TimeUnit.Week, Nov(4), Nov(18), DayOfWeek.Monday).Select(static x => x.Start);
        var quarters = TimeScale.Cells(TimeUnit.Quarter, Nov(4), new DateOnly(2027, 2, 1), DayOfWeek.Monday).Select(static x => x.Start);

        Assert.Equal([Nov(2), Nov(9), Nov(16)], weeks);
        Assert.Equal([new DateOnly(2026, 10, 1), new DateOnly(2027, 1, 1)], quarters);
        Assert.Equal([DateOnly.MaxValue], TimeScale.Cells(TimeUnit.Day, DateOnly.MaxValue, DateOnly.MaxValue, DayOfWeek.Monday).Select(static x => x.Start));
    }

    [Fact]
    public void LabelsUseTheLanguageFormats()
    {
        Assert.Equal("W45 11/2", TimeScale.Label(TimeUnit.Week, Nov(2), English, DayOfWeek.Monday));
        Assert.Equal("11/2", TimeScale.Fit(TimeUnit.Week, Nov(2), 42, 12, English, DayOfWeek.Monday));
        Assert.Equal("Nov 2026", TimeScale.Label(TimeUnit.YearMonth, Nov(1), English, DayOfWeek.Monday));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 120)]
    [InlineData(20, 14.4)]
    [InlineData(50, 84)]
    public void ProgressCountsWorkingDaysOnly(int progress, double done)
    {
        var gantt = Create([Task("t", Nov(6), Nov(10)) with { Progress = progress }]);
        var axis = new TimeAxis(Nov(6), 10, 24);

        Assert.Equal(done, Geometry.DoneRight(gantt.Snapshot.Work, gantt.Find("t")!, 3, 0, 120, new TimePlace(axis, false)), 6);
    }

    [Fact]
    public void ProgressOfTasksWithoutWorkingDaysFollowsTheWidth()
    {
        var gantt = Create([Task("t", Nov(7), Nov(8)) with { Progress = 50, Mode = GanttTaskMode.Manual }]);

        Assert.Equal(24, Geometry.DoneRight(gantt.Snapshot.Work, gantt.Find("t")!, 0, 0, 48, new TimePlace(new TimeAxis(Nov(7), 2, 24), false)));
    }

    [Theory]
    [InlineData(true, true, 100, 140, "M100 14H112V42H140")]
    [InlineData(true, true, 100, 110, "M100 14H112V28H98V42H110")]
    [InlineData(true, false, 100, 50, "M100 14H112V42H50")]
    [InlineData(false, true, 100, 150, "M100 14H88V42H150")]
    [InlineData(false, false, 100, 150, "M100 14H88V28H162V42H150")]
    [InlineData(false, false, 100, 60, "M100 14H88V42H60")]
    public void LinesTakeThreeOrFiveSegments(bool exitRight, bool enterLeft, double x1, double x2, string path)
    {
        Assert.Equal(path, Geometry.Route(x1, 14, exitRight, x2, 42, enterLeft, 28));
    }

    [Fact]
    public void RowsSkipCollapsedDescendantsAndKeepTheirAnchors()
    {
        var gantt = Create(
            [Task("g", Nov(2), Nov(2)), Task("h", Nov(2), Nov(2), "g"), Task("a", Nov(2), Nov(3), "h"), Task("b", Nov(2), Nov(3), "g"), Task("c", Nov(2), Nov(3))],
            [Link("a", "c"), Link("a", "b")]);
        var layout = new RowLayout(gantt.Snapshot, ["h"], true, true);

        Assert.Equal([RowLayout.TotalRow, 0, 1, 3, 4, RowLayout.EmptyRow], Enumerable.Range(0, layout.Count).Select(x => layout[x]));
        Assert.Equal(2, layout.AnchorOf(2));
        Assert.Equal(-1, layout.IndexOf("a"));
        Assert.Equal(4, layout.IndexOf("c"));
        Assert.Equal(["a->c", "a->b"], layout.DependenciesIn(0, 4).Select(static x => $"{x.PredecessorId}->{x.SuccessorId}").Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(["a->c"], layout.DependenciesIn(4, 5).Select(static x => $"{x.PredecessorId}->{x.SuccessorId}"));
    }

    [Fact]
    public void DependenciesInsideOneShownRowAreLeftOut()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(5), "g")], [Link("a", "b")]);

        Assert.Empty(new RowLayout(gantt.Snapshot, ["g"], false, false).DependenciesIn(0, 10));
    }
}
