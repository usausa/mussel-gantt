namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ScheduleReasonTests
{
    [Fact]
    public void EveryPredecessorThatHoldsTheDateIsAReason()
    {
        var gantt = Create(
            Task("early", Nov(2), Nov(2)),
            Task("start", Nov(2), Nov(4)),
            Task("finish", Nov(4), Nov(6)),
            Task("work", Nov(5), Nov(6)));
        gantt.Connect(Link("early", "work"));
        gantt.Connect(Link("finish", "work", GanttDependencyType.FinishToFinish));
        gantt.Connect(Link("start", "work"));

        var reasons = gantt.Snapshot.GetScheduleReasons("work");

        Assert.Equal(
            [
                new GanttScheduleReason("work", GanttScheduleReasonKind.Predecessor, GanttTaskEnd.Finish, F(Nov(6)), gantt.Snapshot.FindDependency("finish", "work"), null, null),
                new GanttScheduleReason("work", GanttScheduleReasonKind.Predecessor, GanttTaskEnd.Start, S(Nov(5)), gantt.Snapshot.FindDependency("start", "work"), null, null)
            ],
            reasons);
    }

    [Fact]
    public void ThePredecessorOfAGroupIsAReasonOfTheTaskInsideAndTheDateSkipsTheDaysOff()
    {
        var gantt = Create(
            Task("before", Nov(5), Nov(6)),
            Task("g", Nov(2), Nov(2)),
            Task("inside", Nov(2), Nov(3), "g"));
        gantt.Connect(Link("before", "g"));

        var reason = Assert.Single(gantt.Snapshot.GetScheduleReasons("inside"));

        Assert.Equal((GanttScheduleReasonKind.Predecessor, "g", GanttTaskEnd.Start), (reason.Kind, reason.Dependency!.SuccessorId, reason.End));
        Assert.Equal(S(Nov(9)), gantt.Find("inside")!.Start);
        Assert.Equal(0, gantt.Snapshot.Work.Compare(S(Nov(9)), reason.Date));
    }

    [Fact]
    public void TheLinksOfTheTaskAndOfItsGroupComeInTheOrderTheyWereAdded()
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(3)),
            Task("b", Nov(2), Nov(3)),
            Task("g", Nov(4), Nov(4)),
            Task("inside", Nov(4), Nov(5), "g"));
        gantt.Connect(Link("a", "g"));
        gantt.Connect(Link("b", "inside"));

        Assert.Equal(["a", "b"], gantt.Snapshot.GetScheduleReasons("inside").Select(static x => x.Dependency!.PredecessorId));
    }

    [Theory]
    [InlineData(GanttConstraintType.StartNoEarlierThan, 4, GanttTaskEnd.Start)]
    [InlineData(GanttConstraintType.StartNoLaterThan, 4, GanttTaskEnd.Start)]
    [InlineData(GanttConstraintType.MustStartOn, 4, GanttTaskEnd.Start)]
    [InlineData(GanttConstraintType.FinishNoEarlierThan, 5, GanttTaskEnd.Finish)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, 5, GanttTaskEnd.Finish)]
    [InlineData(GanttConstraintType.MustFinishOn, 5, GanttTaskEnd.Finish)]
    public void AConstraintIsAReasonOnlyWhileTheTaskSitsOnItsDate(GanttConstraintType type, int day, GanttTaskEnd end)
    {
        var constraint = new GanttConstraint(type, On(type, Nov(day)));
        var on = Create(Task("a", Nov(4), Nov(5)) with { Constraint = constraint });
        var off = Unscheduled([Task("a", Nov(10), Nov(11)) with { Constraint = constraint }], []);

        Assert.Equal([new GanttScheduleReason("a", GanttScheduleReasonKind.Constraint, end, On(type, Nov(day)), null, constraint, null)], on.Snapshot.GetScheduleReasons("a"));
        Assert.Equal([new GanttScheduleReason("a", GanttScheduleReasonKind.AsPlaced, GanttTaskEnd.Start, S(Nov(10)), null, null, null)], off.Snapshot.GetScheduleReasons("a"));
    }

    [Fact]
    public void APredecessorAndAConstraintOnTheSameDateAreBothReasons()
    {
        var gantt = Create(
            Task("before", Nov(2), Nov(3)),
            Task("a", Nov(4), Nov(5)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(4))) });
        gantt.Connect(Link("before", "a"));

        Assert.Equal([GanttScheduleReasonKind.Predecessor, GanttScheduleReasonKind.Constraint], gantt.Snapshot.GetScheduleReasons("a").Select(static x => x.Kind));
    }

    [Fact]
    public void ManualAndStartedTasksHaveOnlyThatReason()
    {
        var gantt = Create(
            Task("before", Nov(2), Nov(3)),
            Task("manual", Nov(4), Nov(5)),
            Task("started", Nov(4), Nov(5)));
        gantt.Connect(Link("before", "manual"));
        gantt.Connect(Link("before", "started"));
        gantt.Replace(gantt.Find("manual")! with { Mode = GanttTaskMode.Manual, Progress = 10 });
        gantt.Replace(gantt.Find("started")! with { Progress = 10 });

        Assert.Equal([new GanttScheduleReason("manual", GanttScheduleReasonKind.Manual, GanttTaskEnd.Start, S(Nov(4)), null, null, null)], gantt.Snapshot.GetScheduleReasons("manual"));
        Assert.Equal([new GanttScheduleReason("started", GanttScheduleReasonKind.Started, GanttTaskEnd.Start, S(Nov(4)), null, null, null)], gantt.Snapshot.GetScheduleReasons("started"));
    }

    [Fact]
    public void TheReasonsOfAGroupAreTheChildrenAtItsEnds()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(4), "g"),
            Task("inner", Nov(2), Nov(2), "g"),
            Task("deep", Nov(2), Nov(10), "inner"),
            Task("b", Nov(5), Nov(10), "g"));

        Assert.Equal(
            [
                new GanttScheduleReason("g", GanttScheduleReasonKind.Child, GanttTaskEnd.Start, S(Nov(2)), null, null, "a"),
                new GanttScheduleReason("g", GanttScheduleReasonKind.Child, GanttTaskEnd.Start, S(Nov(2)), null, null, "inner"),
                new GanttScheduleReason("g", GanttScheduleReasonKind.Child, GanttTaskEnd.Finish, F(Nov(10)), null, null, "inner"),
                new GanttScheduleReason("g", GanttScheduleReasonKind.Child, GanttTaskEnd.Finish, F(Nov(10)), null, null, "b")
            ],
            gantt.Snapshot.GetScheduleReasons("g"));
    }

    [Fact]
    public void UnknownTasksHaveNoReason() => Assert.Empty(Create(Task("a", Nov(2), Nov(3))).Snapshot.GetScheduleReasons("missing"));

    [Fact]
    public void ThePredecessorsMatchTheTaskPathAfterRandomEdits()
    {
        var checkedReasons = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 10; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                var snapshot = gantt.Snapshot;
                foreach (var task in snapshot.Tasks.Where(x => !snapshot.HasChildren(x.Id)))
                {
                    var reasons = snapshot.GetScheduleReasons(task.Id);
                    var driving = snapshot.GetTaskPath(task.Id).DrivingDependencies.Select(static x => x.Key).ToList();
                    var actual = reasons.Where(static x => x.Kind == GanttScheduleReasonKind.Predecessor).Select(static x => x.Dependency!.Key).ToList();
                    Assert.NotEmpty(reasons);
                    if ((snapshot.SchedulingDirection == GanttSchedulingDirection.Backward) && (task.Mode != GanttTaskMode.AsSoonAsPossible))
                    {
                        Assert.Empty(actual);
                        continue;
                    }

                    Assert.Equal(driving.Where(x => x.SuccessorId == task.Id).ToHashSet(), actual.Where(x => x.SuccessorId == task.Id).ToHashSet());
                    Assert.Subset(driving.ToHashSet(), actual.ToHashSet());
                    checkedReasons += actual.Count;
                }
            }
        }

        Assert.True(checkedReasons > 500, $"{checkedReasons}");
    }
}
