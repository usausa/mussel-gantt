namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class BackwardScheduleTests
{
    [Fact]
    public void PredecessorsArePulledOnlyWhenTheDependencyBreaks()
    {
        var gantt = Backward(Task("a", Nov(9), Nov(11)), Task("b", Nov(12), Nov(13)));
        gantt.Connect(Link("a", "b"));

        gantt.SetStart("b", S(Nov(17)));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));

        gantt.SetStart("b", S(Nov(10)));
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, 1, 6, 10)]
    [InlineData(GanttDependencyType.StartToStart, 1, 11, 13)]
    [InlineData(GanttDependencyType.FinishToFinish, 1, 10, 12)]
    [InlineData(GanttDependencyType.StartToFinish, 1, 13, 17)]
    public void EveryTypePullsThePredecessor(GanttDependencyType type, int lag, int start, int finish)
    {
        var gantt = Backward(Task("a", Nov(18), Nov(20)), Task("b", Nov(12), Nov(13)));

        gantt.Connect(Link("a", "b", type, lag));

        Assert.Equal((Nov(start), Nov(finish)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void ChainsAndGroupsArePulledTogether()
    {
        var gantt = Backward(Task("a", Nov(2), Nov(3)), Task("g", Nov(4), Nov(6)));
        gantt.Add(Task("x", Nov(4), Nov(5), "g"));
        gantt.Add(Task("y", Nov(9), Nov(10), "g"));
        gantt.Add(Task("b", Nov(11), Nov(11)));
        gantt.Connect(Link("a", "x"));
        gantt.Connect(Link("g", "b"));

        gantt.SetStart("b", S(Nov(5)));

        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "x"));
        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "y"));
        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "g"));
        Assert.Equal((Day(10, 30), Nov(2)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void ChangingTheDurationMovesTheStart()
    {
        var gantt = Backward(Task("a", Nov(9), Nov(11)), Task("b", Nov(12), Nov(13)), Task("c", Nov(9), Nov(11)) with { Progress = 50 }, Task("d", Nov(9), Nov(11)) with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Connect(Link("a", "b"));

        gantt.SetDuration("b", 4);
        gantt.SetDuration("c", 2);
        gantt.SetDuration("d", 2);

        Assert.Equal((Nov(10), Nov(13)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "d"));

        gantt.SetWorkingTime("b", TimeSpan.FromHours(8));
        Assert.Equal((Nov(13), Nov(13)), DatesOf(gantt, "b"));
    }

    [Fact]
    public void ConstraintsAreStrongerThanTheSuccessors()
    {
        var gantt = Backward(
            Task("a", Nov(9), Nov(10)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) },
            Task("m", Nov(9), Nov(10)) with { Mode = GanttTaskMode.Manual },
            Task("b", Nov(12), Nov(13)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("m", "b"));

        gantt.SetStart("b", S(Nov(10)));

        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "m"));
        Assert.Equal(["a", "m"], gantt.Snapshot.Violations.Select(static x => x.Dependency!.PredecessorId));
    }

    [Fact]
    public void AsLateAsPossibleTasksStayAtTheirSuccessors()
    {
        var gantt = Backward(Late("a", Nov(2), Nov(3)), Task("b", Nov(12), Nov(13)));

        gantt.Connect(Link("a", "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "a"));

        gantt.SetStart("b", S(Nov(17)));
        Assert.Equal((Nov(13), Nov(16)), DatesOf(gantt, "a"));
        Assert.Equal(GanttReasonKind.FinishFixedByMode, Refusal(() => gantt.Shift("a", -1)));
    }

    [Fact]
    public void AsSoonAsPossibleTasksGiveWayToTheirSuccessors()
    {
        var gantt = Backward(Task("a", Nov(9), Nov(10)), Task("b", Nov(16), Nov(17)) with { Mode = GanttTaskMode.AsSoonAsPossible }, Task("c", Nov(19), Nov(20)));

        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "b"));

        gantt.SetStart("c", S(Nov(12)));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "a"));

        gantt.SetStart("a", S(Nov(4)));
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "b"));
    }

    [Fact]
    public void ChangingTheDirectionIsWrittenRaisedAndUndone()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(5), Nov(6)), Late("late", Nov(2), Nov(2)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("late", "b"));
        gantt.ClearHistory();
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);
        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);

        Assert.True(Assert.Single(events).SchedulingDirectionChanged);
        Assert.Equal(GanttSchedulingDirection.Backward, gantt.Snapshot.SchedulingDirection);

        gantt.SetStart("b", S(Nov(4)));
        Assert.Equal((Day(10, 30), Nov(3)), DatesOf(gantt, "a"));
        gantt.Undo();
        gantt.Undo();
        Assert.Equal(GanttSchedulingDirection.Forward, gantt.Snapshot.SchedulingDirection);
        Assert.Equal((Nov(2), Nov(4)), DatesOf(gantt, "a"));
        Assert.True(events[^1].SchedulingDirectionChanged);

        gantt.Redo();
        Assert.Equal(GanttSchedulingDirection.Backward, gantt.Snapshot.SchedulingDirection);
        Assert.Throws<GanttException>(() => gantt.SetSchedulingDirection((GanttSchedulingDirection)5));
    }

    [Fact]
    public void ReasonsAreOnTheSideOfTheSuccessors()
    {
        var gantt = Backward(Task("a", Nov(9), Nov(11)), Task("b", Nov(12), Nov(13)), Task("free", Nov(2), Nov(2)));
        gantt.Connect(Link("a", "b"));

        Assert.Equal(
            [new GanttScheduleReason("a", GanttScheduleReasonKind.Successor, GanttTaskEnd.Finish, F(Nov(11)), gantt.Snapshot.FindDependency("a", "b"), null, null)],
            gantt.Snapshot.GetScheduleReasons("a"));
        Assert.Equal(GanttScheduleReasonKind.AsPlaced, Assert.Single(gantt.Snapshot.GetScheduleReasons("b")).Kind);
        Assert.Equal(GanttScheduleReasonKind.AsPlaced, Assert.Single(gantt.Snapshot.GetScheduleReasons("free")).Kind);
    }

    [Fact]
    public void EndsOnDaysOffGoBehindTheSuccessorsThatWorkOnThem()
    {
        var saturday = S(Nov(7));
        var gantt = Create(
            Task("a", Nov(2), Nov(7)),
            Task("b", Nov(7), Nov(9)) with { Start = saturday.AddHours(4) },
            Task("s", Nov(7), Nov(7)) with { CalendarId = "sixDays" });
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "sixDays", WeekDays = Off(DayOfWeek.Sunday) }], GanttCalendar.Default.Id);
        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);

        gantt.Connect(Link("a", "s"));
        gantt.Connect(Link("b", "s", GanttDependencyType.StartToStart));

        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "a"));
        Assert.InRange(gantt.Snapshot.Find("b")!.Start, DateTime.MinValue, saturday);
        Assert.Equal((Nov(7), Nov(7)), DatesOf(gantt, "s"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void LowerBoundsOfTasksAsSoonAsPossibleKeepTheirPredecessors()
    {
        var gantt = Backward(
            Task("p", Nov(6), Nov(6)),
            Task("a", Nov(9), Nov(10)) with { Mode = GanttTaskMode.AsSoonAsPossible, Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) },
            Task("s", Nov(5), Nov(5)));
        gantt.Connect(Link("p", "a"));

        gantt.Connect(Link("a", "s"));

        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(6), Nov(6)), DatesOf(gantt, "p"));
        Assert.Equal("s", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Theory]
    [InlineData(11, 12, 6, 9)]
    [InlineData(10, 11, 9, 10)]
    [InlineData(9, 10, 9, 10)]
    public void TasksMovedEarlierByAPredecessorPullTheirOtherPredecessorsAfterLoading(int start, int finish, int pulledStart, int pulledFinish)
    {
        var gantt = Loaded(Task("c", Nov(9), Nov(10)), Early("b", Nov(start), Nov(finish)), GanttDependencyType.FinishToStart);

        gantt.Shift("x", -1);

        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "x"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(pulledStart), Nov(pulledFinish)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void DisconnectedTasksPullTheirOtherPredecessorsAfterLoading()
    {
        var gantt = Loaded(Task("c", Nov(9), Nov(10)), Early("b", Nov(11), Nov(12)), GanttDependencyType.FinishToStart);

        gantt.Disconnect("x", "b");

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "c"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void PredecessorsPulledByATaskMovedAfterLoadingMatchTheWholeCalculation()
    {
        var gantt = Loaded(Task("c", Nov(11), Nov(12)), Early("b", Nov(11), Nov(12)), GanttDependencyType.FinishToFinish);
        Assert.Equal(["a"], gantt.Snapshot.Violations.Select(static x => x.TaskId));

        gantt.Shift("x", -1);

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "c"));
        Assert.Empty(gantt.Snapshot.Violations);
        var tasks = gantt.Snapshot.Tasks;
        gantt.Reschedule();
        Assert.Equal(tasks, gantt.Snapshot.Tasks);
    }

    [Fact]
    public void TasksThatMoveWithinTheirPredecessorsLeaveOtherViolationsAfterLoading()
    {
        var plan = Unscheduled(
            [Task("x", Nov(4), Nov(5)), Task("d", Nov(9), Nov(10)), Early("c", Nov(9), Nov(10)), Early("b", Nov(12), Nov(12))],
            [Link("d", "c"), Link("c", "b"), Link("x", "b")]);
        var gantt = new Gantt();
        gantt.LoadJson(WithDirection(plan.Snapshot, GanttSchedulingDirection.Backward).ToJson());

        gantt.Shift("x", -1);

        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
        Assert.Equal(["c"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    private static Gantt Loaded(GanttTask predecessor, GanttTask early, GanttDependencyType type)
    {
        var plan = Unscheduled(
            [Task("x", Nov(4), Nov(5)), predecessor, early, Task("a", Nov(12), Nov(13))],
            [Link("x", "b"), Link("c", "b", type), Link("b", "a")]);
        var gantt = new Gantt();
        gantt.LoadJson(WithDirection(plan.Snapshot, GanttSchedulingDirection.Backward).ToJson());
        return gantt;
    }

    private static Gantt WithDirection(GanttSnapshot snapshot, GanttSchedulingDirection direction)
    {
        var editor = new SnapshotEditor(snapshot, null) { Patching = true };
        editor.SetSchedulingDirection(direction);
        editor.Complete();
        return new Gantt(editor.Build(1));
    }

    private static GanttTask Early(string id, DateOnly start, DateOnly finish) =>
        Task(id, start, finish) with { Mode = GanttTaskMode.AsSoonAsPossible };

    private static GanttTask Late(string id, DateOnly start, DateOnly finish) =>
        Task(id, start, finish) with { Mode = GanttTaskMode.AsLateAsPossible };

    private static GanttReasonKind? Refusal(Action action) => Assert.Throws<GanttException>(action).Reason?.Kind;

    private static Gantt Backward(params GanttTask[] tasks)
    {
        var gantt = Create(tasks);
        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);
        gantt.ClearHistory();
        return gantt;
    }
}
