namespace MusselGantt;

using System.Collections.ObjectModel;
using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class AssignTests : BunitContext
{
    private const string Changed = "The schedule has changed. Try again.";

    private const string NotAllowed = "This task can't be changed.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public AssignTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task APersonDroppedOnATaskIsAddedToItsResourcesInOneStep()
    {
        var gantt = Staffed();
        GanttTaskChangingEventArgs? changing = null;
        GanttTaskChangedEventArgs? changed = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskChanging, e => changing = e)
            .Add(static p => p.TaskChanged, e => changed = e));

        var result = await Assign(view, Kim(50), "b");

        Assert.True(result.Accepted);
        Assert.Equal("lee:100,kim:50", Assigned(gantt, "b"));
        Assert.Equal(GanttOperation.Assign, changing!.Operation);
        Assert.Equal(["b"], changing.TaskIds);
        Assert.Equal(GanttOperation.Assign, changed!.Operation);
        Assert.Equal(["b"], changed.TaskIds);

        await Execute(view, GanttCommands.Undo);

        Assert.Equal("lee:100", Assigned(gantt, "b"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task APersonTheGanttDoesNotHaveIsAddedWithTheNameAndColorOfTheSourceInTheSameStep()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        var result = await Assign(view, new AssignRequest("new", "Park", "#eb6834", 100, null, -1, -1), "b");

        Assert.True(result.Accepted);
        Assert.Equal("lee:100,new:100", Assigned(gantt, "b"));
        var added = gantt.Snapshot.FindResource("new")!;
        Assert.Equal(("Park", "#eb6834", null), (added.Name, added.Color, added.ParentId));
        Assert.Equal("new", gantt.Snapshot.Resources[^1].Id);

        await Execute(view, GanttCommands.Undo);

        Assert.Null(gantt.Snapshot.FindResource("new"));
        Assert.Equal("lee:100", Assigned(gantt, "b"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task ANewPersonWithoutANameAndWithAnUnsafeColorGetsNeither()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        await Assign(view, new AssignRequest("new", null, "red; position: fixed", 100, null, -1, -1), "b");

        var added = gantt.Snapshot.FindResource("new")!;
        Assert.Equal((string.Empty, null), (added.Name, added.Color));
    }

    [Theory]
    [InlineData("kim", "Kim", "'Kim' is already assigned to this task.")]
    [InlineData("bare", null, "'bare' is already assigned to this task.")]
    public async Task APersonAlreadyOnTheTaskIsRefusedAndTheUnitsStay(string id, string? name, string expected)
    {
        var gantt = Staffed();
        gantt.Add(new GanttResource { Id = "bare", Name = string.Empty });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new GanttAssignment("kim"), new GanttAssignment("bare")] });
        var snapshot = gantt.Snapshot;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, e => rejected = e));
        var request = new AssignRequest(id, name, null, 50, "a", -1, -1);

        var drag = view.Instance.DragAssign(request);
        var result = await Assign(view, request, "a");

        Assert.Equal((expected, false, expected), (drag.Reason, result.Accepted, result.Reason));
        Assert.Null(drag.Task);
        Assert.Equal((GanttOperation.Assign, GanttReasonKind.AlreadyAssigned), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Same(snapshot, gantt.Snapshot);
    }

    [Fact]
    public async Task ATaskWithoutTheOtherPermissionIsRefused()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "b" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var drag = view.Instance.DragAssign(Kim() with { TaskId = "b" });
        var refused = await Assign(view, Kim(), "b");
        var taken = await Assign(view, Kim(), "c", refused.Rejections);

        Assert.Equal((NotAllowed, false, NotAllowed), (drag.Reason, refused.Accepted, refused.Reason));
        Assert.True(taken.Accepted);
        Assert.Equal(("lee:100", "kim:100"), (Assigned(gantt, "b"), Assigned(gantt, "c")));
    }

    [Theory]
    [InlineData("readOnly", false)]
    [InlineData("off", false)]
    [InlineData("table", true)]
    public async Task AViewWithoutTheTimelineTakesAPersonAndAReadOnlyViewAndAViewWithDropsOffDoNot(string kind, bool taken)
    {
        var gantt = Staffed();
        var view = RenderView(gantt, parameters => _ = kind switch
        {
            "readOnly" => parameters.Add(static p => p.ReadOnly, true),
            "off" => parameters.Add(static p => p.DropEnabled, false),
            _ => parameters.Add(static p => p.Layout, GanttLayout.Table)
        });
        var state = ((JsonElement)module.Invocations["attach"][0].Arguments[3]!).GetProperty("state");

        var drag = view.Instance.DragAssign(Kim() with { TaskId = "b" });
        var result = await Assign(view, Kim(), "b");

        Assert.Equal(taken, state.GetProperty("assigns").GetBoolean());
        Assert.False(state.GetProperty("drops").GetBoolean());
        Assert.Equal((taken, taken ? null : NotAllowed, taken ? null : NotAllowed), (result.Accepted, result.Reason, drag.Reason));
        Assert.Equal(taken, drag.Dates is not null);
        Assert.Empty(drag.Ghosts);
        Assert.Empty(drag.Links);
    }

    [Fact]
    public async Task TheAnswerOfTheDragIsWhatTheDropDoesWithTheDaysOffOfThePerson()
    {
        var gantt = Staffed();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "short", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Thursday }, new GanttCalendarWeekDay { Day = DayOfWeek.Friday }, new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }] }], GanttCalendar.Default.Id);
        gantt.Replace(gantt.Snapshot.FindResource("kim")! with { CalendarId = "short" });
        gantt.Connect(Link("c", "d"));
        var view = RenderView(gantt);
        var before = gantt.Find("c")!;
        var request = Kim() with { TaskId = "c" };

        var drag = view.Instance.DragAssign(request);
        var same = view.Instance.DragAssign(request);
        Assert.Equal(before, gantt.Find("c"));
        var result = await Assign(view, Kim(), "c");

        Assert.True(result.Accepted);
        var after = gantt.Find("c")!;
        Assert.True(after.Finish > before.Finish);
        Assert.Equal([TimePlace.Minutes(after.Start), TimePlace.Minutes(after.Finish)], drag.Dates!.Times);
        Assert.Equal(["c", "d"], drag.Ghosts.Select(static x => x.Id));
        Assert.Equal(drag.Ghosts, same.Ghosts);
        Assert.Equal(("c", "c", "d"), (drag.Task!.Id, Assert.Single(drag.Links).From, drag.Links[0].To));

        gantt.Undo();
        view.Render(static parameters => parameters.Add(static p => p.Layout, GanttLayout.Table));
        var table = view.Instance.DragAssign(request);
        Assert.Equal(drag.Dates.Times, table.Dates!.Times);
        Assert.Empty(table.Ghosts);
        Assert.Empty(table.Links);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AReadOnlyListOfTasksTakesAPersonAndAReadOnlyListOfAssignmentsDoesNot(bool both)
    {
        var plan = new FixedPlan { Jobs = new ReadOnlyCollection<Job>([new Job { Id = 1, Name = "a", Begin = Nov(2), End = Nov(3) }]), Duties = new ReadOnlyCollection<Duty>([]) };
        var gantt = new Gantt();
        gantt.Bind(plan, b =>
        {
            b.Resources(static x => x.Members, static r => r.Id(static x => x.Id).Name(static x => x.Name).Create = static () => new Member())
                .Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Name(static x => x.Name).Start(static x => x.Begin).Finish(static x => x.End));
            if (both)
            {
                b.Assignments(static x => x.Duties, static a => a.Task(static x => x.JobId).Resource(static x => x.MemberId).Create = static () => new Duty());
            }
        });
        var view = RenderView(gantt);
        var state = ((JsonElement)module.Invocations["attach"][0].Arguments[3]!).GetProperty("state");
        var request = new AssignRequest("7", "Park", null, 100, null, -1, -1) { TaskId = "1" };

        var drag = view.Instance.DragAssign(request);
        var result = await Assign(view, request, "1");

        Assert.Equal((true, false), (state.GetProperty("assigns").GetBoolean(), state.GetProperty("drops").GetBoolean()));
        Assert.Equal((!both, both ? NotAllowed : null, both ? NotAllowed : null), (result.Accepted, result.Reason, drag.Reason));
        Assert.Equal(both ? string.Empty : "7:100", Assigned(gantt, "1"));
        Assert.Equal(both ? [] : [(7, "Park")], plan.Members.Select(static x => (x.Id, x.Name)));
    }

    [Fact]
    public async Task AGroupTakesAPersonAndItsDatesStay()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        var drag = view.Instance.DragAssign(Kim() with { TaskId = "g" });
        var result = await Assign(view, Kim(), "g");

        Assert.True(result.Accepted);
        Assert.Equal("kim:100", Assigned(gantt, "g"));
        Assert.Empty(drag.Ghosts);
        Assert.Equal("g", drag.Task!.Id);
    }

    [Theory]
    [InlineData(GanttViewMode.Tasks, false)]
    [InlineData(GanttViewMode.Resources, false)]
    [InlineData(GanttViewMode.Tasks, true)]
    public async Task ARowWithoutATaskIdFindsItsTaskUnlessTheRowsChanged(GanttViewMode mode, bool stale)
    {
        var gantt = Staffed();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ViewMode, mode).Add(static p => p.ShowTotalRow, true));
        var ids = view.FindAll(".mussel-gantt-table .mussel-gantt-row").Select(static x => x.GetAttribute("data-id")).ToArray();
        var row = Array.IndexOf(ids, "c");
        var stamp = Stamp(view) - (stale ? 1 : 0);

        var drag = view.Instance.DragAssign(Kim() with { Row = row, RowStamp = stamp });
        var result = await Assign(view, Kim() with { Row = row, RowStamp = stamp }, null);

        Assert.Equal(stale ? null : "c", drag.Task?.Id);
        Assert.Null(drag.Reason);
        Assert.Equal((!stale, stale ? Changed : null), (result.Accepted, result.Reason));
        Assert.Equal(stale ? string.Empty : "kim:100", Assigned(gantt, "c"));
    }

    [Fact]
    public async Task ARowThatIsNotATaskAndATaskThatIsGoneAreRefused()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        var drag = view.Instance.DragAssign(Kim() with { Row = 0, RowStamp = Stamp(view) });
        var person = await Assign(view, Kim() with { Row = 0, RowStamp = Stamp(view) }, null);
        var beyond = await Assign(view, Kim() with { Row = 1000, RowStamp = Stamp(view) }, null, person.Rejections);
        var above = await Assign(view, Kim() with { Row = -1, RowStamp = Stamp(view) }, null, beyond.Rejections);
        var gone = await Assign(view, Kim(), "gone", above.Rejections);

        Assert.Equal((null, null), (drag.Task, drag.Reason));
        Assert.Equal([Changed, Changed, Changed, Changed], [person.Reason, beyond.Reason, above.Reason, gone.Reason]);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task TheCorrectorTheValidatorAndTheEventSeeAnAssign()
    {
        var gantt = Staffed();
        var corrected = new List<GanttOperation>();
        var validated = new List<(GanttOperation, string)>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, context =>
            {
                corrected.Add(context.Operation);
                return context.After with { Notes = "checked" };
            })
            .Add(static p => p.TaskValidator, context =>
            {
                validated.Add((context.Operation, String.Join(',', context.TaskIds)));
                return context.Changes.After.Find(context.TaskIds[0])!.Assignments.Length > 1 ? "Full" : null;
            })
            .Add(static p => p.TaskChanging, e =>
            {
                e.Cancel = e.TaskIds.Contains("d");
                e.Reason = "Locked";
            }));

        var full = await Assign(view, Kim(), "b");
        var taken = await Assign(view, Kim(), "c", full.Rejections);
        var locked = await Assign(view, Kim(), "d", taken.Rejections);

        Assert.Equal([GanttOperation.Assign, GanttOperation.Assign, GanttOperation.Assign], corrected);
        Assert.Equal([(GanttOperation.Assign, "b"), (GanttOperation.Assign, "c"), (GanttOperation.Assign, "d")], validated);
        Assert.Equal(("Full", null, "Locked"), (full.Reason, taken.Reason, locked.Reason));
        Assert.Equal(("lee:100", "kim:100", string.Empty), (Assigned(gantt, "b"), Assigned(gantt, "c"), Assigned(gantt, "d")));
        Assert.Equal("checked", gantt.Find("c")!.Notes);
    }

    private static AssignRequest Kim(int units = 100) => new("kim", "Kim", null, units, null, -1, -1);

    private static Gantt Staffed()
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "kim", Name = "Kim" });
            gantt.Add(new GanttResource { Id = "lee", Name = "Lee" });
            gantt.Add(Task("g", Nov(2), Nov(2)));
            gantt.Add(Task("a", Nov(2), Nov(3), "g") with { Assignments = [new GanttAssignment("kim")] });
            gantt.Add(Task("b", Nov(4), Nov(5), "g") with { Assignments = [new GanttAssignment("lee")] });
            gantt.Add(Task("c", Nov(2), Nov(6)));
            gantt.Add(Task("d", Nov(9), Nov(10)));
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static string Assigned(Gantt gantt, string id) => String.Join(',', gantt.Find(id)!.Assignments.Select(static x => $"{x.ResourceId}:{x.Units}"));

    private static Task<ScriptCommitResult> Assign(IRenderedComponent<MusselGanttView> view, AssignRequest request, string? id, int seen = 0) =>
        view.InvokeAsync(() => view.Instance.CommitAssignAsync(request with { TaskId = id ?? request.TaskId }, seen, null));

    private static int Stamp(IRenderedComponent<MusselGanttView> view) => Int32.Parse(view.Find(".mussel-gantt").GetAttribute("data-row-stamp")!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? parameters = null) =>
        Render<MusselGanttView>(builder =>
        {
            builder.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            parameters?.Invoke(builder);
        });

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string command) => view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(command, null, null));

    private sealed class FixedPlan
    {
        public List<Member> Members { get; } = [];

        public required ReadOnlyCollection<Job> Jobs { get; init; }

        public required ReadOnlyCollection<Duty> Duties { get; init; }
    }

    private sealed class Member
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    private sealed class Job
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }
    }

    private sealed class Duty
    {
        public int JobId { get; set; }

        public int MemberId { get; set; }
    }
}
