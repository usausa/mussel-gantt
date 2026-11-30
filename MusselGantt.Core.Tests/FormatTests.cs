namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class FormatTests
{
    private static readonly GanttLanguage English = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

    private static readonly GanttLanguage Japanese = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("ja-JP"));

    [Fact]
    public void DatesShowTheDayOfTheWeek()
    {
        Assert.Equal("2026/11/28(土)", TextFormats.DateWithDay(Nov(28), Japanese));
        Assert.Equal("Sat 11/28/2026", TextFormats.DateWithDay(Nov(28), English));
    }

    [Theory]
    [InlineData("ja-JP", "MM/dd")]
    [InlineData("en-US", "M/d")]
    [InlineData("en-GB", "dd/MM")]
    [InlineData("de-DE", "dd.MM")]
    public void MonthDayPatternsDropTheYear(string culture, string expected)
    {
        Assert.Equal(expected, DateTexts.MonthDayPattern(CultureInfo.GetCultureInfo(culture)));
    }

    [Fact]
    public void TimeLabelsFollowTheFormatsOfTheLanguage()
    {
        Assert.Equal(["2026年", "2026年11月", "11月", "第4四半期", "48週 11/23"], Labels(Japanese));
        Assert.Equal(["2026", "Nov 2026", "Nov", "Q4", "W48 11/23"], Labels(English));

        static string[] Labels(GanttLanguage language) =>
            [.. new[] { language.YearFormat, language.YearMonthFormat, language.MonthFormat, language.QuarterFormat, language.WeekFormat }.Select(x => TextFormats.TimeLabel(x, language, 2026, 11, 4, 48, Nov(23)))];
    }

    [Fact]
    public void BrokenFormatsShowTheValues()
    {
        Assert.Equal("2026 11", TextFormats.Fill("{0", "2026", "11"));
    }

    [Fact]
    public void ResourceNamesAreJoinedWithTheSeparator()
    {
        var gantt = Create(Task("t", Nov(2), Nov(3)));
        gantt.Add(new GanttResource { Id = "a", Name = "Aoki" });
        gantt.Add(new GanttResource { Id = "b", Name = "Baba" });
        gantt.Replace(gantt.Find("t")! with { ResourceIds = ["a", "b"] });

        Assert.Equal("Aoki,Baba", TextFormats.Resources(gantt.Snapshot, gantt.Find("t")!, English));
    }

    [Fact]
    public void DurationsShowTheUnitOfTheLanguage()
    {
        Assert.Equal("5d", TextFormats.Duration(5, English));
        Assert.Equal("5日", TextFormats.Duration(5, Japanese));
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("5d", 5)]
    [InlineData("5D", 5)]
    [InlineData(" 12d ", 12)]
    [InlineData("0", 0)]
    [InlineData("9999", 9999)]
    public void DurationsAreRead(string text, int expected)
    {
        Assert.Null(TextFormats.ReadDuration(text, English, out var days));
        Assert.Equal(expected, days);
    }

    [Fact]
    public void UnitsOfTheLanguageAreReadBesideD()
    {
        Assert.Null(TextFormats.ReadDuration("5日", Japanese, out var japanese));
        Assert.Null(TextFormats.ReadDuration("5d", Japanese, out var letter));
        Assert.Equal((5, 5), (japanese, letter));
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDuration("5日", English, out _)?.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("d")]
    [InlineData("5ed")]
    [InlineData("5w")]
    [InlineData("5?")]
    [InlineData("-1")]
    [InlineData("5暦日")]
    public void OtherDurationsAreNotRead(string text)
    {
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDuration(text, Japanese, out _)?.Kind);
    }

    [Fact]
    public void LongDurationsAreOutOfRange()
    {
        Assert.Equal(GanttReasonKind.OutOfRange, TextFormats.ReadDuration("10000", English, out _)?.Kind);
    }

    [Fact]
    public void LagsShowTheSignAndTheUnit()
    {
        Assert.Equal("+3d", TextFormats.Lag(new GanttLag(3), English));
        Assert.Equal("-1ed", TextFormats.Lag(new GanttLag(-1, GanttLagUnit.CalendarDays), English));
        Assert.Equal("+3日", TextFormats.Lag(new GanttLag(3), Japanese));
        Assert.Equal("-1暦日", TextFormats.Lag(new GanttLag(-1, GanttLagUnit.CalendarDays), Japanese));
    }

    [Fact]
    public void PredecessorsAreShownInTheOrderOfTheTable()
    {
        var gantt = Sample();
        gantt.Connect(Link("c", "s"));
        gantt.Connect(Link("a", "s", GanttDependencyType.StartToStart, 2));
        gantt.Connect(Link("g", "s", lag: -1, unit: GanttLagUnit.CalendarDays));
        var snapshot = gantt.Snapshot;

        Assert.Equal("1FS-1ed,2SS+2d,4", TextFormats.Predecessors(snapshot, "s", GanttNumbering.Row, English));
        Assert.Equal("1FS-1暦日,2SS+2日,4", TextFormats.Predecessors(snapshot, "s", GanttNumbering.Row, Japanese));
        Assert.Equal("1FS-1ed,1.1SS+2d,2", TextFormats.Predecessors(snapshot, "s", GanttNumbering.Wbs, English));
        Assert.Equal(string.Empty, TextFormats.Predecessors(snapshot, "c", GanttNumbering.Row, English));
    }

    [Fact]
    public void PredecessorsAreRead()
    {
        var snapshot = Sample().Snapshot;

        Assert.Equal([Link("c", "s")], Read(snapshot, "s", "4", GanttNumbering.Row, English));
        Assert.Equal([Link("a", "s", GanttDependencyType.StartToStart, 2), Link("c", "s")], Read(snapshot, "s", "2ss+2d; 4", GanttNumbering.Row, English));
        Assert.Equal([Link("g", "s", lag: -1, unit: GanttLagUnit.CalendarDays)], Read(snapshot, "s", "1FS-1ed", GanttNumbering.Row, English));
        Assert.Equal([Link("a", "s", GanttDependencyType.FinishToFinish, -1)], Read(snapshot, "s", "1.1FF-1d", GanttNumbering.Wbs, English));
        Assert.Equal([Link("a", "s", GanttDependencyType.StartToStart, 2), Link("c", "s")], Read(snapshot, "s", "2SS+2日、4", GanttNumbering.Row, Japanese));
        Assert.Equal([Link("g", "s", lag: 3, unit: GanttLagUnit.CalendarDays)], Read(snapshot, "s", "1+3暦日", GanttNumbering.Row, Japanese));
        Assert.Equal([Link("a", "s", GanttDependencyType.StartToStart, 2), Link("c", "s")], Read(snapshot, "s", "２ＳＳ＋２日、４", GanttNumbering.Row, Japanese));
        Assert.Equal([Link("g", "s", lag: -1, unit: GanttLagUnit.CalendarDays)], Read(snapshot, "s", "１ＦＳー１暦日", GanttNumbering.Row, Japanese));
        Assert.Empty(Read(snapshot, "s", " ", GanttNumbering.Row, English));
    }

    [Theory]
    [InlineData("s", "9", GanttReasonKind.MissingTask, "9")]
    [InlineData("s", "5", GanttReasonKind.SelfOrFamily, "5")]
    [InlineData("a", "1", GanttReasonKind.SelfOrFamily, "1")]
    [InlineData("g", "2", GanttReasonKind.SelfOrFamily, "2")]
    [InlineData("s", "4,4", GanttReasonKind.Duplicate, "4")]
    [InlineData("g", "4FF", GanttReasonKind.GroupSuccessor, "4FF")]
    [InlineData("s", "4+10000d", GanttReasonKind.OutOfRange, "4+10000d")]
    [InlineData("s", "4XX", GanttReasonKind.Unreadable, "4XX")]
    [InlineData("s", "x", GanttReasonKind.Unreadable, "x")]
    [InlineData("s", "4+d", GanttReasonKind.Unreadable, "4+d")]
    [InlineData("s", "4+3w", GanttReasonKind.Unreadable, "4+3w")]
    [InlineData("s", "1.1", GanttReasonKind.Unreadable, "1.1")]
    public void PredecessorsThatBreakTheRulesAreRefused(string taskId, string text, GanttReasonKind kind, string argument)
    {
        var (dependencies, reason) = TextFormats.ReadPredecessors(Sample().Snapshot, taskId, text, GanttNumbering.Row, English);

        Assert.Empty(dependencies);
        Assert.Equal(kind, reason?.Kind);
        Assert.Equal([argument], reason?.Arguments ?? []);
    }

    [Fact]
    public void PredecessorsThatMakeACycleAreRefused()
    {
        var gantt = Sample();
        gantt.Connect(Link("c", "s"));

        var (dependencies, reason) = TextFormats.ReadPredecessors(gantt.Snapshot, "c", "5", GanttNumbering.Row, English);

        Assert.Empty(dependencies);
        Assert.Equal(GanttReasonKind.Cycle, reason?.Kind);
    }

    [Theory]
    [InlineData(2026, 12, 20, 1, 5, "2027-01-05")]
    [InlineData(2026, 1, 10, 12, 28, "2025-12-28")]
    [InlineData(2026, 6, 15, 6, 20, "2026-06-20")]
    [InlineData(2027, 12, 1, 2, 29, "2028-02-29")]
    public void YearsLeftOutAreTheNearest(int year, int month, int day, int readMonth, int readDay, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), TextReading.NearestYear(readMonth, readDay, new DateOnly(year, month, day)));
    }

    [Fact]
    public void DaysThatNoNearYearHasAreNotRead()
    {
        Assert.Null(TextReading.NearestYear(2, 29, new DateOnly(2026, 3, 1)));
        Assert.Null(TextReading.NearestYear(13, 1, new DateOnly(2026, 3, 1)));
    }

    private static Gantt Sample() =>
        Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(4), "g"), Task("c", Nov(2), Nov(2)), Task("s", Nov(20), Nov(20)));

    private static ImmutableArray<GanttDependency> Read(GanttSnapshot snapshot, string taskId, string text, GanttNumbering numbering, GanttLanguage language)
    {
        var (dependencies, reason) = TextFormats.ReadPredecessors(snapshot, taskId, text, numbering, language);
        Assert.Null(reason);
        return dependencies;
    }
}
