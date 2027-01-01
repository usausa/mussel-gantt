namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class LateModeTests
{
    [Fact]
    public void TasksAreAsLateAsTheirSuccessorsAllow()
    {
        var gantt = Create(Late("a", Nov(2), Nov(3)), Task("b", Nov(12), Nov(13)), Task("c", Nov(10), Nov(10)));

        gantt.Connect(Link("a", "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "a"));

        gantt.Connect(Link("a", "c", lag: 1));
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "a"));

        gantt.SetStart("c", S(Nov(20)));
        gantt.SetStart("b", S(Nov(18)));
        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "a"));

        gantt.Disconnect("a", "b");
        Assert.Equal((Nov(17), Nov(18)), DatesOf(gantt, "a"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Theory]
    [InlineData(GanttConstraintType.StartNoLaterThan, 10, 11)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, 9, 10)]
    public void TasksAreAsLateAsTheirConstraintsAllow(GanttConstraintType type, int start, int finish)
    {
        var gantt = Create(Late("a", Nov(2), Nov(3)) with { Constraint = new GanttConstraint(type, On(type, Nov(10))) });

        Assert.Equal((Nov(start), Nov(finish)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void TasksWithoutAnUpperBoundStayWhereTheyAre()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Late("a", Nov(9), Nov(10)) with { Deadline = F(Nov(20)) }, Task("z", Nov(25), Nov(27)));
        gantt.Connect(Link("p", "a"));

        gantt.SetStart("a", S(Nov(12)));
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "a"));

        gantt.SetFinish("p", F(Nov(12)));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void PredecessorsPushTheSuccessorsWhenThereIsNoRoom()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Late("a", Nov(5), Nov(6)), Task("b", Nov(12), Nov(13)));
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "a"));

        gantt.SetFinish("p", F(Nov(10)));
        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);

        gantt.SetFinish("p", F(Nov(4)));
        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "b"));
    }

    [Fact]
    public void ChainsMoveToTheLateSide()
    {
        var gantt = Create(Task("p", Nov(2), Nov(2)), Late("a", Nov(3), Nov(4)), Late("b", Nov(5), Nov(6)), Task("end", Nov(17), Nov(17)));
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "end"));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "a"));

        gantt.SetDuration("b", 4);
        Assert.Equal((Nov(11), Nov(16)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void ChangingTheDurationKeepsTheFinish()
    {
        var gantt = Create(Late("a", Nov(9), Nov(11)), Late("started", Nov(9), Nov(11)) with { Progress = 10 });

        gantt.SetDuration("a", 2);
        gantt.SetDuration("started", 2);

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "started"));
    }

    [Fact]
    public void FinishesWithBoundsCannotBeWritten()
    {
        var gantt = Create(Late("a", Nov(2), Nov(3)), Task("b", Nov(12), Nov(13)));
        gantt.Connect(Link("a", "b"));

        Assert.Equal(GanttReasonKind.FinishFixedByMode, Refusal(() => gantt.Shift("a", 1)));
        Assert.Equal(GanttReasonKind.FinishFixedByMode, Refusal(() => gantt.SetFinish("a", F(Nov(16)))));
        gantt.SetDates("a", S(Nov(9)), F(Nov(11)));

        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));
    }

    [Theory]
    [InlineData(false, 11)]
    [InlineData(true, 16)]
    public void StartsOfGroupsHoldTheirTasks(bool started, int start)
    {
        var gantt = Create(Task("g", Nov(2), Nov(3)));
        gantt.Add(Late("a", Nov(2), Nov(3), "g"));
        if (started)
        {
            gantt.Add(Task("other", Nov(9), Nov(9), "g"));
        }

        gantt.Add(Task("s", Nov(11), Nov(11)));
        gantt.Add(Task("f", Nov(18), Nov(18)));
        gantt.Connect(Link("g", "f"));

        gantt.Connect(Link("g", "s", GanttDependencyType.StartToStart));

        Assert.Equal(Nov(start), DatesOf(gantt, "a").Start);
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void GroupsHoldTheirTasksAgainWhenTheOtherOneGoes()
    {
        var gantt = Create(Task("g", Nov(2), Nov(3)));
        gantt.Add(Late("a", Nov(2), Nov(3), "g"));
        gantt.Add(Task("other", Nov(9), Nov(9), "g"));
        gantt.Add(Task("s", Nov(11), Nov(11)));
        gantt.Add(Task("f", Nov(18), Nov(18)));
        gantt.Connect(Link("g", "f"));
        gantt.Connect(Link("g", "s", GanttDependencyType.StartToStart));

        gantt.SetStart("other", S(Nov(13)));
        Assert.Equal(Nov(11), DatesOf(gantt, "a").Start);

        gantt.SetStart("other", S(Nov(10)));
        Assert.Equal(Nov(16), DatesOf(gantt, "a").Start);

        gantt.Delete(["other"]);
        Assert.Equal(Nov(11), DatesOf(gantt, "a").Start);
    }

    [Fact]
    public void UpperConstraintsAreStrongerThanThePredecessors()
    {
        var gantt = Create(
            Task("p", Nov(2), Nov(4)),
            Late("a", Nov(5), Nov(6)) with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(6))) },
            Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "s"));

        gantt.SetFinish("p", F(Nov(10)));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "s"));
        Assert.Equal("a", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void SuccessorsOfGroupsFollowWhenTheLastLateTaskChangesItsMode()
    {
        var gantt = Create(Task("g", Nov(2), Nov(3)), Task("s", Nov(12), Nov(12)) with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Add(Late("a", Nov(2), Nov(3), "g") with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(4))) });
        gantt.Connect(Link("g", "s"));
        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "a"));
        Assert.Equal(Nov(12), DatesOf(gantt, "s").Start);

        gantt.Replace(gantt.Find("a")! with { Mode = GanttTaskMode.Auto });

        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "a"));
        Assert.Equal(Nov(5), DatesOf(gantt, "s").Start);
    }

    [Fact]
    public void TasksMovedByASuccessorPushTheirOtherSuccessorsAfterLoading()
    {
        var gantt = Loaded(Late("b", Nov(5), Nov(6)), Task("c", Nov(9), Nov(10)));
        Assert.Equal(["b"], gantt.Snapshot.Violations.Select(static x => x.TaskId));

        gantt.Shift("x", 1);

        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "x"));
        Assert.Empty(gantt.Snapshot.Violations);
        var tasks = gantt.Snapshot.Tasks;
        gantt.Reschedule();
        Assert.Equal(tasks, gantt.Snapshot.Tasks);
    }

    [Fact]
    public void DisconnectedTasksPushTheirOtherSuccessorsAfterLoading()
    {
        var gantt = Loaded(Late("b", Nov(5), Nov(6)), Task("c", Nov(9), Nov(10)));

        gantt.Disconnect("b", "x");

        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "c"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Theory]
    [InlineData(6, 9)]
    [InlineData(10, 11)]
    public void TasksThatDoNotMoveLaterLeaveTheirOtherSuccessorsAfterLoading(int start, int finish)
    {
        var gantt = Loaded(Late("b", Nov(start), Nov(finish)), Task("c", Nov(9), Nov(10)));

        gantt.Shift("x", 1);

        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
        Assert.Equal(["c"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Fact]
    public void TasksThatMoveWithinTheirSuccessorsLeaveOtherViolationsAfterLoading()
    {
        var gantt = new Gantt();
        gantt.LoadJson(
            Unscheduled(
                [Late("b", Nov(3), Nov(3)), Late("c", Nov(5), Nov(9)), Task("d", Nov(4), Nov(5)), Task("x", Nov(9), Nov(10))],
                [Link("b", "c"), Link("c", "d"), Link("b", "x")]).ToJson());

        gantt.Shift("x", 1);

        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "c"));
        Assert.Equal(["d"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Theory]
    [InlineData(GanttTaskMode.Manual, 0)]
    [InlineData(GanttTaskMode.Auto, 50)]
    public void SuccessorsThatDoNotMoveStayAfterLoading(GanttTaskMode mode, int progress)
    {
        var gantt = Loaded(Late("b", Nov(5), Nov(6)), Task("c", Nov(9), Nov(10)) with { Mode = mode, Progress = progress });

        gantt.Shift("x", 1);

        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "x"));
        Assert.Equal(["c"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Theory]
    [InlineData(GanttSchedulingDirection.Forward)]
    [InlineData(GanttSchedulingDirection.Backward)]
    public void TasksWhoseSuccessorsDoNotMoveAreComputedOnce(GanttSchedulingDirection direction)
    {
        var moving = AllocatedByAPush(direction, GanttTaskMode.Auto);

        Assert.InRange(AllocatedByAPush(direction, GanttTaskMode.Manual), 0, moving);
    }

    [Fact]
    public void ReasonsAreOnBothSides()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Late("a", Nov(5), Nov(6)), Task("b", Nov(9), Nov(9)));
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "b"));

        Assert.Equal(
            [
                new GanttScheduleReason("a", GanttScheduleReasonKind.Predecessor, GanttTaskEnd.Start, S(Nov(5)), gantt.Snapshot.FindDependency("p", "a"), null, null),
                new GanttScheduleReason("a", GanttScheduleReasonKind.Successor, GanttTaskEnd.Finish, F(Nov(6)), gantt.Snapshot.FindDependency("a", "b"), null, null)
            ],
            gantt.Snapshot.GetScheduleReasons("a"));

        gantt.SetStart("b", S(Nov(12)));
        Assert.Equal([GanttScheduleReasonKind.Successor], gantt.Snapshot.GetScheduleReasons("a").Select(static x => x.Kind));
    }

    private static Gantt Loaded(GanttTask late, GanttTask successor)
    {
        var gantt = new Gantt();
        gantt.LoadJson(
            Unscheduled(
                [Task("a", Nov(3), Nov(5)), late, successor, Task("x", Nov(12), Nov(13))],
                [Link("a", "b"), Link("b", "c"), Link("b", "x")]).ToJson());
        return gantt;
    }

    private static long AllocatedByAPush(GanttSchedulingDirection direction, GanttTaskMode mode)
    {
        var backward = direction == GanttSchedulingDirection.Backward;
        var middle = backward ? GanttTaskMode.AsSoonAsPossible : GanttTaskMode.AsLateAsPossible;
        var gantt = new Gantt();
        gantt.SetSchedulingDirection(direction);
        gantt.Add(Task("a", Nov(backward ? 11 : 9), Nov(backward ? 11 : 9)));
        for (var i = 0; i < 5; i++)
        {
            gantt.Add(Task($"b{i}", Nov(10), Nov(10)) with { Mode = middle });
            gantt.Add(Task($"c{i}", Nov(backward ? 9 : 11), Nov(backward ? 9 : 11)) with { Mode = mode });
            gantt.Connect(backward ? Link($"b{i}", "a") : Link("a", $"b{i}"));
            gantt.Connect(backward ? Link($"c{i}", $"b{i}") : Link($"b{i}", $"c{i}"));
        }

        var allocated = 0L;
        for (var i = 0; i < 2; i++)
        {
            var edit = new SnapshotEditor(gantt.Snapshot, null);
            var before = GC.GetAllocatedBytesForCurrentThread();
            edit.Shift("a", backward ? -1 : 1);
            edit.Complete();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(mode == GanttTaskMode.Manual ? 5 : 0, edit.Build(1).Violations.Length);
        }

        return allocated;
    }

    private static GanttTask Late(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        Task(id, start, finish, parentId) with { Mode = GanttTaskMode.AsLateAsPossible };

    private static GanttReasonKind? Refusal(Action action) => Assert.Throws<GanttException>(action).Reason?.Kind;
}
