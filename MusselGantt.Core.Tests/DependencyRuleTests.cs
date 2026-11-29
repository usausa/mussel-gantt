namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class DependencyRuleTests
{
    private static readonly DateOnly Early = Day(10, 26);

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, 0, GanttLagUnit.WorkingDays, 5, 6)]
    [InlineData(GanttDependencyType.FinishToStart, 2, GanttLagUnit.WorkingDays, 9, 10)]
    [InlineData(GanttDependencyType.FinishToStart, -1, GanttLagUnit.WorkingDays, 4, 5)]
    [InlineData(GanttDependencyType.FinishToStart, 1, GanttLagUnit.CalendarDays, 6, 9)]
    [InlineData(GanttDependencyType.FinishToStart, 3, GanttLagUnit.CalendarDays, 9, 10)]
    [InlineData(GanttDependencyType.StartToStart, 0, GanttLagUnit.WorkingDays, 2, 3)]
    [InlineData(GanttDependencyType.StartToStart, 1, GanttLagUnit.WorkingDays, 3, 4)]
    [InlineData(GanttDependencyType.FinishToFinish, 0, GanttLagUnit.WorkingDays, 3, 4)]
    [InlineData(GanttDependencyType.FinishToFinish, 2, GanttLagUnit.WorkingDays, 5, 6)]
    [InlineData(GanttDependencyType.StartToFinish, 3, GanttLagUnit.WorkingDays, 3, 4)]
    public void TasksAreMovedToTheEarliestAllowedDay(GanttDependencyType type, int lag, GanttLagUnit unit, int start, int finish)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Early, Early.AddDays(1)));

        gantt.Connect(Link("p", "s", type, lag, unit));

        Assert.Equal((Nov(start), Nov(finish)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void StartToFinishEndsBeforeThePredecessorStarts()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Early, Early.AddDays(1)));

        gantt.Connect(Link("p", "s", GanttDependencyType.StartToFinish));

        Assert.Equal((Day(10, 29), Day(10, 30)), DatesOf(gantt, "s"));
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, 0, 4)]
    [InlineData(GanttDependencyType.FinishToStart, 1, 5)]
    [InlineData(GanttDependencyType.StartToStart, 0, 2)]
    [InlineData(GanttDependencyType.FinishToFinish, 0, 4)]
    [InlineData(GanttDependencyType.StartToFinish, 0, 2)]
    public void MilestonesFollowOnTheDayOfThePredecessor(GanttDependencyType type, int lag, int expected)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Milestone("m", Early));

        gantt.Connect(Link("p", "m", type, lag));

        Assert.Equal((Nov(expected), Nov(expected)), DatesOf(gantt, "m"));
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, 5, 6)]
    [InlineData(GanttDependencyType.StartToStart, 5, 6)]
    [InlineData(GanttDependencyType.FinishToFinish, 3, 4)]
    [InlineData(GanttDependencyType.StartToFinish, 3, 4)]
    public void MilestonesLeadAtTheEndOfTheirDay(GanttDependencyType type, int start, int finish)
    {
        var gantt = Create(Milestone("m", Nov(4)), Task("s", Early, Early.AddDays(1)));

        gantt.Connect(Link("m", "s", type));

        Assert.Equal((Nov(start), Nov(finish)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void MilestonesFollowMilestonesOnTheSameDay()
    {
        var gantt = Create(Milestone("a", Nov(4)), Milestone("b", Early));

        gantt.Connect(Link("a", "b"));

        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "b"));
    }

    [Fact]
    public void TasksOnDaysOffLeadToTheNextWorkingDay()
    {
        var gantt = Create(Task("p", Nov(7), Nov(8)), Task("s", Early, Early));

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void GroupsLeadWithTheirDates()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(6), "g"), Task("s", Early, Early));

        gantt.Connect(Link("g", "s"));

        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void DependenciesOnGroupsApplyToEachDescendant()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("g", Early, Early), Task("c", Early, Early.AddDays(1), "g"), Task("d", Early.AddDays(2), Early.AddDays(2), "g"), Milestone("m", Early, "g"));

        gantt.Connect(Link("p", "g"));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "d"));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "m"));
        Assert.Equal((Nov(4), Nov(6)), DatesOf(gantt, "g"));
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToFinish)]
    [InlineData(GanttDependencyType.StartToFinish)]
    public void GroupsCannotFollowFinishBoundDependencies(GanttDependencyType type)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("g", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2), "g"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("p", "g", type)));
        Assert.Empty(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void FinishBoundSuccessorsCannotGetChildren()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(2), Nov(4)));
        gantt.Connect(Link("p", "s", GanttDependencyType.FinishToFinish));

        Assert.Throws<GanttException>(() => gantt.Add(Task("c", Nov(2), Nov(2), "s")));
        Assert.Null(gantt.Find("c"));
    }

    [Fact]
    public void LagsAreLimited()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(2), Nov(4)));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("p", "s", lag: 10000)));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("p", "s", lag: -10000)));
        gantt.Connect(Link("p", "s", lag: -9999));
        Assert.Single(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void PushingOutOfRangeThrowsWithoutChange()
    {
        var gantt = Create(Task("p", DateOnly.MaxValue.AddDays(-3), DateOnly.MaxValue.AddDays(-3)), Task("s", Nov(2), Nov(2)));
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.Connect(Link("p", "s", lag: 100)));
        Assert.Same(before, gantt.Snapshot);
    }
}
