namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class PercentLagTests
{
    private static readonly int[] Seeds = [88, 219, 278, 412, 442, 539, 646, 1008, 1053, 1173, 2362, 2382, 3820, 3868, 4121, 4519, 4605];

    public static TheoryData<int, GanttSchedulingDirection, GanttDependencyType> Combinations
    {
        get
        {
            var data = new TheoryData<int, GanttSchedulingDirection, GanttDependencyType>();
            foreach (var percent in new[] { -250, -100, -50, 10, 50, 100, 250, 1000 })
            {
                foreach (var direction in Enum.GetValues<GanttSchedulingDirection>())
                {
                    foreach (var type in Enum.GetValues<GanttDependencyType>())
                    {
                        data.Add(percent, direction, type);
                    }
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void LateTasksInGroupsSettleAtOnce(int percent, GanttSchedulingDirection direction, GanttDependencyType type)
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(4), "g"),
            Task("b", Nov(2), Nov(6), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
            Task("s", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 2)) with { Mode = GanttTaskMode.Manual });
        gantt.SetSchedulingDirection(direction);

        gantt.Connect(Link("g", "s", type, percent, GanttLagUnit.Percent));

        AssertSettled(gantt.Snapshot, $"{percent} {direction} {type}");
        if ((direction == GanttSchedulingDirection.Backward) && (type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish))
        {
            return;
        }

        Assert.Empty(gantt.Snapshot.Violations);
        Assert.Equal((type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish ? percent - 100 : percent) <= -100, Later(gantt.Snapshot, "b").Violations.IsEmpty);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(50, true)]
    [InlineData(80, false)]
    public void PercentagesThatLengthenTheirOwnGroupsSettleWhileTheMovesShrink(int percent, bool settles)
    {
        var gantt = Create(
            Task("outer", Nov(2), Nov(2)),
            Task("g", Nov(2), Nov(2), "outer"),
            Task("a", Nov(3), Nov(5), "g"),
            Task("b", Nov(3), Nov(3), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
            Task("c", Nov(9), Nov(11), "outer"),
            Task("d", Nov(2), Nov(3)) with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Connect(Link("g", "c", GanttDependencyType.FinishToStart, percent, GanttLagUnit.Percent));
        gantt.Connect(Link("g", "d", GanttDependencyType.StartToStart, -1));
        gantt.Connect(Link("outer", "d", GanttDependencyType.FinishToStart, -250, GanttLagUnit.Percent));

        Assert.Equal(settles, gantt.Snapshot.Violations.IsEmpty);
        if (settles)
        {
            AssertSettled(gantt.Snapshot, $"{percent}");
        }
    }

    [Theory]
    [InlineData(GanttSchedulingDirection.Forward, 36)]
    [InlineData(GanttSchedulingDirection.Backward, -36)]
    public void ManyTasksMoveManyYearsWithAPercentageOfAGroup(GanttSchedulingDirection direction, int years)
    {
        var forward = direction == GanttSchedulingDirection.Forward;
        string[] others = [.. Enumerable.Range(0, 500).Select(static x => $"x{x}")];
        var editor = new SnapshotEditor(GanttSnapshot.Empty, null);
        foreach (var task in others.Select(static x => Task(x, Nov(10), Nov(10))).Prepend(Task("n", Nov(9), Nov(9))).Prepend(Task("b", Nov(2), Nov(2), "g") with { Mode = GanttTaskMode.AsLateAsPossible }).Prepend(Task("g", Nov(2), Nov(2))))
        {
            editor.AddTask(task, null);
        }

        editor.AddDependency(Link("g", "n", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));
        foreach (var other in others)
        {
            editor.AddDependency(forward ? Link("n", other) : Link(other, "n"));
        }

        editor.SetSchedulingDirection(direction);
        editor.Complete();
        var gantt = new Gantt(editor.Build(1));

        gantt.SetStart("n", S(Nov(9)).AddYears(years));

        Assert.Equal(Nov(9).Year + years, gantt.Find("n")!.Start.Year);
        Assert.All(others, x => Assert.Equal(Nov(9).Year + years, gantt.Find(x)!.Start.Year));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, $"{direction}");
    }

    [Theory]
    [InlineData(100, 17, 12, 0)]
    [InlineData(150, 16, 9, 36)]
    public void ShortDaysInAGroupStopItWhereThePercentageFits(int percent, int day, int hour, int minute)
    {
        var gantt = Backward(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(9), Nov(10), "g"),
            Task("b", Nov(16), Nov(17), "g") with { Finish = At(Nov(17), 12), Mode = GanttTaskMode.AsLateAsPossible, CalendarId = "short" },
            Task("s", Nov(26), Nov(26)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("a", "b"));

        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, percent, GanttLagUnit.Percent));

        Assert.Equal((S(Nov(9)), At(Nov(day), hour, minute)), (gantt.Find("g")!.Start, gantt.Find("g")!.Finish));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, $"{percent}");
    }

    [Theory]
    [InlineData(null, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 100)]
    public void GroupsThatCannotMoveLaterAreLeftOutOfAnEdit(int? early, int times)
    {
        var plain = AllocatedByAnEdit(GanttLagUnit.WorkingDays, early);

        Assert.InRange(AllocatedByAnEdit(GanttLagUnit.Percent, early), 0, plain * times);
    }

    [Fact]
    public void ALongerPredecessorOfAGroupMovesAsWhenAllIsComputed()
    {
        var gantt = Backward(
            Task("p", Nov(9), Nov(9)),
            Task("a", Nov(9), Nov(9), "p"),
            Task("s", Nov(10), Nov(11)) with { Mode = GanttTaskMode.Manual },
            Task("g", Nov(17), Nov(18)),
            Milestone("m", Nov(18), "g") with { Mode = GanttTaskMode.Manual },
            Task("b", Nov(17), Nov(18), "g") with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Connect(Link("p", "b"));
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));
        gantt.Reschedule();
        var full = new SnapshotEditor(gantt.Snapshot, null);
        full.SetWorkingTime("a", TimeSpan.FromMinutes(701));
        full.Reschedule();
        full.Complete();

        gantt.SetWorkingTime("a", TimeSpan.FromMinutes(701));

        SnapshotAssert.SameLines(full.Build(1).Tasks.Select(Describe), gantt.Snapshot.Tasks.Select(Describe), "partial");
    }

    [Theory]
    [InlineData(10)]
    [InlineData(-20)]
    public void AnEditBesideAPredecessorOfAGroupLeavesTheOthersInPlace(int percent)
    {
        var gantt = Backward(
            Task("p", Nov(9), Nov(10)),
            Task("t", Nov(12), Nov(13)) with { Mode = GanttTaskMode.Manual },
            Task("g", Nov(2), Nov(18)),
            Task("b", Nov(2), Nov(18), "g") with { Progress = 50 },
            Task("a", Nov(11), Nov(12), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("s", Nov(9), Nov(12)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, percent, GanttLagUnit.Percent));
        gantt.Connect(Link("p", "t"));
        gantt.Connect(Link("p", "a"));
        gantt.Reschedule();
        var before = DatesOf(gantt, "a");
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "p"));

        gantt.SetProgress("t", 10);

        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "p"));
        Assert.Equal(before, DatesOf(gantt, "a"));
        AssertSettled(gantt.Snapshot, $"{percent}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGroupThatLosesItsPredecessorKeepsItsDates(bool deleted)
    {
        var gantt = Backward(
            Task("p", Nov(6), Nov(6)) with { Mode = GanttTaskMode.Manual },
            Task("g", Nov(9), Nov(13)),
            Task("b", Nov(9), Nov(13), "g") with { Progress = 50 },
            Task("a", Nov(9), Nov(10), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("s", Nov(9), Nov(12)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "g"));
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, -20, GanttLagUnit.Percent));
        gantt.Reschedule();

        if (deleted)
        {
            gantt.Delete(["p"]);
        }
        else
        {
            gantt.Disconnect("p", "g");
        }

        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "a"));
        AssertSettled(gantt.Snapshot, "lost");
    }

    [Fact]
    public void AMilestoneAsSoonAsPossibleStopsBeforeTheDaysOffWhenTheSuccessorWorksOnThem()
    {
        var gantt = Backward(
            Task("g", Nov(9), Nov(12)),
            Task("b", Nov(9), Nov(12), "g"),
            Milestone("m", Nov(12), "g") with { Mode = GanttTaskMode.AsSoonAsPossible, CalendarId = "short" },
            Task("s", Nov(18), Nov(19)) with { Mode = GanttTaskMode.Manual, CalendarId = "all" });
        gantt.Connect(Link("b", "m"));
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));

        gantt.SetFinish("b", F(Nov(13)));

        Assert.Equal((Nov(9), Nov(13)), DatesOf(gantt, "b"));
        Assert.Equal(At(Nov(13), 12), gantt.Find("m")!.Start);
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "days off");
    }

    [Fact]
    public void AMilestoneAsSoonAsPossibleInTimeForThePercentageOfItsGroupStays()
    {
        var gantt = Backward(
            Task("g", Nov(9), Nov(9)),
            Milestone("m", Nov(9), "g") with { Start = S(Nov(9)), Finish = S(Nov(9)), Mode = GanttTaskMode.AsSoonAsPossible },
            Task("s", Nov(9), Nov(10)) with { Mode = GanttTaskMode.Manual });

        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));

        Assert.Equal(S(Nov(9)), gantt.Find("m")!.Start);
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "in time");
    }

    [Theory]
    [InlineData(GanttSchedulingDirection.Backward, GanttTaskMode.AsSoonAsPossible)]
    [InlineData(GanttSchedulingDirection.Backward, GanttTaskMode.Auto)]
    [InlineData(GanttSchedulingDirection.Forward, GanttTaskMode.AsLateAsPossible)]
    public void ATaskThatEndsInTheEveningStaysWhileThePercentageOfItsGroupFits(GanttSchedulingDirection direction, GanttTaskMode mode)
    {
        var gantt = Backward(
            Task("g", Nov(9), Nov(9)),
            Task("b", Nov(9), Nov(10), "g") with { Mode = GanttTaskMode.Manual },
            Task("a", Nov(10), Nov(11), "g") with { Start = At(Nov(10), 18), Finish = At(Nov(11), 22), Mode = mode, CalendarId = "evening" },
            Task("s", Nov(12), Nov(13)) with { Mode = GanttTaskMode.Manual, CalendarId = "all" });
        gantt.SetSchedulingDirection(direction);

        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, 10, GanttLagUnit.Percent));

        Assert.Equal((At(Nov(10), 18), At(Nov(11), 22)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, $"{direction} {mode}");
    }

    [Fact]
    public void ATaskStaysBesideAFixedTaskThatEndsOnADayOffPastTheLimit()
    {
        var gantt = Backward(
            Task("g", Nov(14), Nov(15)),
            Task("b", Nov(14), Nov(15), "g") with { Mode = GanttTaskMode.Manual, CalendarId = "all" },
            Task("a", Nov(14), Nov(15), "g") with { CalendarId = "all" },
            Task("s", Nov(12), Nov(12)) with { Mode = GanttTaskMode.Manual });

        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));

        Assert.Equal((Nov(14), Nov(15)), DatesOf(gantt, "a"));
        AssertSettled(gantt.Snapshot, "fixed");
    }

    [Fact]
    public void ATaskAsSoonAsPossibleStartsAtTheTimeOfItsLimit()
    {
        var gantt = Backward(
            Milestone("p", Nov(2)) with { Mode = GanttTaskMode.Manual },
            Task("a", Nov(3), Nov(3)) with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("s", Nov(13), Nov(17)) with { Mode = GanttTaskMode.Manual, CalendarId = "all" });
        gantt.Connect(Link("p", "a", GanttDependencyType.StartToStart));
        gantt.Connect(Link("a", "s", GanttDependencyType.StartToStart, -100, GanttLagUnit.Percent));

        gantt.SetStart("p", At(Nov(14), 3, 10));

        Assert.Equal((F(Nov(13)), F(Nov(16))), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        Assert.DoesNotContain(gantt.Snapshot.Violations, static x => x.TaskId == "s");
        AssertSettled(gantt.Snapshot, "limit");
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, false, false, 9)]
    [InlineData(GanttDependencyType.FinishToStart, true, false, 9)]
    [InlineData(GanttDependencyType.FinishToStart, false, true, 9)]
    [InlineData(GanttDependencyType.StartToStart, false, false, 9)]
    [InlineData(GanttDependencyType.FinishToStart, false, false, 10)]
    public void AMilestoneAsSoonAsPossibleInTimeForItsLimitStays(GanttDependencyType type, bool linked, bool constrained, int day)
    {
        var gantt = Backward(
            Task("p", Nov(day), Nov(day)) with { Mode = GanttTaskMode.Manual },
            Milestone("m", Nov(day)) with { Start = S(Nov(day)), Finish = S(Nov(day)), Mode = GanttTaskMode.AsSoonAsPossible, Constraint = constrained ? new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(day))) : null },
            Task("s", Nov(day), Nov(day + 1)) with { Mode = GanttTaskMode.Manual });
        if (linked)
        {
            gantt.Connect(Link("p", "m", GanttDependencyType.StartToStart));
        }

        gantt.Connect(Link("m", "s", type));

        Assert.Equal(S(Nov(day)), gantt.Find("m")!.Start);
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "in time");
    }

    [Fact]
    public void ATaskAsSoonAsPossibleLeftByItsChildStaysWhenItEndsAsItsSuccessorStarts()
    {
        var gantt = Backward(
            Task("a", Nov(13), Nov(16)) with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("c", Nov(13), Nov(16), "a") with { Start = At(Nov(13), 23), Finish = At(Nov(16), 8), Mode = GanttTaskMode.Manual, CalendarId = "all" },
            Task("s", Nov(16), Nov(17)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("a", "s"));

        gantt.Delete(["c"]);

        Assert.Equal((At(Nov(13), 23), At(Nov(16), 8)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "left");
    }

    [Fact]
    public void AMilestoneAsSoonAsPossiblePastItsLimitGoesToTheLimit()
    {
        var gantt = Backward(
            Task("p", Nov(6), Nov(6)) with { Mode = GanttTaskMode.Manual },
            Milestone("m", Nov(6)) with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("s", Nov(9), Nov(10)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("m", "s"));

        gantt.Connect(Link("p", "m", GanttDependencyType.FinishToStart, 1, GanttLagUnit.WorkingMinutes));

        Assert.Equal(F(Nov(6)), gantt.Find("m")!.Start);
        Assert.Equal(["m"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
        AssertSettled(gantt.Snapshot, "past");
    }

    [Fact]
    public void ATaskAsSoonAsPossibleLeavesAPlacePastItsLimitForItsEarliestDay()
    {
        var gantt = Backward(
            Task("p", Nov(2), Nov(2)) with { Mode = GanttTaskMode.Manual },
            Task("a", Nov(12), Nov(12)) with { Mode = GanttTaskMode.Manual },
            Task("s", Nov(10), Nov(10)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "s"));
        Assert.NotEmpty(gantt.Snapshot.Violations);

        gantt.Replace(gantt.Find("a")! with { Mode = GanttTaskMode.AsSoonAsPossible });

        Assert.Equal(S(Nov(3)), gantt.Find("a")!.Start);
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "earlier");
    }

    [Fact]
    public void ATaskAsSoonAsPossibleThatEndsOutsideItsHoursIsFittedToItsLimit()
    {
        var gantt = Backward(
            Task("a", Nov(13), Nov(16)) with { Mode = GanttTaskMode.AsSoonAsPossible, CalendarId = "short" },
            Task("s", Nov(17), Nov(19)) with { Start = At(Nov(17), 16, 25), Mode = GanttTaskMode.Manual });

        gantt.Connect(Link("a", "s", GanttDependencyType.FinishToStart, 50, GanttLagUnit.Percent));

        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "hours");
    }

    [Theory]
    [InlineData(-100, 26, 8, 0)]
    [InlineData(-150, 27, 11, 59)]
    public void ATaskAsSoonAsPossibleStaysAtTheLimitOfALongLeadOfItsGroup(int percent, int day, int hour, int minute)
    {
        var gantt = Backward(
            Task("p", Nov(5), Nov(6)) with { Mode = GanttTaskMode.Manual },
            Task("g", Nov(10), Nov(12)),
            Task("a", Nov(10), Nov(12), "g") with { Finish = At(Nov(12), 12), Mode = GanttTaskMode.AsSoonAsPossible, CalendarId = "short" },
            Task("s", Nov(26), Nov(26)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, percent, GanttLagUnit.Percent));
        Assert.Equal(S(Nov(9)), gantt.Find("a")!.Start);

        gantt.SetFinish("p", F(Nov(30)));

        Assert.Equal(At(Nov(day), hour, minute), gantt.Find("a")!.Start);
        Assert.Equal(["a"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
        AssertSettled(gantt.Snapshot, $"{percent}");
    }

    [Fact]
    public void ATaskAsSoonAsPossibleIsFreeWhenTheOthersOfItsGroupKeepTheLongLead()
    {
        var gantt = Backward(
            Task("p", Nov(5), Nov(6)) with { Mode = GanttTaskMode.Manual },
            Task("g", Nov(10), Nov(17)),
            Task("a", Nov(10), Nov(12), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("b", Nov(17), Nov(17), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
            Task("s", Nov(13), Nov(13)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, -250, GanttLagUnit.Percent));

        gantt.SetFinish("p", F(Nov(30)));

        Assert.Equal((Day(12, 1), Day(12, 3)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(17), Nov(17)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "free");
    }

    [Fact]
    public void ALateTaskStaysWhenATaskAsSoonAsPossibleBesideItHasItsOwnLimit()
    {
        var gantt = Backward(
            Task("g", Nov(10), Nov(12)),
            Task("a", Nov(10), Nov(12), "g") with { Mode = GanttTaskMode.AsSoonAsPossible, Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(10))) },
            Task("b", Nov(18), Nov(18), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
            Task("t", Nov(16), Nov(16)) with { Mode = GanttTaskMode.Manual },
            Task("s", Nov(13), Nov(13)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("a", "t"));

        gantt.Connect(Link("g", "s", GanttDependencyType.FinishToStart, -100, GanttLagUnit.Percent));

        Assert.Equal((Nov(10), Nov(12)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(18), Nov(18)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "limit");
    }

    [Theory]
    [InlineData(GanttTaskMode.Auto)]
    [InlineData(GanttTaskMode.AsLateAsPossible)]
    public void ASuccessorOfAPercentageStaysWhenTheLastLengthOfTheGroupFits(GanttTaskMode mode)
    {
        var gantt = Late(mode, Day(12, 1));
        var before = gantt.Snapshot;

        gantt.Shift("p", -5);

        Assert.Equal((Nov(2), Nov(13)), DatesOf(gantt, "p"));
        Assert.Equal((Day(12, 1), Day(12, 2)), DatesOf(gantt, "n"));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, $"{mode}");
        var after = gantt.Snapshot;
        gantt.Undo();
        Assert.True(SnapshotContent.Same(before, gantt.Snapshot));
        gantt.Redo();
        Assert.True(SnapshotContent.Same(after, gantt.Snapshot));
    }

    [Fact]
    public void ASuccessorOfAPercentageCanBePutBackWhereTheLastLengthOfTheGroupFits()
    {
        var gantt = Late(GanttTaskMode.AsLateAsPossible, Day(12, 8));
        gantt.Shift("p", -5);
        Assert.Equal((Day(12, 8), Day(12, 9)), DatesOf(gantt, "n"));

        gantt.SetStart("n", S(Nov(30)));

        Assert.Equal((Day(12, 1), Day(12, 2)), DatesOf(gantt, "n"));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "back");
    }

    [Theory]
    [InlineData(-50, 9)]
    [InlineData(-25, 12)]
    [InlineData(50, 23)]
    public void ATaskBesideATaskAsSoonAsPossibleStaysWhenTheLastLengthOfTheGroupFits(int percent, int day)
    {
        var gantt = Backward(
            Task("g", Nov(2), Nov(13)),
            Task("a", Nov(2), Nov(3), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("b", Nov(9), Nov(13), "g"),
            Task("n", Nov(day), Nov(24)));
        var before = gantt.Snapshot;

        gantt.Connect(Link("g", "n", GanttDependencyType.FinishToStart, percent, GanttLagUnit.Percent));

        Assert.Equal((Nov(9), Nov(13)), DatesOf(gantt, "b"));
        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, $"{percent}");
        gantt.Shift("b", -2);
        gantt.SetStart("b", S(Nov(9)));
        Assert.Equal((Nov(9), Nov(13)), DatesOf(gantt, "b"));
        for (var i = 0; i < 3; i++)
        {
            gantt.Undo();
        }

        Assert.True(SnapshotContent.Same(before, gantt.Snapshot));
    }

    [Theory]
    [InlineData(GanttTaskMode.Auto)]
    [InlineData(GanttTaskMode.Manual)]
    public void AnEditIsTakenBesideADateOutOfRange(GanttTaskMode mode)
    {
        var last = new DateOnly(9999, 12, 1);
        var gantt = Unscheduled(
            [.. Late(GanttTaskMode.AsLateAsPossible, Day(12, 1)).Snapshot.Tasks, Task("x", last, last), Task("y", last, last) with { Mode = mode }],
            [.. Late(GanttTaskMode.AsLateAsPossible, Day(12, 1)).Snapshot.Dependencies, Link("x", "y", lag: 100)]);

        gantt.Shift("p", -5);

        Assert.Equal((Nov(2), Nov(13)), DatesOf(gantt, "p"));
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Fact]
    public void DatesThatFitThePercentagesOfTheirGroupsStayWhenAllIsComputed()
    {
        AssertStays(
            [Task("g", Nov(2), Nov(4)), Early("a", Nov(2), Nov(4), "g"), Task("b", Nov(12), Nov(12), "g"), Task("h", Nov(2), Nov(2)), Task("c", Day(10, 19), Day(10, 19), "h"), Task("n", Nov(6), Nov(6))],
            Percent("g", "h", -100, GanttDependencyType.StartToStart),
            Percent("g", "n", -75));
        AssertStays(
            [Task("g", Nov(2), Nov(4)), Early("a", Day(10, 16), Day(10, 16), "g"), Early("b", Nov(18), Nov(18), "g"), Task("m", Nov(19), Nov(23)) with { Progress = 50 }, Task("n", Nov(11), Nov(11))],
            Percent("g", "m", 200, GanttDependencyType.StartToStart),
            Percent("g", "n", -150));
        AssertStays(
            [Task("g", Nov(2), Nov(4)), Early("a", Day(10, 30), Nov(2), "g"), Task("b", Nov(5), Nov(6), "g"), Task("h", Nov(4), Nov(5)), Early("c", Nov(4), Nov(4), "h"), Task("d", Nov(5), Nov(5), "h")],
            Percent("g", "h", -50));
        AssertStays(
            [Task("p", Nov(10), Nov(12)), Task("c", Nov(10), Nov(12), "p"), Task("g", Nov(5), Nov(5)), Early("a", Nov(5), Nov(5), "g"), Early("b", Nov(5), Nov(5), "g"), Task("m", Nov(5), Nov(5)), Task("n", Nov(5), Nov(5))],
            Percent("p", "b", 100, GanttDependencyType.StartToFinish),
            Percent("g", "m", -75, GanttDependencyType.StartToStart),
            Percent("g", "n", -100));

        static void AssertStays(GanttTask[] tasks, params GanttDependency[] dependencies) =>
            AssertSettled(Planned(GanttSchedulingDirection.Backward, tasks, dependencies).Snapshot, tasks[^1].Id);
    }

    [Fact]
    public void ATaskAsSoonAsPossibleIsPulledAsFarAsThePercentageOfItsGroupNeeds()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Backward,
            [Task("g", Nov(5), Nov(8)), Early("a", Nov(5), Nov(8), "g") with { CalendarId = "daily" }, Task("n", Nov(9), Nov(9)) with { CalendarId = "daily" }],
            Percent("g", "n", -50));

        gantt.Shift("n", -4);

        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "n"));
        Assert.Equal((Nov(3), Nov(6)), DatesOf(gantt, "a"));
        AssertSettled(gantt.Snapshot, "pulled");
    }

    [Fact]
    public void AGroupWithTwoPercentagesStaysWhenATaskInItCannotMove()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Backward,
            [
                Task("g", Day(10, 28), Nov(1)),
                Task("a", Day(10, 30), Day(10, 30), "g"),
                Early("b", Day(10, 28), Nov(1), "g") with { CalendarId = "daily" },
                Task("m", Nov(6), Nov(6)),
                Task("n", Nov(10), Nov(10))
            ],
            Percent("g", "m", -150),
            Percent("g", "n", 200));
        var before = gantt.Snapshot;

        gantt.SetStart("a", S(Nov(9)));

        SnapshotAssert.SameLines(before.Tasks.Select(Describe), gantt.Snapshot.Tasks.Select(Describe), "two percentages");
    }

    [Fact]
    public void ASuccessorMovedEarlierComesBackToThePercentageFromTheStartOfAGroup()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Forward,
            [
                Task("f", Nov(3), Nov(17)),
                Task("a", Nov(3), Nov(3), "f"),
                Task("b", Nov(17), Nov(17), "f"),
                Task("g", Nov(9), Nov(10)),
                Task("c", Nov(9), Nov(10), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
                Task("d", Nov(9), Nov(10), "g"),
                Task("n", Nov(11), Nov(11)) with { CalendarId = "daily" }
            ],
            Percent("f", "g", -150),
            Percent("g", "n", 100, GanttDependencyType.StartToStart));

        gantt.SetStart("n", S(Nov(6)));

        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "n"));
        Assert.Empty(gantt.Snapshot.Violations);
    }

    [Fact]
    public void ASuccessorOfTheStartOfAGroupStaysWhenTheGroupGetsLonger()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Forward,
            [Task("g", Nov(4), Nov(12)), Task("a", Nov(12), Nov(12), "g"), Task("b", Nov(4), Nov(4), "g") with { Mode = GanttTaskMode.AsLateAsPossible }, Task("n", Nov(2), Nov(2))],
            Percent("g", "n", -50, GanttDependencyType.StartToStart));

        gantt.SetDuration("a", 6);

        Assert.Equal((Nov(12), Nov(19)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(2), Nov(2)), DatesOf(gantt, "n"));
        AssertSettled(gantt.Snapshot, "longer");
    }

    [Fact]
    public void ALagInDaysFromTheStartOfAGroupIsCountedAsBeforeBesideAPercentage()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Forward,
            [
                Task("f", Nov(12), Nov(12)),
                Task("a", Nov(12), Nov(12), "f") with { Mode = GanttTaskMode.AsLateAsPossible },
                Task("g", Nov(11), Nov(12)),
                Task("b", Nov(11), Nov(11), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
                Task("c", Nov(12), Nov(12), "g"),
                Task("n", Nov(13), Nov(13))
            ],
            Link("f", "n", GanttDependencyType.StartToStart, 1),
            Percent("g", "n", -50, GanttDependencyType.StartToStart));

        gantt.Shift("n", -3);

        Assert.Equal((Nov(10), Nov(10)), DatesOf(gantt, "n"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "a"));
        AssertSettled(gantt.Snapshot, "days");
    }

    [Fact]
    public void AnEditBesideAPercentageLeavesUnrelatedViolationsAsLoaded()
    {
        var gantt = new Gantt();
        gantt.LoadJson(
            Unscheduled(
                [.. Chained(), Task("x", Nov(2), Nov(13)), Task("y", Nov(9), Nov(10)), Task("z", Nov(11), Nov(12))],
                [.. Chains(), Link("x", "y"), Link("y", "z")]).ToJson());
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        gantt.Shift("b", 1);

        Assert.Equal(["a", "b", "g", "n"], Assert.Single(changes).UpdatedTasks.Order());
        Assert.Equal((Nov(18), Nov(19)), DatesOf(gantt, "n"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "y"));
        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "z"));
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Fact]
    public void AnEditBesideAPercentageStopsWhereTheDatesDoNotChange()
    {
        var gantt = Unscheduled(
            [.. Chained(), Task("x", Day(12, 1), Day(12, 4)), Task("y", Day(12, 2), Day(12, 3)), Task("z", Day(12, 2), Day(12, 3)) with { Mode = GanttTaskMode.AsLateAsPossible }, Task("end", Day(12, 8), Day(12, 8))],
            [.. Chains(), Link("n", "x"), Link("x", "y"), Link("z", "end")]);

        gantt.Shift("b", 1);

        Assert.Equal((Nov(18), Nov(19)), DatesOf(gantt, "n"));
        Assert.Equal((Day(12, 1), Day(12, 4)), DatesOf(gantt, "x"));
        Assert.Equal((Day(12, 2), Day(12, 3)), DatesOf(gantt, "y"));
        Assert.Equal((Day(12, 2), Day(12, 3)), DatesOf(gantt, "z"));
    }

    [Fact]
    public void AnEditBesideANegativePercentageLeavesUnrelatedTasksInPlace()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Backward,
            [Task("g", Nov(2), Nov(13)), Early("a", Nov(2), Nov(3), "g"), Task("b", Nov(9), Nov(13), "g"), Task("n", Nov(9), Nov(24)), Task("x", Nov(2), Nov(13)), Task("y", Nov(9), Nov(10))],
            Percent("g", "n", -25),
            Link("x", "y"));

        gantt.Shift("b", 1);

        Assert.NotEqual(S(Nov(9)), gantt.Find("b")!.Start);
        Assert.Equal((Nov(2), Nov(13)), DatesOf(gantt, "x"));
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
    }

    [Fact]
    public void AnEditBesideAPercentageMovesTheTasksItReachesAsWhenAllIsComputed()
    {
        AssertMoves(
            static x => x.SetProgress("m", 0),
            [Task("f", Nov(3), Nov(11)), Task("g", Day(12, 4), Day(12, 8)), Task("a", Day(12, 4), Day(12, 8), "g"), Late("b", S(Day(12, 4)), F(Day(12, 8)), "g"), Timed("m", At(Day(12, 7), 15), At(Day(12, 11), 15)) with { Progress = 50 }, Task("n", Day(12, 14), Day(12, 14))],
            Percent("f", "g", 200),
            Percent("g", "m", 25),
            Percent("g", "n", 100));
        AssertMoves(
            static x => x.Shift("b", -1),
            [
                Task("f", Nov(13), Nov(19)),
                Late("c", S(Nov(13)), F(Nov(13)), "f"),
                Late("d", S(Nov(16)), F(Nov(19)), "f") with { Progress = 50 },
                Task("g", Nov(5), Nov(16)),
                Timed("a", At(Nov(10), 13), At(Nov(13), 12), "g"),
                Task("b", Nov(5), Nov(9), "g"),
                Late("e", At(Nov(10), 13), At(Nov(16), 12), "g"),
                Timed("n", At(Day(12, 7), 13), At(Day(12, 11), 12))
            ],
            Percent("f", "a", -50, GanttDependencyType.StartToStart),
            Percent("g", "n", 200));
        AssertMoves(
            static x => x.Disconnect("g", "m"),
            [Task("f", Nov(4), Nov(4)), Task("g", Nov(23), Nov(27)), Task("a", Nov(23), Nov(25), "g"), Late("b", At(Nov(24), 8, 53), At(Nov(27), 8, 53), "g"), Timed("m", At(Day(12, 14), 14, 20), At(Day(12, 15), 14, 20)), Timed("n", At(Day(12, 1), 9, 20), At(Day(12, 7), 9, 20))],
            Percent("f", "g", 200),
            Percent("g", "m", 200),
            Percent("g", "n", 50));
        AssertMoves(
            static x => x.Move("e", null),
            [
                Task("p", Nov(5), Nov(5)),
                Task("f", Nov(10), Nov(12)),
                Late("c", At(Nov(10), 15, 53), At(Nov(12), 15, 53), "f"),
                Timed("d", At(Nov(10), 15), At(Nov(12), 15), "f"),
                Task("g", Nov(13), Nov(19)),
                Timed("a", At(Nov(13), 11, 6), At(Nov(18), 11, 6), "g"),
                Late("e", At(Nov(17), 14, 24), At(Nov(19), 14, 24), "g"),
                Timed("n", At(Day(12, 2), 10), At(Day(12, 4), 10))
            ],
            Link("p", "c"),
            Link("d", "a"),
            Percent("f", "g", 25),
            Percent("g", "n", 200));

        static void AssertMoves(Action<Gantt> edit, IEnumerable<GanttTask> tasks, params GanttDependency[] dependencies)
        {
            var gantt = Planned(GanttSchedulingDirection.Forward, tasks, dependencies);
            AssertSettled(gantt.Snapshot, "before");
            edit(gantt);
            AssertSettled(gantt.Snapshot, "after");
        }
    }

    [Fact]
    public void LateTasksOfAGroupStopTogetherWhereThePercentageFits()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Forward,
            [Task("g", Nov(6), Nov(12)), Late("a", S(Nov(6)), F(Nov(10)), "g"), Late("b", S(Nov(11)), F(Nov(12)), "g"), Task("c", Nov(9), Nov(10), "g"), Task("n", Nov(27), Day(12, 2))],
            Link("a", "b"),
            Percent("g", "n", 200));
        AssertSettled(gantt.Snapshot, "before");

        gantt.Shift("n", 1);

        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "b"));
        AssertSettled(gantt.Snapshot, "chained");
    }

    [Fact]
    public void ALateTaskGetsLongerBesideALateTaskThatHoldsThePercentage()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Forward,
            [
                Task("g", Day(10, 23), Day(10, 28)),
                Late("a", S(Day(10, 23)), F(Day(10, 28)), "g"),
                Late("b", S(Day(10, 28)), F(Day(10, 28)), "g"),
                Task("m", Nov(6), Nov(9)) with { Mode = GanttTaskMode.Manual },
                Task("n", Nov(10), Nov(12))
            ],
            Percent("g", "m", -50),
            Percent("g", "n", 200));
        AssertSettled(gantt.Snapshot, "before");

        gantt.SetDuration("b", 3);

        Assert.Equal((Day(10, 23), Day(10, 28)), DatesOf(gantt, "a"));
        Assert.Equal((Day(10, 26), Day(10, 28)), DatesOf(gantt, "b"));
        AssertSettled(gantt.Snapshot, "longer");
    }

    [Fact]
    public void AnEditBesideAPercentageAllocatesTheSameInALargerPlan()
    {
        var small = AllocatedByAMove(2);

        Assert.InRange(AllocatedByAMove(60), 0, small * 2);
    }

    [Fact]
    public void ATaskOfShortDaysStaysWhenTheGroupStillFitsItsNegativePercentage()
    {
        var gantt = Backward(
            Task("g", Nov(2), Nov(9)),
            Task("a", Nov(2), Nov(4), "g"),
            Early("b", Nov(5), Nov(5), "g"),
            Task("c", Nov(9), Nov(9), "g") with { CalendarId = "short", Finish = At(Nov(9), 12) },
            Task("n", Nov(9), Nov(11)),
            Task("x", Nov(2), Nov(13)) with { Mode = GanttTaskMode.Manual },
            Task("y", Nov(9), Nov(10)));
        gantt.Connect(Link("x", "y"));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("a", "c"));
        gantt.Connect(Percent("g", "n", -20));
        gantt.SetStart("c", S(Nov(9)));
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));

        gantt.Shift("a", -2);

        Assert.Equal((Day(10, 29), Nov(2)), DatesOf(gantt, "a"));
        Assert.Equal((S(Nov(9)), At(Nov(9), 12)), (gantt.Find("c")!.Start, gantt.Find("c")!.Finish));
        Assert.Equal(["y"], gantt.Snapshot.Violations.Select(static x => x.TaskId));
        AssertSettled(gantt.Snapshot, "short");
    }

    [Fact]
    public void TasksArePulledFurtherWhenThatMeetsANegativePercentage()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Backward,
            [
                Timed("f", At(Day(10, 20), 10), At(Day(10, 27), 10)),
                Timed("a", At(Day(10, 20), 10), At(Day(10, 23), 10), "f") with { Mode = GanttTaskMode.AsSoonAsPossible, CalendarId = "short" },
                Timed("b", At(Day(10, 23), 10), At(Day(10, 27), 10), "f"),
                Timed("g", At(Day(10, 23), 8), At(Day(10, 30), 12)),
                Timed("c", At(Day(10, 23), 8), At(Day(10, 27), 12), "g") with { CalendarId = "short" },
                Timed("d", At(Day(10, 27), 13), At(Day(10, 30), 12), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
                Timed("n", At(Day(10, 28), 8), At(Day(10, 29), 12)) with { CalendarId = "short" }
            ],
            Link("a", "b"),
            Percent("f", "g", -50),
            Link("c", "d"),
            Percent("g", "n", -50));
        Assert.Equal(["n"], gantt.Snapshot.Violations.Select(static x => x.TaskId));

        gantt.Disconnect("a", "b");

        Assert.Empty(gantt.Snapshot.Violations);
        AssertSettled(gantt.Snapshot, "met");
    }

    [Fact]
    public void AShorterTaskAsSoonAsPossibleKeepsItsStartBesideANegativePercentage()
    {
        var gantt = Planned(
            GanttSchedulingDirection.Backward,
            [
                Timed("f", At(Day(10, 29), 11, 45), At(Nov(4), 11, 45)),
                Early("a", Nov(3), Nov(3), "f"),
                Timed("b", At(Nov(3), 11, 45), At(Nov(4), 11, 45), "f"),
                Timed("c", At(Day(10, 29), 11, 45), At(Nov(4), 11, 45), "f") with { Mode = GanttTaskMode.AsSoonAsPossible },
                Timed("g", S(Nov(5)), At(Nov(12), 11, 45)),
                Timed("d", At(Nov(10), 11, 45), At(Nov(12), 11, 45), "g") with { Mode = GanttTaskMode.AsSoonAsPossible },
                Early("e", Nov(5), Nov(5), "g"),
                Task("h", Nov(9), Nov(9), "g"),
                Task("m", Nov(9), Nov(9)),
                Task("n", Nov(9), Nov(11)) with { Mode = GanttTaskMode.Manual }
            ],
            Percent("f", "d", 100),
            Link("e", "h"),
            Link("c", "m"),
            Percent("g", "n", -75));
        AssertSettled(gantt.Snapshot, "before");

        gantt.SetDuration("c", 2);

        Assert.Equal((At(Day(10, 29), 11, 45), At(Nov(2), 11, 45)), (gantt.Find("c")!.Start, gantt.Find("c")!.Finish));
        Assert.Equal(At(Nov(10), 11, 45), gantt.Find("d")!.Start);
        AssertSettled(gantt.Snapshot, "shorter");
    }

    [Fact]
    public void GroupsWithPercentagesSettleAtOnce()
    {
        foreach (var seed in Enumerable.Range(1, 60).Concat(Seeds))
        {
            var random = new RandomEdits(seed) { IsPercentHeavy = true };
            var source = random.CreateGantt(16).Snapshot;
            for (var step = 0; step < 60; step++)
            {
                var (name, run) = random.Create(source);
                var editor = new SnapshotEditor(source, null);
                if (!RandomEdits.Try(() => run(editor)) || !RandomEdits.Try(editor.Complete))
                {
                    continue;
                }

                source = editor.Build(source.Version + 1);
                if (RandomEdits.HasIdleTask(source))
                {
                    break;
                }

                AssertSettled(source, $"seed {seed}, step {step}: {name}");
            }
        }
    }

    private static Gantt Late(GanttTaskMode mode, DateOnly start)
    {
        var gantt = Create(
            Task("p", Nov(9), Nov(20)),
            Task("g", Nov(23), Nov(25)),
            Task("a", Nov(23), Nov(24), "g") with { Mode = mode },
            Task("b", Nov(25), Nov(25), "g"),
            Task("n", start, start.AddDays(1)));
        gantt.Connect(Link("p", "a"));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("g", "n", GanttDependencyType.FinishToStart, 100, GanttLagUnit.Percent));
        gantt.ClearHistory();
        return gantt;
    }

    private static GanttTask[] Chained() =>
    [
        Task("p", Nov(2), Nov(6)),
        Task("g", Nov(9), Nov(13)),
        Task("a", Nov(9), Nov(10), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
        Task("b", Nov(11), Nov(13), "g"),
        Task("n", Nov(17), Nov(18))
    ];

    private static GanttDependency[] Chains() => [Link("p", "a"), Link("a", "b"), Percent("g", "n", 20)];

    private static Gantt Planned(GanttSchedulingDirection direction, IEnumerable<GanttTask> tasks, params GanttDependency[] dependencies)
    {
        var editor = new SnapshotEditor(GanttSnapshot.Empty, null) { Patching = true };
        editor.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "daily", WeekDays = [] }, new GanttCalendar { Id = "short", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }], GanttCalendar.Default.Id);
        editor.SetSchedulingDirection(direction);
        foreach (var task in tasks)
        {
            editor.AddTask(task, null);
        }

        foreach (var dependency in dependencies)
        {
            editor.AddDependency(dependency);
        }

        editor.Complete();
        return new Gantt(editor.Build(1));
    }

    private static GanttTask Timed(string id, DateTime start, DateTime finish, string? parentId = null) => new() { Id = id, Name = id, Start = start, Finish = finish, ParentId = parentId };

    private static GanttTask Late(string id, DateTime start, DateTime finish, string parentId) => Timed(id, start, finish, parentId) with { Mode = GanttTaskMode.AsLateAsPossible };

    private static GanttTask Early(string id, DateOnly start, DateOnly finish, string parentId) => Task(id, start, finish, parentId) with { Mode = GanttTaskMode.AsSoonAsPossible };

    private static GanttDependency Percent(string from, string to, int percent, GanttDependencyType type = GanttDependencyType.FinishToStart) => Link(from, to, type, percent, GanttLagUnit.Percent);

    private static Gantt Backward(params GanttTask[] tasks)
    {
        var gantt = new Gantt();
        gantt.SetCalendars(
            [
                GanttCalendar.Default,
                new GanttCalendar { Id = "short", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] },
                new GanttCalendar { Id = "evening", WorkingTimes = [new(TimeSpan.FromHours(18), TimeSpan.FromHours(22))] },
                new GanttCalendar { Id = "all", WorkingTimes = [new(TimeSpan.Zero, TimeSpan.FromHours(24))], WeekDays = [] }
            ],
            GanttCalendar.Default.Id);
        foreach (var task in tasks)
        {
            gantt.Add(task);
        }

        gantt.SetSchedulingDirection(GanttSchedulingDirection.Backward);
        return gantt;
    }

    private static long AllocatedByAnEdit(GanttLagUnit unit, int? early)
    {
        var editor = new SnapshotEditor(GanttSnapshot.Empty, null);
        for (var i = 0; i < 20; i++)
        {
            editor.AddTask(Task($"g{i}", Nov(2), Nov(2)), null);
            for (var j = 0; j < 10; j++)
            {
                editor.AddTask(Task($"g{i}t{j}", Nov(2), Nov(2), $"g{i}"), null);
                if (j > 0)
                {
                    editor.AddDependency(Link($"g{i}t{j - 1}", $"g{i}t{j}"));
                }
            }

            if (i > 0)
            {
                editor.AddDependency(Link($"g{i - 1}", $"g{i}", GanttDependencyType.FinishToStart, unit == GanttLagUnit.Percent ? 10 : 1, unit));
            }
        }

        if (early is { } group)
        {
            editor.AddTask(Task("early", Nov(2), Nov(2), group < 0 ? null : $"g{group}") with { Mode = GanttTaskMode.AsSoonAsPossible }, null);
            editor.AddDependency(Link(group < 0 ? "g19" : $"g{group}t9", "early"));
        }

        editor.Complete();
        editor.SetSchedulingDirection(GanttSchedulingDirection.Backward);
        editor.Complete();
        var snapshot = editor.Build(1);
        var allocated = 0L;
        for (var i = 0; i < 2; i++)
        {
            var edit = new SnapshotEditor(snapshot, null);
            var before = GC.GetAllocatedBytesForCurrentThread();
            edit.SetProgress("g0t0", 10);
            edit.Complete();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return allocated;
    }

    private static long AllocatedByAMove(int others)
    {
        GanttTask[] tasks = [.. Chained(), .. Enumerable.Range(0, others).SelectMany(static x => new[] { Task($"o{x}", Nov(2), Nov(2)), Task($"x{x}", Nov(2), Nov(2), $"o{x}") with { Mode = GanttTaskMode.AsLateAsPossible }, Task($"y{x}", Nov(3), Nov(3), $"o{x}") })];
        var snapshot = Unscheduled(tasks, [.. Chains(), .. Enumerable.Range(0, others).Select(static x => Link($"x{x}", $"y{x}"))]).Snapshot;
        var allocated = 0L;
        for (var i = 0; i < 2; i++)
        {
            var edit = new SnapshotEditor(snapshot, null);
            var before = GC.GetAllocatedBytesForCurrentThread();
            edit.Shift("b", 1);
            edit.Complete();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return allocated;
    }

    private static GanttSnapshot Later(GanttSnapshot snapshot, string id)
    {
        var editor = new SnapshotEditor(snapshot, null) { Patching = true };
        var task = snapshot.Find(id)!;
        editor.ReplaceTask(task with { Start = snapshot.Work.AddTime(task.Start, TimeSpan.TicksPerHour, TimeSide.Start), Finish = snapshot.Work.AddTime(task.Finish, TimeSpan.TicksPerHour, TimeSide.Finish) });
        editor.Complete();
        return editor.Build(snapshot.Version + 1);
    }

    private static void AssertSettled(GanttSnapshot snapshot, string context)
    {
        var again = new SnapshotEditor(snapshot, null);
        again.Reschedule();
        again.Complete();
        SnapshotAssert.SameLines(snapshot.Tasks.Select(Describe), again.Build(snapshot.Version + 1).Tasks.Select(Describe), context);
        Assert.Empty(snapshot.Violations.Where(x => (x.Dependency?.Lag.Unit == GanttLagUnit.Percent) && !IsUnavoidable(snapshot, x)).Select(x => $"{context}: {x}"));
    }

    private static bool IsUnavoidable(GanttSnapshot snapshot, GanttViolation violation)
    {
        var link = violation.Dependency!;
        if (snapshot.SchedulingDirection == GanttSchedulingDirection.Forward)
        {
            return IsHeld(snapshot.Find(violation.TaskId)!);
        }

        var group = snapshot.HasChildren(link.PredecessorId);
        return (group && (link.Type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish)) ||
            (group ? snapshot.GetDescendants(link.PredecessorId).Where(x => !snapshot.HasChildren(x.Id)) : [snapshot.Find(link.PredecessorId)!]).Any(IsHeld);
    }

    private static bool IsHeld(GanttTask task) => (task.Mode == GanttTaskMode.Manual) || (task.Progress > 0) || (task.Constraint is not null);

    private static string Describe(GanttTask task) => $"{task.Id} {task.Start:s} {task.Finish:s} {task.Progress}";
}
