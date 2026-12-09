namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class BaselineTests
{
    [Fact]
    public void VariancesCountWorkingDaysFromTheBaseline()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(9), Nov(13)));
        var baseline = gantt.Snapshot;
        gantt.SetDates("a", S(Nov(5)), F(Nov(10)));
        gantt.SetDates("b", S(Nov(4)), F(Nov(6)));

        var comparison = gantt.Snapshot.CompareWith(baseline);

        Assert.Equal(new GanttVariance(3, 4, 1), comparison.GetVariance("a"));
        Assert.Equal(new GanttVariance(-3, -5, -2), comparison.GetVariance("b"));
        Assert.Equal(-2, comparison.GetVariance("b")!.Value.Duration);
        Assert.Equal((S(Nov(2)), F(Nov(4))), (comparison.GetBaseline("a")!.Start, comparison.GetBaseline("a")!.Finish));
    }

    [Fact]
    public void UnchangedTasksHaveNoVariance()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Milestone("m", Nov(7)));

        var comparison = gantt.Snapshot.CompareWith(gantt.Snapshot);

        Assert.Equal(default(GanttVariance), comparison.GetVariance("a"));
        Assert.Equal(default(GanttVariance), comparison.GetVariance("m"));
    }

    [Fact]
    public void TasksMissingFromEitherVersionHaveNoBaselineOrVariance()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("old", Nov(2), Nov(2)));
        var baseline = gantt.Snapshot;
        gantt.Add(Task("new", Nov(5), Nov(5)));
        gantt.Delete(["old"]);

        var comparison = gantt.Snapshot.CompareWith(baseline);

        Assert.Null(comparison.GetBaseline("new"));
        Assert.Null(comparison.GetVariance("new"));
        Assert.Null(comparison.GetVariance("old"));
        Assert.Null(comparison.GetVariance("none"));
    }

    [Fact]
    public void GroupsCompareTheDatesOfTheirChildren()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Task("b", Nov(5), Nov(6), "g"));
        var baseline = gantt.Snapshot;
        gantt.SetDates("b", S(Nov(5)), F(Nov(10)));

        var comparison = gantt.Snapshot.CompareWith(baseline);

        Assert.Equal(F(Nov(6)), comparison.GetBaseline("g")!.Finish);
        Assert.Equal(new GanttVariance(0, 2, 2), comparison.GetVariance("g"));
    }

    [Fact]
    public void DatesUseTheCurrentCalendarAndDurationsTheirOwn()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var baseline = gantt.Snapshot;
        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking }] });
        gantt.SetFinish("a", F(Nov(5)));

        var variance = gantt.Snapshot.CompareWith(baseline).GetVariance("a");

        Assert.Equal(new GanttVariance(0, 1, 0), variance);
    }

    [Fact]
    public void DeadlinesAreMissedOnlyByLaterFinishes()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)) with { Deadline = F(Nov(5)) },
            Task("a", Nov(2), Nov(4), "g") with { Deadline = F(Nov(4)) },
            Task("b", Nov(2), Nov(6), "g") with { Deadline = F(Nov(5)) },
            Milestone("m", Nov(9)) with { Deadline = F(Nov(6)) },
            Task("c", Nov(2), Nov(30)));

        Assert.Equal(["g", "b", "m"], gantt.Snapshot.GetMissedDeadlines().Select(static x => x.Id));
    }

    [Fact]
    public void DeadlineChangesAreToldAndUndone()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.Replace(gantt.Find("a")! with { Deadline = F(Nov(6)) });
        gantt.Undo();

        Assert.Equal(GanttChangeParts.Deadline, events[0].GetTaskChanges("a"));
        Assert.Null(gantt.Find("a")!.Deadline);
    }

    [Fact]
    public void SkippedDeadlineChangesStayThroughUndo()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        gantt.SetProgress("a", 20);

        gantt.Replace(gantt.Find("a")! with { Deadline = F(Nov(6)) }, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();

        Assert.Equal((0, F(Nov(6))), (gantt.Find("a")!.Progress, gantt.Find("a")!.Deadline));
    }

    [Fact]
    public void KeptVersionsAreWrittenAsJson()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var json = gantt.ToJson();
        var baseline = gantt.Snapshot;

        gantt.SetFinish("a", F(Nov(9)));

        Assert.Equal(json, gantt.ToJson(baseline));
        Assert.NotEqual(json, gantt.ToJson());
    }
}
