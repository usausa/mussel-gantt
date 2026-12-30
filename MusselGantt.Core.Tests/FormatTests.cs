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

    [Fact]
    public void DateTimesShowTheClockAndAnEndAtMidnightIsTheEndOfTheDayBefore()
    {
        Assert.Equal("Mon 11/2/2026 8:00", TextFormats.DateTimeWithDay(Nov(2).ToDateTime(new TimeOnly(8, 0)), false, English));
        Assert.Equal("Mon 11/2/2026 24:00", TextFormats.DateTimeWithDay(Nov(3).ToDateTime(TimeOnly.MinValue), true, English));
        Assert.Equal("Tue 11/3/2026 0:00", TextFormats.DateTimeWithDay(Nov(3).ToDateTime(TimeOnly.MinValue), false, English));
        Assert.Equal("11/2/2026 24:00", TextFormats.EditDateTime(Nov(3).ToDateTime(TimeOnly.MinValue), true, English));
        Assert.Equal(("17:30", "24:00", "0:00"), (TextFormats.ClockText(Nov(2).ToDateTime(new TimeOnly(17, 30)), true), TextFormats.ClockText(Nov(3).ToDateTime(TimeOnly.MinValue), true), TextFormats.ClockText(Nov(3).ToDateTime(TimeOnly.MinValue), false)));
    }

    [Theory]
    [InlineData("ja-JP", 8, 0, false)]
    [InlineData("ja-JP", 0, 0, true)]
    [InlineData("en-US", 13, 45, false)]
    [InlineData("de-DE", 0, 0, true)]
    public void EditedDateTimesReadBackToTheSameTime(string culture, int hour, int minute, bool end)
    {
        var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo(culture));
        var time = Nov(5).ToDateTime(new TimeOnly(hour, minute));

        Assert.Null(TextFormats.ReadDateTime(TextFormats.EditDateTime(time, end, language), language, Nov(1), out var date, out var clock));
        Assert.Equal(time, date.ToDateTime(TimeOnly.MinValue).Add(clock!.Value));
    }

    [Theory]
    [InlineData("ja-JP", "MM/dd")]
    [InlineData("en-US", "M/d")]
    [InlineData("en-GB", "dd/MM")]
    [InlineData("de-DE", "dd.MM")]
    [InlineData("bg-BG", "d.MM")]
    [InlineData("hr-HR", "dd. MM.")]
    public void MonthDayPatternsDropTheYear(string culture, string expected)
    {
        Assert.Equal(expected, DateTexts.MonthDayPattern(CultureInfo.GetCultureInfo(culture)));
    }

    [Fact]
    public void AMonthAndDayPatternKeepsTheMonthAndDayAfterTheTextOfTheYear()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = "yyyy 'y' d.M";

        Assert.Equal("'y' d.M", DateTexts.MonthDayPattern(culture));
    }

    [Theory]
    [InlineData("Su Mo Tu We Th Fr Sa", "S M T W T F S")]
    [InlineData("周日 周一 周二 周三 周四 周五 周六", "日 一 二 三 四 五 六")]
    [InlineData("dg. dl. dt. dc. dj. dv. ds.", "g l t c j v s")]
    [InlineData("CN T2 T3 T4 T5 T6 T7", "C T T T T T T")]
    [InlineData("ab1 ab2 ab3 ab4 ab5 ab6 ab7", "1 2 3 4 5 6 7")]
    [InlineData("ab ab ab ab ab ab ab", "b b b b b b b")]
    [InlineData("a ab ac ad ae af ag", "a a a a a a a")]
    [InlineData("      ", "      ")]
    public void WeekdayInitialsLeaveOutTheHeadThatAllTheNamesShare(string names, string expected)
    {
        var culture = new CultureInfo("en-US") { DateTimeFormat = { ShortestDayNames = names.Split(' ') } };

        Assert.Equal(expected, String.Join(' ', DateTexts.WeekdayInitials(culture)));
        Assert.Equal(names, String.Join(' ', culture.DateTimeFormat.ShortestDayNames));
    }

    [Fact]
    public void TimeLabelsFollowTheFormatsOfTheLanguage()
    {
        Assert.Equal(["2026年", "2026年度", "2026年11月", "11月", "第4四半期", "48週 11/23"], Labels(Japanese));
        Assert.Equal(["2026", "FY2026", "Nov 2026", "Nov", "Q4", "W48 11/23"], Labels(English));

        static string[] Labels(GanttLanguage language) =>
            [.. new[] { language.YearFormat, language.FiscalYearFormat, language.YearMonthFormat, language.MonthFormat, language.QuarterFormat, language.WeekFormat }.Select(x => TextFormats.TimeLabel(x, language, 2026, 11, 4, 48, Nov(23)))];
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
        gantt.Replace(gantt.Find("t")! with { Assignments = [new("a"), new("b")] });

        Assert.Equal("Aoki,Baba", TextFormats.Resources(gantt.Snapshot, gantt.Find("t")!, English));
    }

    [Fact]
    public void UnitsOtherThanAHundredFollowTheResourceName()
    {
        var gantt = Create(Task("t", Nov(2), Nov(3)));
        gantt.Add(new GanttResource { Id = "a", Name = "Aoki" });
        gantt.Add(new GanttResource { Id = "b", Name = "Baba" });
        gantt.Add(new GanttResource { Id = "c", Name = "Chiba" });
        gantt.Replace(gantt.Find("t")! with { Assignments = [new("a", 50), new("b"), new("c", 0)] });

        Assert.Equal("Aoki[50%],Baba,Chiba[0%]", TextFormats.Resources(gantt.Snapshot, gantt.Find("t")!, English));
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
    public void DurationsAreRead(string text, double expected)
    {
        Assert.Null(TextFormats.ReadDuration(text, English, GanttDurationUnit.WorkingDays, out var days, out var unit));
        Assert.Equal((expected, GanttDurationUnit.WorkingDays), (days, unit));
    }

    [Fact]
    public void UnitsOfTheLanguageAreReadBesideD()
    {
        Assert.Null(TextFormats.ReadDuration("5日", Japanese, GanttDurationUnit.WorkingDays, out var japanese, out _));
        Assert.Null(TextFormats.ReadDuration("5d", Japanese, GanttDurationUnit.WorkingDays, out var letter, out _));
        Assert.Equal((5.0, 5.0), (japanese, letter));
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDuration("5日", English, GanttDurationUnit.WorkingDays, out _, out _)?.Kind);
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
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDuration(text, Japanese, GanttDurationUnit.WorkingDays, out _, out _)?.Kind);
    }

    [Fact]
    public void LongDurationsAreOutOfRange()
    {
        Assert.Equal(GanttReasonKind.OutOfRange, TextFormats.ReadDuration("10000", English, GanttDurationUnit.WorkingDays, out _, out _)?.Kind);
    }

    [Fact]
    public void DurationsInHoursKeepTheUnit()
    {
        Assert.Null(TextFormats.ReadDuration("6h", English, GanttDurationUnit.WorkingDays, out var value, out var unit));
        Assert.Equal((6.0, GanttDurationUnit.WorkingHours), (value, unit));
    }

    [Theory]
    [InlineData("239976h", null)]
    [InlineData("239977h", GanttReasonKind.OutOfRange)]
    [InlineData("14398560m", null)]
    [InlineData("14398561m", GanttReasonKind.OutOfRange)]
    public void DurationsInHoursAndMinutesHaveTheLimitOfTheDays(string text, GanttReasonKind? expected)
    {
        Assert.Equal(expected, TextFormats.ReadDuration(text, English, GanttDurationUnit.WorkingDays, out _, out _)?.Kind);
    }

    [Theory]
    [InlineData("+239976h", null)]
    [InlineData("+239977h", GanttReasonKind.OutOfRange)]
    [InlineData("-14398560m", null)]
    [InlineData("-14398561m", GanttReasonKind.OutOfRange)]
    public void LagsInHoursAndMinutesHaveTheLimitOfTheDays(string text, GanttReasonKind? expected)
    {
        Assert.Equal(expected, TextFormats.ReadLag(text, English, out _)?.Kind);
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
    [InlineData("s", "4+3y", GanttReasonKind.Unreadable, "4+3y")]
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
