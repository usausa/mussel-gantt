namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ConstraintScheduleTests
{
    private static GanttTask Constrained(string id, DateOnly start, DateOnly finish, GanttConstraintType type, DateOnly date) =>
        Task(id, start, finish) with { Constraint = new GanttConstraint(type, On(type, date)) };

    private static GanttTask Asap(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        Task(id, start, finish, parentId) with { Mode = GanttTaskMode.AsSoonAsPossible };

    private static GanttReasonKind? Refusal(Action action) => Assert.Throws<GanttException>(action).Reason?.Kind;

    [Fact]
    public void StartNoEarlierThanMovesTheTaskAndHoldsEarlierWrites()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));

        gantt.Replace(gantt.Find("a")! with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) });
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));

        gantt.SetStart("a", S(Nov(3)));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));

        gantt.SetStart("a", S(Nov(16)));
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "a"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void LowerBoundsAreCombinedWithDependencies()
    {
        var gantt = Create(
            Task("p", Nov(2), Nov(10)),
            Constrained("s", Nov(2), Nov(2), GanttConstraintType.StartNoEarlierThan, Nov(5)),
            Constrained("f", Nov(2), Nov(3), GanttConstraintType.FinishNoEarlierThan, Nov(17)));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "f"));

        gantt.Connect(Link("p", "s"));
        gantt.Connect(Link("p", "f"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "f"));

        gantt.SetFinish("p", F(Nov(18)));
        Assert.Equal((Nov(19), Nov(19)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(19), Nov(20)), DatesOf(gantt, "f"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Theory]
    [InlineData(GanttConstraintType.StartNoLaterThan, 5)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, 6)]
    public void UpperBoundsStopThePushAndLeaveTheDependencyViolated(GanttConstraintType type, int day)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Constrained("s", Nov(5), Nov(6), type, Nov(day)));
        gantt.Connect(Link("p", "s"));

        gantt.SetFinish("p", F(Nov(6)));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal(new GanttDependencyKey("p", "s"), violation.Dependency!.Key);
        Assert.Equal(S(Nov(9)), violation.Required);
        Assert.Null(violation.Constraint);
    }

    [Theory]
    [InlineData(GanttConstraintType.StartNoLaterThan, 5)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, 6)]
    public void WritesPastUpperBoundsAreHeldBack(GanttConstraintType type, int day)
    {
        var gantt = Create(Constrained("s", Nov(2), Nov(3), type, Nov(day)));

        gantt.SetStart("s", S(Nov(10)));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void MustStartOnHoldsTheStart()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Constrained("s", Nov(2), Nov(4), GanttConstraintType.MustStartOn, Nov(9)));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));

        gantt.Connect(Link("p", "s"));
        gantt.SetFinish("p", F(Nov(10)));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));
        Assert.Equal(new GanttDependencyKey("p", "s"), Assert.Single(gantt.Snapshot.Violations).Dependency!.Key);

        Assert.Equal(GanttReasonKind.FixedByConstraint, Refusal(() => gantt.Shift("s", 1)));
        Assert.Equal(GanttReasonKind.FixedByConstraint, Refusal(() => gantt.SetStart("s", S(Nov(5)))));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));

        gantt.SetFinish("s", F(Nov(12)));
        Assert.Equal((Nov(9), Nov(12)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void MustFinishOnHoldsTheFinish()
    {
        var gantt = Create(Constrained("s", Nov(2), Nov(4), GanttConstraintType.MustFinishOn, Nov(11)));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));

        Assert.Equal(GanttReasonKind.FixedByConstraint, Refusal(() => gantt.SetFinish("s", F(Nov(12)))));
        Assert.Equal(GanttReasonKind.FixedByConstraint, Refusal(() => gantt.SetStart("s", S(Nov(10)))));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));

        gantt.SetDates("s", S(Nov(10)), F(Nov(11)));
        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void FixedTasksMoveWithTheirConstraints()
    {
        var gantt = Create(Constrained("s", Nov(9), Nov(11), GanttConstraintType.MustStartOn, Nov(9)));

        gantt.Replace(gantt.Find("s")! with { Start = S(Nov(16)), Finish = F(Nov(18)), Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(16))) });
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "s"));

        gantt.Replace(gantt.Find("s")! with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(23))) });
        Assert.Equal((Nov(23), Nov(25)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void AsSoonAsPossibleTasksFollowTheirPredecessorsBack()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Asap("s", Nov(10), Nov(10)));

        gantt.Connect(Link("p", "s"));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));

        gantt.SetFinish("p", F(Nov(3)));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "s"));

        gantt.SetFinish("p", F(Nov(6)));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void AsSoonAsPossibleTasksWithoutBoundsStayWhereTheyAre()
    {
        var gantt = Create(Asap("s", Nov(10), Nov(11)));

        gantt.SetStart("s", S(Nov(16)));

        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void StartsOfAsSoonAsPossibleTasksWithBoundsCannotBeWritten()
    {
        var gantt = Create(
            Task("p", Nov(2), Nov(4)),
            Asap("s", Nov(5), Nov(6)),
            Asap("c", Nov(2), Nov(2)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) });
        gantt.Connect(Link("p", "s"));

        Assert.Equal(GanttReasonKind.FixedByMode, Refusal(() => gantt.Shift("s", 2)));
        Assert.Equal(GanttReasonKind.FixedByMode, Refusal(() => gantt.SetStart("s", S(Nov(3)))));
        Assert.Equal(GanttReasonKind.FixedByMode, Refusal(() => gantt.SetStart("c", S(Nov(11)))));
        gantt.SetFinish("s", F(Nov(9)));

        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "c"));
    }

    [Fact]
    public void GroupsWithChainsOfAsSoonAsPossibleTasksCanBeShifted()
    {
        var gantt = Create(Task("g", Nov(2), Nov(4)));
        gantt.Add(Task("a", Nov(2), Nov(3), "g"));
        gantt.Add(Asap("b", Nov(4), Nov(4), "g"));
        gantt.Connect(Link("a", "b"));

        gantt.Shift("g", 3);

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "b"));
    }

    [Fact]
    public void AsSoonAsPossibleTasksComeBackWhenPredecessorsGo()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("q", Nov(2), Nov(6)), Task("r", Nov(2), Nov(10)), Asap("s", Nov(2), Nov(2)));
        gantt.Connect(Link("p", "s"));
        gantt.Connect(Link("q", "s"));
        gantt.Connect(Link("r", "s"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "s"));

        gantt.Delete(["r"]);
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "s"));

        gantt.Disconnect("q", "s");
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ChangingTheCalendarKeepsDurationsOfAsSoonAsPossibleTasks()
    {
        var gantt = Create(Asap("a", Nov(2), Nov(6)));

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(4), Kind = GanttDayKind.NonWorking }] });

        Assert.Equal((Nov(2), Nov(9)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void ManualAndStartedTasksOnlyShowConstraintViolations()
    {
        var constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9)));
        var gantt = Create(
            Task("m", Nov(2), Nov(4)) with { Mode = GanttTaskMode.Manual, Constraint = constraint },
            Task("d", Nov(2), Nov(4)) with { Progress = 10, Constraint = constraint });

        Assert.Equal((Nov(2), Nov(4)), DatesOf(gantt, "m"));
        Assert.Equal((Nov(2), Nov(4)), DatesOf(gantt, "d"));
        Assert.Equal([new GanttViolation("m", GanttTaskEnd.Start, S(Nov(9)), null, constraint), new GanttViolation("d", GanttTaskEnd.Start, S(Nov(9)), null, constraint)], gantt.Snapshot.Violations);
    }

    [Fact]
    public void ConstraintViolationsFollowDependencyViolations()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(2))) });
        gantt.Connect(Link("p", "s"));

        var violations = gantt.Snapshot.GetTaskViolations("s");

        Assert.Equal([GanttTaskEnd.Start, GanttTaskEnd.Finish], violations.Select(static x => x.End));
        Assert.NotNull(violations[0].Dependency);
        Assert.Equal(new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(2))), violations[1].Constraint);
        Assert.Equal(violations, gantt.Snapshot.Violations.Where(static x => x.TaskId is "s"));
    }

    [Fact]
    public void ConstraintsOfGroupsDoNothing()
    {
        var gantt = Create(Constrained("g", Nov(9), Nov(9), GanttConstraintType.StartNoEarlierThan, Nov(9)));

        gantt.Add(Task("a", Nov(2), Nov(3), "g"));

        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "g"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void ConstraintDatesOnDaysOffCountInWorkingTime()
    {
        var gantt = Create(
            Constrained("snet", Nov(2), Nov(2), GanttConstraintType.StartNoEarlierThan, Nov(7)),
            Constrained("fnet", Nov(2), Nov(3), GanttConstraintType.FinishNoEarlierThan, Nov(8)),
            Constrained("mso", Nov(2), Nov(2), GanttConstraintType.MustStartOn, Nov(8)),
            Constrained("mfo", Nov(2), Nov(3), GanttConstraintType.MustFinishOn, Nov(14)),
            Constrained("snlt", Nov(16), Nov(16), GanttConstraintType.StartNoLaterThan, Nov(7)),
            Constrained("fnlt", Nov(16), Nov(17), GanttConstraintType.FinishNoLaterThan, Nov(8)),
            Milestone("ms", Nov(2)) with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoEarlierThan, F(Nov(7))) },
            Milestone("msmfo", Nov(2)) with { Constraint = new GanttConstraint(GanttConstraintType.MustFinishOn, F(Nov(7))) },
            Milestone("msfnlt", Nov(16)) with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(7))) },
            Milestone("mssnlt", Nov(16)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoLaterThan, At(Nov(8), 10)) });

        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "snet"));
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "fnet"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "mso"));
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "mfo"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "snlt"));
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "fnlt"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "ms"));
        Assert.Equal((F(Nov(6)), F(Nov(6)), F(Nov(6))), (gantt.Find("msmfo")!.Start, gantt.Find("msfnlt")!.Start, gantt.Find("mssnlt")!.Start));
        Assert.Empty(gantt.Snapshot.Violations);
    }
}
