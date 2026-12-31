namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class BaselineUpdateTests
{
    [Fact]
    public void OnlyTheSelectedTasksTakeTheirCurrentValues()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(5), Nov(6)), Task("c", Nov(9), Nov(10)));
        var baseline = gantt.Snapshot;
        gantt.SetDates("a", S(Nov(3)), F(Nov(5)));
        gantt.SetDates("b", S(Nov(9)), F(Nov(10)));
        gantt.SetDates("c", S(Nov(11)), F(Nov(12)));

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["c", "a"]);

        Assert.Equal(["a", "b", "c"], updated.Tasks.Select(static x => x.Id));
        Assert.Equal([gantt.Find("a")!, baseline.Find("b")!, gantt.Find("c")!], updated.Tasks);
        var comparison = gantt.Snapshot.CompareWith(updated);
        Assert.Equal((default(GanttVariance), default(GanttVariance)), (comparison.GetVariance("a"), comparison.GetVariance("c")));
        Assert.Equal(gantt.Snapshot.CompareWith(baseline).GetVariance("b"), comparison.GetVariance("b"));
        Assert.Equal(gantt.Snapshot.Version, updated.Version);
        Assert.Equal((3, S(Nov(2))), (baseline.Tasks.Length, baseline.Find("a")!.Start));
    }

    [Fact]
    public void WithoutABaselineOnlyTheSelectedTasksAreInIt()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Task("b", Nov(5), Nov(6), "g"), Task("c", Nov(9), Nov(10)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        var updated = gantt.Snapshot.UpdateBaseline(null, ["c", "b"]);

        Assert.Equal([("b", null), ("c", null)], updated.Tasks.Select(static x => (x.Id, x.ParentId)));
        Assert.Equal(["b>c"], updated.Dependencies.Select(static x => $"{x.PredecessorId}>{x.SuccessorId}"));
        Assert.Null(updated.Find("g"));
    }

    [Fact]
    public void AGroupTakesItsTasksAndLosesTheDeletedOnes()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Task("old", Nov(2), Nov(20), "g"), Task("h", Nov(2), Nov(2)), Task("gone", Nov(2), Nov(13), "h"), Task("b", Nov(2), Nov(3), "h"));
        var baseline = gantt.Snapshot;
        gantt.Delete(["old", "gone"]);
        gantt.SetFinish("a", F(Nov(6)));
        gantt.SetFinish("b", F(Nov(5)));
        gantt.Add(Task("new", Nov(9), Nov(10), "g"));

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["g"]);

        Assert.Equal(["g", "a", "new", "h", "gone", "b"], updated.Tasks.Select(static x => x.Id));
        Assert.Equal((F(Nov(10)), F(Nov(13)), F(Nov(3))), (updated.Find("g")!.Finish, updated.Find("h")!.Finish, updated.Find("b")!.Finish));
    }

    [Fact]
    public void ADeletedTaskStaysWhereItWas()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(2), Nov(4)), Task("gone", Nov(2), Nov(4)), Task("also", Nov(2), Nov(4)), Task("c", Nov(2), Nov(4)));
        var baseline = gantt.Snapshot;
        gantt.Delete(["gone", "also"]);
        gantt.Move("a", null, "c");

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["c"]);

        Assert.Equal(["b", "gone", "also", "a", "c"], updated.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void TheGroupsAboveFollowTheUpdatedTasks()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Task("b", Nov(5), Nov(6), "g"));
        var baseline = gantt.Snapshot;
        gantt.SetDates("a", S(Nov(3)), F(Nov(12)));
        gantt.SetFinish("b", F(Nov(20)));

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["a"]);

        Assert.Equal((S(Nov(3)), F(Nov(12))), (updated.Find("g")!.Start, updated.Find("g")!.Finish));
    }

    [Fact]
    public void ANewTaskGoesUnderTheClosestGroupOfTheBaseline()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Milestone("m", Nov(4), "g"));
        var baseline = gantt.Snapshot;
        gantt.Add(Task("inner", Nov(2), Nov(2), "g"));
        gantt.Add(Task("x", Nov(9), Nov(10), "inner"));
        gantt.Replace(gantt.Find("m")! with { Kind = GanttTaskKind.Task });
        gantt.Add(Task("y", Nov(9), Nov(11), "m"));

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["y", "x"]);

        Assert.Equal([("g", null), ("a", "g"), ("m", "g"), ("y", "g"), ("x", "g")], updated.Tasks.Select(static x => (x.Id, x.ParentId)));
        Assert.Equal(GanttTaskKind.Milestone, updated.Find("m")!.Kind);
    }

    [Fact]
    public void TasksMovedAcrossEachOtherDoNotMakeACycle()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("x", Nov(2), Nov(2), "a"), Task("y", Nov(2), Nov(2), "x"), Task("z", Nov(2), Nov(3), "y"));
        var baseline = gantt.Snapshot;
        gantt.Move("y", null);
        gantt.Move("x", "y");

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["a"]);

        Assert.Equal([("a", null), ("x", null), ("y", "x"), ("z", "y")], updated.Tasks.Select(static x => (x.Id, x.ParentId)));
    }

    [Fact]
    public void DependenciesOfTheSelectedTasksAreTheCurrentOnes()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(6), Nov(6)), Task("d", Nov(9), Nov(9)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        gantt.Connect(Link("c", "d"));
        var baseline = gantt.Snapshot;
        gantt.Disconnect("a", "b");
        gantt.Disconnect("b", "c");
        gantt.Disconnect("c", "d");
        gantt.Connect(Link("d", "b"));

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["b"]);

        Assert.Equal(["c>d", "d>b"], updated.Dependencies.Select(static x => $"{x.PredecessorId}>{x.SuccessorId}"));
    }

    [Fact]
    public void CalendarsAndResourcesAreAddedWithoutChangingTheOldOnes()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(2), Nov(4)));
        gantt.Add(new GanttResource { Id = "r", Name = "old" });
        var baseline = gantt.Snapshot;
        gantt.SetCalendars([gantt.Snapshot.Calendar, new GanttCalendar { Id = "base", WeekDays = Off(DayOfWeek.Friday) }, new GanttCalendar { Id = "own", BaseCalendarId = "base", Days = [new GanttCalendarDay { Date = Nov(4), Kind = GanttDayKind.NonWorking }] }], gantt.Snapshot.Calendar.Id);
        gantt.Add(new GanttResource { Id = "s", Name = "s", ParentId = "r" });
        gantt.Replace(gantt.Find("a")! with { CalendarId = "own", Assignments = [new GanttAssignment("s")] });

        var updated = gantt.Snapshot.UpdateBaseline(baseline, ["a"]);

        Assert.Equal(gantt.Snapshot.GetDuration("a"), updated.GetDuration("a"));
        Assert.Equal([("old", null), ("s", "r")], updated.Resources.Select(static x => (x.Name, x.ParentId)));
        Assert.Equal(3, updated.Calendars.Length);
        Assert.Same(baseline.Find("b"), updated.Find("b"));
    }

    [Fact]
    public void NothingChangesWithoutATaskToUpdate()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var baseline = gantt.Snapshot;
        gantt.Add(Task("b", Nov(2), Nov(4)));

        Assert.Same(baseline, gantt.Snapshot.UpdateBaseline(baseline, []));
        Assert.Same(baseline, gantt.Snapshot.UpdateBaseline(baseline, ["none"]));
        Assert.Empty(gantt.Snapshot.UpdateBaseline(null, ["none"]).Tasks);
    }

    [Theory]
    [InlineData(300)]
    public void EveryMixtureOfTwoVersionsIsAWholeOne(int seeds)
    {
        for (var seed = 1; seed <= seeds; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var baseline = gantt.Snapshot;
            for (var step = 0; step < 40; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                if (random.Next(5) > 0)
                {
                    continue;
                }

                var current = gantt.Snapshot;
                string[] ids = [.. current.Tasks.Select(static x => x.Id).Where(_ => random.Next(6) == 0).Reverse()];
                var updated = current.UpdateBaseline(baseline, ids);
                var context = $"seed {seed}, step {step}";
                var taken = ids.Concat(ids.SelectMany(x => current.GetDescendants(x).Select(static y => y.Id))).ToHashSet();
                foreach (var id in taken)
                {
                    var (task, now) = (updated.Find(id), current.Find(id)!);
                    Assert.True((task is not null) && (task.Start == now.Start) && (task.Finish == now.Finish) && (task.Name == now.Name) && (task.Mode == now.Mode), $"{context}: {id}");
                }

                foreach (var task in updated.Tasks.Where(x => !taken.Contains(x.Id) && !updated.HasChildren(x.Id)))
                {
                    Assert.True(task with { ParentId = null } == baseline.Find(task.Id)! with { ParentId = null }, $"{context}: {task.Id}");
                }

                Assert.All(baseline.Tasks.Where(x => current.Contains(x.Id)), x => Assert.True(updated.Contains(x.Id), $"{context}: {x.Id}"));
                var (read, issues) = Read(gantt.ToJson(updated));
                Assert.True(issues.All(static x => x.Kind is GanttIssueKind.InvalidCalendar), $"{context}: {String.Join(", ", issues.Select(static x => x.Kind))}");
                Assert.Equal(updated.Tasks.Select(static x => (x.Id, x.ParentId, x.Start, x.Finish)), read.Tasks.Select(static x => (x.Id, x.ParentId, x.Start, x.Finish)));
                Assert.Equal(updated.Dependencies.Length, read.Dependencies.Length);
                baseline = random.Next(3) == 0 ? updated : baseline;
            }
        }
    }

    private static (GanttSnapshot Snapshot, ImmutableArray<GanttIssue> Issues) Read(string json)
    {
        var gantt = new Gantt();
        var result = gantt.LoadJson(json);
        return (gantt.Snapshot, result);
    }
}
