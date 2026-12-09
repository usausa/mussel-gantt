namespace MusselGantt;

using System.Text.Json;

using static MusselGantt.TestData;

public sealed class ModelTests
{
    [Fact]
    public void TasksGetRandomIds()
    {
        var gantt = new Gantt();

        gantt.Add(new GanttTask { Start = S(Nov(2)), Finish = F(Nov(2)) });

        Assert.Matches("^[0-9a-f]{16}$", gantt.Snapshot.Tasks[0].Id);
    }

    [Fact]
    public void WritesThatBreakTheRulesThrowWithoutChange()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Milestone("m", Nov(4)));
        gantt.Add(new GanttResource { Id = "r" });
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.Add(Task("a", Nov(2), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.Add(Task(string.Empty, Nov(2), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2), "missing")));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2), "m")));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(3), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.Add(Milestone("b", Nov(2)) with { Finish = F(Nov(3)) }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Progress = 101 }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Color = "url(x)" }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Assignments = [new("missing")] }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Assignments = [new("r"), new("r")] }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Data = new TestPayload("x", 1) }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)), "missing"));
        Assert.Same(before, gantt.Snapshot);
    }

    [Theory]
    [InlineData("#1a73e8")]
    [InlineData("#abc")]
    [InlineData("tomato")]
    [InlineData("rgb(10, 20, 30)")]
    [InlineData("oklch(70% 0.1 200)")]
    [InlineData("var(--brand-color)")]
    [InlineData("color-mix(in oklch, red 40%, white)")]
    public void CssColorsAreAccepted(string color)
    {
        var gantt = new Gantt();

        gantt.Add(Task("a", Nov(2), Nov(2)) with { Color = color });

        Assert.Equal(color, gantt.Find("a")!.Color);
    }

    [Fact]
    public void DataIsTheTypeOfTheGanttOrJson()
    {
        var gantt = new Gantt { DataType = TestJsonContext.Default.TestPayload };

        gantt.Add(Task("a", Nov(2), Nov(2)) with { Data = new TestPayload("x", 1) });
        gantt.Add(Task("b", Nov(2), Nov(2)) with { Data = JsonElement.Parse("{\"free\":true}") });

        Assert.Equal(new TestPayload("x", 1), gantt.Find("a")!.Data);
        Assert.Throws<GanttException>(() => gantt.Add(Task("c", Nov(2), Nov(2)) with { Data = "text" }));
    }

    [Fact]
    public void TasksAreInsertedBeforeTheirSibling()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2)));

        gantt.Add(Task("b", Nov(2), Nov(2)), "c");

        Assert.Equal(["a", "b", "c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void RowsAndWbsNumbersFollowTheTable()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("h", Nov(2), Nov(2), "g"), Task("b", Nov(2), Nov(2), "h"), Task("c", Nov(2), Nov(2)));
        var snapshot = gantt.Snapshot;

        Assert.Equal(["g", "a", "h", "b", "c"], snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(["1", "1.1", "1.2", "1.2.1", "2"], snapshot.Tasks.Select(x => snapshot.GetWbsNumber(x.Id)));
        Assert.Equal(4, snapshot.GetRowNumber("b"));
        Assert.Equal("b", snapshot.FindByRowNumber(4)?.Id);
        Assert.Equal("b", snapshot.FindByWbsNumber("1.2.1")?.Id);
        Assert.Null(snapshot.FindByRowNumber(6));
        Assert.Equal(2, snapshot.GetLevel("b"));
    }

    [Fact]
    public void TreesAreQueried()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("h", Nov(2), Nov(2), "g"), Task("b", Nov(2), Nov(2), "h"), Task("c", Nov(2), Nov(2)));
        var snapshot = gantt.Snapshot;

        Assert.Equal(["g", "c"], snapshot.TopLevel.Select(static x => x.Id));
        Assert.Equal(["a", "h"], snapshot.GetChildren("g").Select(static x => x.Id));
        Assert.Equal(["a", "h", "b"], snapshot.GetDescendants("g").Select(static x => x.Id));
        Assert.Equal(["h", "g"], snapshot.GetAncestors("b").Select(static x => x.Id));
        Assert.True(snapshot.HasChildren("h"));
        Assert.False(snapshot.HasChildren("b"));
    }

    [Fact]
    public void DurationsAndStatesComeFromTheTask()
    {
        var gantt = Create(Task("a", Nov(6), Nov(9)) with { Progress = 50 }, Milestone("m", Nov(4)) with { Progress = 100 }, Task("b", Nov(7), Nov(8)));
        var snapshot = gantt.Snapshot;

        Assert.Equal(2, snapshot.GetDuration("a"));
        Assert.Equal(0, snapshot.GetDuration("m"));
        Assert.Equal(0, snapshot.GetDuration("b"));
        Assert.Equal(GanttTaskStatus.InProgress, snapshot.GetStatus("a"));
        Assert.Equal(GanttTaskStatus.Completed, snapshot.GetStatus("m"));
        Assert.Equal(GanttTaskStatus.NotStarted, snapshot.GetStatus("b"));
        Assert.Equal(F(Nov(4)), snapshot.Start);
        Assert.Equal(F(Nov(9)), snapshot.Finish);
    }

    [Fact]
    public void DurationsKeepThePartOfADay()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)) with { Finish = At(Nov(3), 12) });

        Assert.Equal(1.5, gantt.Snapshot.GetDuration("a"));
    }

    [Fact]
    public void IndentingMakesTheTaskTheLastChildOfTheSiblingAbove()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("x", Nov(2), Nov(2), "a"), Task("b", Nov(3), Nov(3)));

        gantt.Indent("b");

        Assert.Equal("a", gantt.Find("b")!.ParentId);
        Assert.Equal(["a", "x", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Throws<GanttException>(() => gantt.Indent("a"));
        Assert.Throws<GanttException>(() => gantt.Indent("x"));
    }

    [Fact]
    public void OutdentingTakesTheFollowingSiblingsAsChildren()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("b", Nov(2), Nov(2), "g"), Task("c", Nov(2), Nov(2), "g"), Task("z", Nov(2), Nov(2)));

        gantt.Outdent("b");

        Assert.Equal(["g", "a", "b", "c", "z"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Null(gantt.Find("b")!.ParentId);
        Assert.Equal("b", gantt.Find("c")!.ParentId);
        Assert.Throws<GanttException>(() => gantt.Outdent("z"));
    }

    [Fact]
    public void MovingUpAndDownSwapsSiblingsWithTheirChildren()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("x", Nov(2), Nov(2), "a"), Task("b", Nov(3), Nov(3)));

        gantt.MoveUp("b");

        Assert.Equal(["b", "a", "x"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        gantt.MoveDown("b");
        Assert.Equal(["a", "x", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Throws<GanttException>(() => gantt.MoveUp("a"));
        Assert.Throws<GanttException>(() => gantt.MoveDown("b"));
    }

    [Fact]
    public void MovingSeveralTasksKeepsTheirOrderInOneUndoStep()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("b", Nov(3), Nov(3), "g"), Task("h", Nov(4), Nov(4)), Task("c", Nov(4), Nov(4), "h"), Task("z", Nov(5), Nov(5)));
        var changes = 0;
        gantt.Changed += (_, _) => changes++;

        gantt.Write(null, GanttChangeOrigin.User, static editor => editor.MoveTasks(["b", "z"], "h", "c"));

        Assert.Equal(["g", "a", "h", "b", "z", "c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal("h", gantt.Find("b")!.ParentId);
        Assert.Equal("h", gantt.Find("z")!.ParentId);
        Assert.Equal(1, changes);

        gantt.Undo();

        Assert.Equal(["g", "a", "b", "h", "c", "z"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void TasksCannotMoveUnderThemselves()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("x", Nov(2), Nov(2), "a"));

        Assert.Throws<GanttException>(() => gantt.Move("a", "x"));
        Assert.Throws<GanttException>(() => gantt.Move("a", "a"));
    }

    [Fact]
    public void DeletingRemovesDescendantsAndDependencies()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        GanttChangedEventArgs? args = null;
        gantt.Changed += (_, e) => args = e;

        gantt.Delete(["g"]);

        Assert.Equal(["b", "c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(["g", "a"], args!.DeletedTasks);
        Assert.Equal([new GanttDependencyKey("a", "b")], args.DeletedDependencies);
        Assert.Single(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void GroupValuesCannotBeWritten()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(4), "g"));

        Assert.Throws<GanttException>(() => gantt.SetDates("g", S(Nov(2)), F(Nov(9))));
        Assert.Throws<GanttException>(() => gantt.SetProgress("g", 10));
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("g")! with { Finish = F(Nov(9)) }));
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("g")! with { Kind = GanttTaskKind.Milestone, Finish = F(Nov(3)) }));
        gantt.Replace(gantt.Find("g")! with { Name = "Phase" });
        Assert.Equal("Phase", gantt.Find("g")!.Name);
    }

    [Fact]
    public void GroupsKeepConstraintsButCannotTakeNewOnes()
    {
        var constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(9)));
        var gantt = Create(Task("g", Nov(2), Nov(4)) with { Constraint = constraint }, Task("h", Nov(2), Nov(2)));
        gantt.Add(Task("a", Nov(3), Nov(4), "g"));
        gantt.Add(Task("b", Nov(3), Nov(4), "h"));

        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("g")! with { Constraint = constraint with { Date = F(Nov(10)) } }));
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("h")! with { Constraint = constraint }));
        gantt.Replace(gantt.Find("g")! with { Name = "Phase" });
        Assert.Equal(constraint, gantt.Find("g")!.Constraint);
        gantt.Replace(gantt.Find("g")! with { Constraint = null });
        Assert.Null(gantt.Find("g")!.Constraint);
    }

    [Fact]
    public void UndefinedConstraintTypesAreRefused()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var undefined = new GanttConstraint((GanttConstraintType)99, S(Nov(2)));

        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("a")! with { Constraint = undefined }));
        Assert.Throws<GanttException>(() => gantt.Add(Task("b", Nov(2), Nov(2)) with { Constraint = undefined }));
    }

    [Fact]
    public void ConstraintChangesAreToldAndUndone()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.Replace(gantt.Find("a")! with { Constraint = new GanttConstraint(GanttConstraintType.StartNoLaterThan, S(Nov(5))) });
        gantt.Undo();

        Assert.Equal(GanttChangeParts.Constraint, events[0].GetTaskChanges("a"));
        Assert.Null(gantt.Find("a")!.Constraint);
    }

    [Fact]
    public void DatesAreLinkedAsInTheTable()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)), Milestone("m", Nov(4)));

        gantt.SetStart("a", S(Nov(5)));
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "a"));
        gantt.SetFinish("a", F(Nov(10)));
        Assert.Equal((Nov(5), Nov(10)), DatesOf(gantt, "a"));
        Assert.Throws<GanttException>(() => gantt.SetFinish("a", F(Nov(4))));
        gantt.SetDuration("a", 2);
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "a"));
        gantt.SetDuration("a", 0);
        Assert.Equal(GanttTaskKind.Milestone, gantt.Find("a")!.Kind);
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "a"));
        gantt.SetDuration("m", 3);
        Assert.Equal(GanttTaskKind.Task, gantt.Find("m")!.Kind);
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "m"));
        gantt.SetFinish("a", F(Nov(12)));
        Assert.Equal((Nov(12), Nov(12)), DatesOf(gantt, "a"));
        Assert.Throws<GanttException>(() => gantt.SetDuration("m", 10000));
    }

    [Fact]
    public void TasksOnlyOnDaysOffKeepTheirLength()
    {
        var gantt = Create(Task("a", Nov(7), Nov(8)));

        gantt.SetStart("a", S(Nov(14)));

        Assert.Equal((Nov(14), Nov(15)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void DeletingResourcesRemovesAssignments()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r1", Name = "Ann" });
        gantt.Add(new GanttResource { Id = "r2", Name = "Ben", Color = "#00aa00" });
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("r1"), new("r2")] });
        GanttChangedEventArgs? args = null;
        gantt.Changed += (_, e) => args = e;

        gantt.DeleteResources(["r1"]);

        Assert.Equal(["r2"], gantt.Find("a")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal(GanttChangeParts.Assignments, args!.GetTaskChanges("a"));
        Assert.Equal(["a"], gantt.Snapshot.GetAssignedTasks("r2").Select(static x => x.Id));
        Assert.Equal(["Ben"], gantt.Snapshot.GetAssignedResources("a").Select(static x => x.Name));
    }

    [Fact]
    public void ResourcesKeepTheirOrder()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r1" });
        gantt.Add(new GanttResource { Id = "r3" });

        gantt.Add(new GanttResource { Id = "r2" }, "r3");
        gantt.Replace(new GanttResource { Id = "r2", Name = "Cid", Color = "red" });

        Assert.Equal(["r1", "r2", "r3"], gantt.Snapshot.Resources.Select(static x => x.Id));
        Assert.Equal("Cid", gantt.Snapshot.FindResource("r2")?.Name);
        Assert.Throws<GanttException>(() => gantt.Replace(new GanttResource { Id = "r2", Color = "bad color" }));
        Assert.Throws<GanttException>(() => gantt.Add(new GanttResource { Id = "r1" }));
    }

    [Fact]
    public void CalendarsNeedAWorkingDayAndOneEntryPerDate()
    {
        var gantt = new Gantt();

        Assert.Throws<GanttException>(() => gantt.SetCalendar(new GanttCalendar { WeekDays = Off(Enum.GetValues<DayOfWeek>()) }));
        Assert.Throws<GanttException>(() => gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(3) }, new GanttCalendarDay { Date = Nov(3) }] }));
        gantt.SetCalendar(new GanttCalendar { WeekDays = Off(DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday) });
        Assert.True(gantt.Snapshot.IsWorkingDay(Nov(7)));
    }

    [Fact]
    public void ChangesTellWhatChanged()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);
        var tag = new object();

        gantt.Replace(gantt.Find("a")! with { Name = "Design", Notes = "Line 1\nLine 2" }, new GanttWriteOptions { Tag = tag });
        gantt.SetStatusDate(F(Nov(4)));
        gantt.Replace(gantt.Find("a")!);

        Assert.Equal(2, events.Count);
        Assert.Equal(GanttChangeParts.Name | GanttChangeParts.Notes, events[0].GetTaskChanges("a"));
        Assert.Same(tag, events[0].Tag);
        Assert.Equal(GanttChangeOrigin.Api, events[0].Origin);
        Assert.Equal(events[0].Before.Version + 1, events[0].After.Version);
        Assert.True(events[1].StatusDateChanged);
        Assert.Equal(F(Nov(4)), gantt.Snapshot.StatusDate);
    }

    [Fact]
    public void UpdatesBecomeOneChange()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        using (gantt.BeginUpdate())
        {
            gantt.Add(Task("b", Nov(3), Nov(3)));
            using (gantt.BeginUpdate())
            {
                gantt.Connect(Link("a", "b"));
            }

            gantt.SetProgress("a", 20);
            Assert.Empty(events);
            Assert.False(gantt.CanUndo);
        }

        var e = Assert.Single(events);
        Assert.Equal(["b"], e.AddedTasks);
        Assert.Equal([new GanttDependencyKey("a", "b")], e.AddedDependencies);
        Assert.Equal(GanttChangeParts.Progress, e.GetTaskChanges("a"));
        Assert.True(gantt.CanUndo);
    }

    [Fact]
    public void UpdatesWithoutNetChangeTellNothing()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var before = gantt.Snapshot;
        var events = 0;
        gantt.Changed += (_, _) => events++;

        using (gantt.BeginUpdate())
        {
            gantt.SetProgress("a", 20);
            gantt.SetProgress("a", 0);
        }

        Assert.Equal(0, events);
        Assert.Same(before, gantt.Snapshot);
    }

    [Fact]
    public void ErrorsOfHandlersReachTheWriterAndTheChangeStays()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.Changed += (_, _) => throw new InvalidOperationException("handler");

        Assert.Throws<InvalidOperationException>(() => gantt.SetProgress("a", 20));
        Assert.Equal(20, gantt.Find("a")!.Progress);
    }
}
