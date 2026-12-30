namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class LagUnitTests
{
    [Theory]
    [InlineData(1, GanttLagUnit.WorkingWeeks, 12)]
    [InlineData(-1, GanttLagUnit.WorkingWeeks, -2)]
    [InlineData(1, GanttLagUnit.WorkingMonths, 33)]
    [InlineData(50, GanttLagUnit.Percent, 9)]
    [InlineData(-50, GanttLagUnit.Percent, 3)]
    [InlineData(25, GanttLagUnit.Percent, 8)]
    public void LagsAreCountedInWorkingDays(int lag, GanttLagUnit unit, int day)
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)) with { Finish = F(Nov(5)) }, Task("b", Day(10, 1), Day(10, 1)));

        gantt.Connect(Link("a", "b", lag: lag, unit: unit));

        Assert.Equal(Nov(1).AddDays(day), DatesOf(gantt, "b").Start);
    }

    [Fact]
    public void WeeksFollowTheProjectCalendar()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(2), Nov(2)));
        gantt.Connect(Link("a", "b", lag: 1, unit: GanttLagUnit.WorkingWeeks));
        Assert.Equal(Nov(10), DatesOf(gantt, "b").Start);

        gantt.SetCalendar(GanttCalendar.Default with { WeekDays = Off(DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday) });
        gantt.SetStart("b", S(Nov(2)));

        Assert.Equal(Nov(10), DatesOf(gantt, "b").Start);
        Assert.Equal(new GanttLag(4), gantt.Snapshot.CalendarIndex.LagOf(new GanttLag(1, GanttLagUnit.WorkingWeeks), gantt.Snapshot.Work, gantt.Find("a")!));
        Assert.Equal(new GanttLag(16), gantt.Snapshot.CalendarIndex.LagOf(new GanttLag(1, GanttLagUnit.WorkingMonths), gantt.Snapshot.Work, gantt.Find("a")!));
    }

    [Fact]
    public void PercentagesFollowTheDurationOfThePredecessor()
    {
        var gantt = Create(Task("a", Nov(2), Nov(5)), Task("b", Nov(2), Nov(2)) with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Connect(Link("a", "b", GanttDependencyType.StartToStart, 50, GanttLagUnit.Percent));
        Assert.Equal(Nov(4), DatesOf(gantt, "b").Start);

        gantt.SetDuration("a", 8);
        Assert.Equal(Nov(6), DatesOf(gantt, "b").Start);

        gantt.SetDuration("a", 2);
        Assert.Equal(Nov(3), DatesOf(gantt, "b").Start);
    }

    [Theory]
    [InlineData("+1w", 1, GanttLagUnit.WorkingWeeks, "en-US")]
    [InlineData("-2mo", -2, GanttLagUnit.WorkingMonths, "en-US")]
    [InlineData("+50%", 50, GanttLagUnit.Percent, "en-US")]
    [InlineData("+1週", 1, GanttLagUnit.WorkingWeeks, "ja-JP")]
    [InlineData("-2か月", -2, GanttLagUnit.WorkingMonths, "ja-JP")]
    [InlineData("+50%", 50, GanttLagUnit.Percent, "ja-JP")]
    public void LagsAreWrittenAndRead(string text, int value, GanttLagUnit unit, string culture)
    {
        var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo(culture));
        var lag = new GanttLag(value, unit);

        Assert.Equal(text, TextFormats.Lag(lag, language));
        Assert.Null(TextFormats.ReadLag(text, language, out var read));
        Assert.Equal(lag, read);
    }

    [Fact]
    public void UnitsDirectionsAndModesGoThroughJson()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(2), Nov(3)) with { Mode = GanttTaskMode.AsLateAsPossible }, Task("c", Nov(2), Nov(3)), Task("d", Nov(2), Nov(3)));
        gantt.Connect(Link("a", "b", lag: 1, unit: GanttLagUnit.WorkingWeeks));
        gantt.Connect(Link("a", "c", lag: 1, unit: GanttLagUnit.WorkingMonths));
        gantt.Connect(Link("a", "d", lag: 25, unit: GanttLagUnit.Percent));
        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);

        var json = gantt.ToJson();
        var loaded = new Gantt();
        var issues = loaded.LoadJson(json);

        Assert.Empty(issues);
        Assert.Contains("\"version\":5,", json, StringComparison.Ordinal);
        Assert.Contains("\"schedulingDirection\":\"backward\"", json, StringComparison.Ordinal);
        Assert.Contains("\"mode\":\"asLateAsPossible\"", json, StringComparison.Ordinal);
        Assert.Contains("\"lag\":1,\"unit\":\"w\"", json, StringComparison.Ordinal);
        Assert.Contains("\"lag\":1,\"unit\":\"mo\"", json, StringComparison.Ordinal);
        Assert.Contains("\"lag\":25,\"unit\":\"%\"", json, StringComparison.Ordinal);
        Assert.True(SnapshotContent.Same(gantt.Snapshot, loaded.Snapshot));
        Assert.Equal(json, loaded.ToJson());
    }
}
