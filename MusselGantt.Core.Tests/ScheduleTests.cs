namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ScheduleTests
{
    [Fact]
    public void ManualTasksStayAndShowViolations()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual });

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal("s", violation.TaskId);
        Assert.Equal(GanttTaskEnd.Start, violation.End);
        Assert.Equal(Nov(5), violation.Required);
    }

    [Fact]
    public void StartedTasksStay()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Progress = 10 });

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
        Assert.Single(gantt.Snapshot.GetTaskViolations("s"));
    }

    [Fact]
    public void TasksAreNotPulledEarlier()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(10), Nov(11)));

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ChainsArePushedInOneChange()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(4)), Task("c", Nov(5), Nov(6)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.SetFinish("a", Nov(5));

        var e = Assert.Single(events);
        Assert.Equal(["a", "b", "c"], e.UpdatedTasks.Order(StringComparer.Ordinal));
        Assert.Equal((Nov(6), Nov(6)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
    }

    [Fact]
    public void TasksWrittenTooEarlyGoToTheEarliestAllowedDay()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(5), Nov(6)));
        gantt.Connect(Link("p", "s"));

        gantt.SetStart("s", Nov(2));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void GroupsPushTheirSuccessorsWhenChildrenMove()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("s", Nov(4), Nov(4)));
        gantt.Connect(Link("g", "s"));

        gantt.SetFinish("a", Nov(5));

        Assert.Equal((Nov(2), Nov(5)), DatesOf(gantt, "g"));
        Assert.Equal((Nov(6), Nov(6)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ManualTasksJoinWhenTheyBecomeAuto()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual }, Task("q", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "s"));
        gantt.Connect(Link("p", "q"));

        gantt.Replace(gantt.Find("s")! with { Mode = GanttTaskMode.Auto });

        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "q"));
        Assert.Equal("q", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void AutoTasksKeepTheirDatesWhenTheyBecomeManual()
    {
        var gantt = Create(Task("s", Nov(3), Nov(3)));

        gantt.Replace(gantt.Find("s")! with { Mode = GanttTaskMode.Manual });

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ReschedulingMovesEveryMovableTask()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)), Task("m", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual }], [Link("p", "s"), Link("p", "m")]);
        Assert.Equal(2, gantt.Snapshot.Violations.Length);

        gantt.Reschedule();

        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
        Assert.Equal("m", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void GroupsSpanTheirDescendants()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(4), "g"), Task("b", Nov(9), Nov(9), "g") with { Mode = GanttTaskMode.Manual }, Milestone("m", Nov(12), "g"));

        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "g"));
    }

    [Fact]
    public void GroupProgressIsWeightedByDuration()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g") with { Progress = 50 }, Task("b", Nov(4), Nov(9), "g") with { Progress = 25 });

        Assert.Equal(33, gantt.Find("g")!.Progress);
        Assert.Equal(33, gantt.Snapshot.Progress);
    }

    [Fact]
    public void GroupsAreNotDoneUntilEveryTaskIsDone()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g") with { Progress = 99 }, Task("b", Nov(3), Nov(3), "g") with { Progress = 100 });

        Assert.Equal(99, gantt.Find("g")!.Progress);
    }

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(100, 0, 0)]
    public void GroupsOfMilestonesAreDoneOnlyWhenAllAre(int first, int second, int expected)
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Milestone("a", Nov(2), "g") with { Progress = first }, Milestone("b", Nov(3), "g") with { Progress = second });

        Assert.Equal(expected, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void NestedGroupsAggregate()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("h", Nov(2), Nov(2), "g"), Task("a", Nov(3), Nov(4), "h"), Task("b", Nov(10), Nov(11), "g"));

        gantt.SetFinish("a", Nov(12));

        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "h"));
        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "g"));
    }

    [Fact]
    public void GroupsWithoutChildrenKeepTheirLastValues()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(5), "g") with { Progress = 40 });

        gantt.Delete(["a"]);

        var group = gantt.Find("g")!;
        Assert.Equal((Nov(3), Nov(5), 40), (group.Start, group.Finish, group.Progress));
        gantt.SetProgress("g", 50);
        Assert.Equal(50, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void ShiftingGroupsMovesEveryDescendant()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(5), Nov(6), "g") with { Mode = GanttTaskMode.Manual, Progress = 30 }, Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("g", "s"));

        gantt.Shift("g", 2);

        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ChangingTheCalendarKeepsDurationsOfAutoTasks()
    {
        var gantt = Create(Task("a", Nov(2), Nov(6)), Task("m", Nov(2), Nov(6)) with { Mode = GanttTaskMode.Manual }, Milestone("x", Nov(4)), Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("a", "s"));

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(4), Kind = GanttDayKind.NonWorking }] });

        Assert.Equal((Nov(2), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "m"));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "x"));
        Assert.Equal((Nov(10), Nov(10)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void CyclesAreRejected()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("c", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a", GanttDependencyType.StartToStart)));
        Assert.Equal(2, gantt.Snapshot.Dependencies.Length);
    }

    [Fact]
    public void CyclesThroughGroupsAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("h", Nov(3), Nov(3)), Task("b", Nov(3), Nov(3), "h"));
        gantt.Connect(Link("g", "h"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a")));
    }

    [Fact]
    public void MovesThatMakeCyclesAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("x", Nov(3), Nov(3)), Task("y", Nov(4), Nov(4)));
        gantt.Connect(Link("g", "x"));
        gantt.Connect(Link("x", "y"));
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.Move("y", "g"));
        Assert.Same(before, gantt.Snapshot);
    }

    [Fact]
    public void DependenciesBetweenAncestorsAndDescendantsAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("x", Nov(3), Nov(3)));
        gantt.Connect(Link("x", "a"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("g", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "g")));
        Assert.Throws<GanttException>(() => gantt.Move("g", "x"));
    }

    [Fact]
    public void OnlyOneDependencyLinksTwoTasks()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));
        gantt.Connect(Link("a", "b"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "b", GanttDependencyType.StartToStart)));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "a")));
    }

    [Fact]
    public void PredecessorsAreReplacedTogether()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)), Task("s", Nov(2), Nov(2)));
        gantt.Connect(Link("a", "s"));
        gantt.Connect(Link("b", "s"));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.SetPredecessors("s", [Link("b", "s", GanttDependencyType.StartToStart), Link("c", "s")]);

        var e = Assert.Single(events);
        Assert.Equal([new GanttDependencyKey("a", "s")], e.DeletedDependencies);
        Assert.Equal([new GanttDependencyKey("c", "s")], e.AddedDependencies);
        Assert.Equal(GanttChangeParts.Type, e.GetDependencyChanges(new GanttDependencyKey("b", "s")));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ViolationsOfGroupSuccessorsAreFoundForEachDescendant()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(4)), Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(3), "g"), Task("b", Nov(9), Nov(9), "g")], [Link("p", "g")]);

        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal("a", violation.TaskId);
        Assert.Equal(new GanttDependencyKey("p", "g"), violation.Dependency!.Key);
    }

    [Fact]
    public void ViolationsOfOneTaskMatchTheWholeList()
    {
        var gantt = Unscheduled(
            [
                Task("p", Nov(2), Nov(6)),
                Task("q", Nov(2), Nov(9)),
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(3), Nov(3), "g") with { Mode = GanttTaskMode.Manual },
                Task("h", Nov(3), Nov(3), "g"),
                Task("b", Nov(4), Nov(4), "h") with { Mode = GanttTaskMode.Manual },
                Task("c", Nov(20), Nov(20), "h"),
                Task("s", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }
            ],
            [Link("p", "g"), Link("q", "h", GanttDependencyType.StartToStart, 3), Link("p", "b"), Link("q", "s", GanttDependencyType.FinishToFinish), Link("a", "s")]);
        var snapshot = gantt.Snapshot;

        foreach (var task in snapshot.Tasks)
        {
            Assert.Equal([.. snapshot.Violations.Where(x => x.TaskId == task.Id)], snapshot.GetTaskViolations(task.Id));
        }

        foreach (var dependency in snapshot.Dependencies)
        {
            Assert.Equal(snapshot.Violations.Any(x => x.Dependency?.Key == dependency.Key), snapshot.IsViolated(dependency.Key));
        }

        Assert.Equal(["a:pg", "b:pb", "b:pg", "b:qh", "s:as", "s:qs"], snapshot.Violations.Select(static x => $"{x.TaskId}:{x.Dependency!.PredecessorId}{x.Dependency.SuccessorId}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FinishBoundViolationsPointToTheFinish()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(6)), Task("s", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }], [Link("p", "s", GanttDependencyType.FinishToFinish)]);

        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal(GanttTaskEnd.Finish, violation.End);
        Assert.Equal(Nov(6), violation.Required);
    }
}
