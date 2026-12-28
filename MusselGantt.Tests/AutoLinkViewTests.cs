namespace MusselGantt;

using System.Collections.ObjectModel;

using static MusselGantt.ViewTestData;

public sealed class AutoLinkViewTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public AutoLinkViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData(false, "a>b b>c")]
    [InlineData(true, "a>new new>b b>c")]
    public async Task AnInsertedTaskJoinsTheChainOnlyWhenTheParameterIsOn(bool enabled, string expected)
    {
        var gantt = Chain();
        var view = RenderView(gantt, enabled);

        await Execute(view, GanttCommands.InsertTask, "b");

        Assert.Equal("a new b c d", Rows(gantt));
        Assert.Equal(expected, Links(gantt));
        Assert.Equal(Nov(enabled ? 4 : 3), DatesOf(gantt, "b").Start);
        await Execute(view, GanttCommands.Undo);
        Assert.Equal(("a b c d", "a>b b>c"), (Rows(gantt), Links(gantt)));
        Assert.False(gantt.CanUndo);
    }

    [Theory]
    [InlineData(false, "a>b b>c")]
    [InlineData(true, "a>new new>b b>c")]
    public async Task PastedRowsJoinTheChain(bool enabled, string expected)
    {
        var gantt = Chain();
        var view = RenderView(gantt, enabled);

        await Execute(view, GanttCommands.Copy, "d");
        await Execute(view, GanttCommands.Paste, "b");

        Assert.Equal("a new b c d", Rows(gantt));
        Assert.Equal(expected, Links(gantt));
    }

    [Theory]
    [InlineData(false, "a>b c>d b>c")]
    [InlineData(true, "a>c c>b b>d")]
    public async Task ReorderedRowsLeaveOneChainAndJoinTheOther(bool enabled, string expected)
    {
        var gantt = Chain("d");
        var view = RenderView(gantt, enabled);

        var result = await view.InvokeAsync(() => view.Instance.CommitReorderAsync("a", gantt.Snapshot.Version, 0, new GanttSelection { TaskIds = ["c"], WholeRows = true }));

        Assert.True(result.Accepted);
        Assert.Equal("a c b d", Rows(gantt));
        Assert.Equal(expected, Links(gantt));
    }

    [Fact]
    public async Task MovingUpAndDownKeepsTheOrderOfTheChain()
    {
        var gantt = Chain("d");
        var view = RenderView(gantt);

        await Execute(view, GanttCommands.MoveDown, "b");
        Assert.Equal(("a c b d", "a>c c>b b>d"), (Rows(gantt), Links(gantt)));
        await Execute(view, GanttCommands.MoveUp, "b");
        Assert.Equal(("a b c d", "a>b b>c c>d"), (Rows(gantt), Links(gantt)));
        await Execute(view, GanttCommands.MoveUp, "b", "c");
        Assert.Equal(("b c a d", "b>c a>d"), (Rows(gantt), Links(gantt)));

        var plain = Chain("d");
        var off = RenderView(plain, false);
        await Execute(off, GanttCommands.MoveDown, "b");
        Assert.Equal(("a c b d", "a>b c>d b>c"), (Rows(plain), Links(plain)));
    }

    [Theory]
    [InlineData(GanttCommands.Delete, true, "a>c c>d")]
    [InlineData(GanttCommands.Delete, false, "c>d")]
    [InlineData(GanttCommands.Cut, true, "a>c c>d")]
    [InlineData(GanttCommands.Cut, false, "c>d")]
    public async Task RemovedRowsAreBridgedInOneStep(string command, bool enabled, string expected)
    {
        var gantt = Chain("d");
        var view = RenderView(gantt, enabled);

        await Execute(view, command, "b");

        Assert.Equal(("a c d", expected), (Rows(gantt), Links(gantt)));
        await Execute(view, GanttCommands.Undo);
        Assert.Equal(("a b c d", "a>b b>c c>d"), (Rows(gantt), Links(gantt)));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task ALineSelectedWithTheRowIsDeletedAndNotBridged()
    {
        var gantt = Chain();
        var view = RenderView(gantt);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Delete, new GanttSelection { TaskIds = ["b"], Dependencies = [new GanttDependencyKey("a", "b")] }, null));

        Assert.Equal(("a c d", string.Empty), (Rows(gantt), Links(gantt)));
    }

    [Fact]
    public async Task OutdentingTypingAndCallsFromTheAppLeaveTheLinks()
    {
        var gantt = Create(
            [Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("b", Nov(3), Nov(3), "g"), Task("c", Nov(4), Nov(4)), Task("d", Nov(5), Nov(5))],
            [Link("g", "c"), Link("c", "d")]);
        var view = RenderView(gantt);

        await Execute(view, GanttCommands.Outdent, "b");
        Assert.Equal(["g", "b", "c", "d"], gantt.Snapshot.TopLevel.Select(static x => x.Id));
        await view.InvokeAsync(() => gantt.Add(Task("x", Nov(2), Nov(2)), "d"));
        var result = await view.InvokeAsync(() => view.Instance.CommitCellAsync(null, "Name", "New", gantt.Snapshot.Version, 0, null));

        Assert.True(result.Accepted);
        Assert.Equal("g>c c>d", Links(gantt));
        await view.InvokeAsync(() => gantt.Delete(["c"]));
        Assert.Empty(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public async Task ATaskWhoseDependenciesAreLockedKeepsItsLinksAndTheRowStillMoves()
    {
        var gantt = Chain("d");
        var view = RenderView(gantt, true, static parameters => parameters.Add(static p => p.TaskPermissions, static x => x.Id == "a" ? GanttTaskPermissions.All & ~GanttTaskPermissions.Dependencies : GanttTaskPermissions.All));

        await Execute(view, GanttCommands.InsertTask, "b");
        Assert.Equal(("a new b c d", "a>b b>c c>d"), (Rows(gantt), Links(gantt)));
        await Execute(view, GanttCommands.InsertTask, "c");

        Assert.Equal(("a new b new c d", "a>b b>new new>c c>d"), (Rows(gantt), Links(gantt)));
        Assert.Empty(Reasons());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DependenciesThatTheBoundListCannotHoldAreLeftAndTheTaskIsStillInserted(bool readOnly)
    {
        var gantt = new Gantt();
        var plan = new Plan { Tasks = [Item("1", Nov(2)), Item("2", Nov(3))], Connections = [new PlanLink { From = 1, To = 2 }], FixedLinks = new([new NamedLink { From = "1", To = "2" }]) };
        gantt.Bind(plan, b =>
        {
            b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End));
            if (readOnly)
            {
                b.Dependencies(static x => x.FixedLinks, static d => d.Predecessor(static x => x.From).Successor(static x => x.To));
            }
            else
            {
                b.Dependencies(static x => x.Connections, static d => d.Predecessor(static x => x.From).Successor(static x => x.To));
            }
        });
        var view = RenderView(gantt);

        await Execute(view, GanttCommands.InsertTask, "2");

        Assert.Empty(Reasons());
        Assert.Equal(3, plan.Tasks.Count);
        Assert.Equal("1>2", Links(gantt));
        Assert.Equal(!readOnly, view.Instance.Commands[GanttCommands.InsertSuccessor].IsEnabled);
    }

    [Fact]
    public async Task AnInsertThatPushesTheNextTasksWaitsForThePreview()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Chain();
        var view = RenderView(gantt, true, static parameters => parameters.Add(static p => p.ShowChangePreview, true));

        var canceled = Execute(view, GanttCommands.InsertTask, "b");
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));
        Assert.Equal("a b c d", Rows(gantt));
        await view.InvokeAsync(() => view.Instance.AnswerPreview(false));
        await Settled(canceled);
        Assert.Equal(("a b c d", "b"), (Rows(gantt), view.Instance.Selection.ActiveTaskId));

        var confirmed = Execute(view, GanttCommands.InsertTask, "b");
        await view.WaitForAssertionAsync(() => Assert.Equal(2, controller.Invocations["showPreview"].Count));
        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        await Settled(confirmed);

        Assert.Equal(("a new b c d", "a>new new>b b>c"), (Rows(gantt), Links(gantt)));
        Assert.Equal(gantt.Snapshot.TopLevel[1].Id, view.Instance.Selection.ActiveTaskId);
        await Execute(view, GanttCommands.InsertTask, "d");
        Assert.Equal(2, controller.Invocations["showPreview"].Count);
        Assert.Equal("a new b c new d", Rows(gantt));
    }

    [Theory]
    [InlineData(false, "a>b a>new b>c")]
    [InlineData(true, "a>new new>b b>c")]
    public async Task ASuccessorIsInsertedBelowAndStartsAfterTheTask(bool enabled, string expected)
    {
        var gantt = Chain();
        var view = RenderView(gantt, enabled);

        await Execute(view, GanttCommands.InsertSuccessor, "a");

        var added = gantt.Snapshot.TopLevel[1];
        Assert.Equal(("a new b c d", expected), (Rows(gantt), Links(gantt)));
        Assert.Equal((Nov(3), Nov(3)), DaysOf(gantt, added));
        Assert.Equal(Nov(enabled ? 4 : 3), DatesOf(gantt, "b").Start);
        Assert.Equal((added.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));
        await Execute(view, GanttCommands.Undo);
        Assert.Equal(("a b c d", "a>b b>c"), (Rows(gantt), Links(gantt)));
        Assert.False(gantt.CanUndo);
    }

    [Theory]
    [InlineData(false, "a>b b>c new>c")]
    [InlineData(true, "a>b b>new new>c")]
    public async Task APredecessorIsInsertedAboveAndFinishesBeforeTheTask(bool enabled, string expected)
    {
        var gantt = Chain();
        gantt.SetDates("c", S(Nov(9)), F(Nov(9)));
        gantt.ClearHistory();
        var view = RenderView(gantt, enabled);

        await Execute(view, GanttCommands.InsertPredecessor, "c");

        Assert.Equal(("a b new c d", expected), (Rows(gantt), Links(gantt)));
        Assert.Equal((Nov(6), Nov(6)), DaysOf(gantt, gantt.Snapshot.TopLevel[2]));
        Assert.Equal(Nov(9), DatesOf(gantt, "c").Start);
        await Execute(view, GanttCommands.Undo);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task ASuccessorOfAGroupGoesBelowItsSubtasksAndOneOfTheLastTaskGoesLast()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(5), "g"), Milestone("m", Nov(6))]);
        var view = RenderView(gantt, false);

        await Execute(view, GanttCommands.InsertSuccessor, "g");
        await Execute(view, GanttCommands.InsertSuccessor, "b");
        await Execute(view, GanttCommands.InsertSuccessor, "m");
        await Execute(view, GanttCommands.InsertPredecessor, "m");

        var top = gantt.Snapshot.TopLevel;
        Assert.Equal("g a b new new new m new", Rows(gantt));
        Assert.Equal("g>new b>new new>m m>new", Links(gantt));
        Assert.Equal((Nov(6), Nov(6)), DaysOf(gantt, gantt.Snapshot.GetChildren("g")[2]));
        Assert.Equal((Nov(9), Nov(9)), DaysOf(gantt, top[1]));
        Assert.Equal((Nov(6), Nov(6)), DaysOf(gantt, top[2]));
        Assert.Equal((Nov(9), Nov(9)), DaysOf(gantt, top[4]));
    }

    [Fact]
    public async Task TheLinkIsStillMadeWhenTheTaskBelowIsLocked()
    {
        var gantt = Chain();
        var view = RenderView(gantt, true, static parameters => parameters.Add(static p => p.TaskPermissions, static x => x.Id == "b" ? GanttTaskPermissions.All & ~GanttTaskPermissions.Dependencies : GanttTaskPermissions.All));

        await Execute(view, GanttCommands.InsertSuccessor, "a");
        Assert.Equal("a>b a>new b>c", Links(gantt));

        await view.InvokeAsync(() => view.Instance.SelectAsync(["b"]));
        Assert.False(view.Instance.Commands[GanttCommands.InsertSuccessor].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.InsertPredecessor].IsEnabled);
        Assert.True(view.Instance.Commands[GanttCommands.InsertTask].IsEnabled);
    }

    [Fact]
    public async Task TheLinkedInsertsNeedATaskAParentThatAcceptsItAndAViewThatCanBeEdited()
    {
        var gantt = Sample();
        var view = RenderView(gantt, false, static parameters => parameters.Add(static p => p.TaskPermissions, static x => x.Id == "g" ? GanttTaskPermissions.All & ~GanttTaskPermissions.Other : GanttTaskPermissions.All));
        var commands = view.Instance.Commands;
        Assert.False(commands[GanttCommands.InsertSuccessor].IsEnabled);
        Assert.Empty(commands[GanttCommands.InsertSuccessor].Keys);
        Assert.Empty(commands[GanttCommands.InsertPredecessor].Keys);

        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]));
        Assert.False(commands[GanttCommands.InsertSuccessor].IsEnabled);
        await view.InvokeAsync(() => view.Instance.SelectAsync(["c"]));
        Assert.True(commands[GanttCommands.InsertSuccessor].IsEnabled);
        Assert.True(commands[GanttCommands.InsertPredecessor].IsEnabled);
        var menu = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));
        Assert.Equal(["Insert Task", "Insert Successor", "Insert Predecessor", "Delete"], menu.Select(static x => x.Label).SkipWhile(static x => x != "Insert Task").Take(4));

        var readOnly = RenderView(gantt, true, static parameters => parameters.Add(static p => p.ReadOnly, true));
        await readOnly.InvokeAsync(() => readOnly.Instance.SelectAsync(["c"]));
        Assert.False(readOnly.Instance.Commands[GanttCommands.InsertSuccessor].IsEnabled);
        Assert.False(readOnly.Instance.Commands[GanttCommands.InsertPredecessor].IsEnabled);
    }

    [Fact]
    public async Task ALinkedInsertBeforeTheFirstDateIsRefused()
    {
        var first = new DateOnly(1, 1, 1);
        var gantt = Create([Task("a", first, first)]);
        var view = RenderView(gantt);

        await Execute(view, GanttCommands.InsertPredecessor, "a");

        Assert.Equal("a", Rows(gantt));
        Assert.DoesNotContain("changed", Assert.Single(Reasons()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APredecessorBetweenTasksWithoutRoomPushesTheTask()
    {
        var gantt = Chain();
        var view = RenderView(gantt);

        await Execute(view, GanttCommands.InsertPredecessor, "b");

        Assert.Equal(("a new b c d", "a>new new>b b>c"), (Rows(gantt), Links(gantt)));
        Assert.Equal((Nov(3), Nov(3)), DaysOf(gantt, gantt.Snapshot.TopLevel[1]));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "b"));
    }

    [Theory]
    [InlineData(GanttCommands.InsertTask, "b", "a c d")]
    [InlineData(GanttCommands.InsertSuccessor, "a", "b c d")]
    public async Task AnInsertWhoseTaskIsGoneWhenThePreviewIsConfirmedIsRefused(string command, string id, string expected)
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Chain();
        var view = RenderView(gantt, true, static parameters => parameters.Add(static p => p.ShowChangePreview, true));

        var pending = Execute(view, command, id);
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));
        await view.InvokeAsync(() => gantt.Delete([id]));
        await Settled(pending);

        Assert.Equal(expected, Rows(gantt));
        Assert.Equal(["The schedule has changed. Try again."], Reasons());
    }

    private static Gantt Chain(string? last = null)
    {
        var links = new List<GanttDependency> { Link("a", "b"), Link("b", "c") };
        if (last is not null)
        {
            links.Add(Link("c", last));
        }

        return Create([Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)), Task("d", Nov(5), Nov(5))], links);
    }

    private static PlanTask Item(string id, DateOnly date) => new() { Id = id, Begin = date, End = date };

    private static string Label(string id) => id.Length > 1 ? "new" : id;

    private static string Rows(Gantt gantt) => String.Join(' ', gantt.Snapshot.Tasks.Select(static x => Label(x.Id)));

    private static string Links(Gantt gantt) => String.Join(' ', gantt.Snapshot.Dependencies.OrderBy(x => gantt.Snapshot.RowOf(x.PredecessorId)).ThenBy(static x => Label(x.SuccessorId), StringComparer.Ordinal).Select(static x => $"{Label(x.PredecessorId)}>{Label(x.SuccessorId)}"));

    private IEnumerable<string> Reasons() =>
        module.Invocations["showReason"].Select(static x => (string)x.Arguments[0]!);

    private static Task Settled(Task task) => task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, ids.Length == 0 ? null : new GanttSelection { TaskIds = [.. ids], ActiveTaskId = ids[0], WholeRows = true }, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, bool enabled = true, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.AutoLinkEnabled, enabled);
            configure?.Invoke(parameters);
        });

    private sealed class Plan
    {
        public List<PlanTask> Tasks { get; set; } = [];

        public List<PlanLink> Connections { get; set; } = [];

        public required ReadOnlyCollection<NamedLink> FixedLinks { get; init; }
    }

    private sealed class PlanTask
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }
    }

    private sealed class NamedLink
    {
        public string From { get; set; } = string.Empty;

        public string To { get; set; } = string.Empty;
    }

    private sealed class PlanLink
    {
        public int From { get; set; }

        public int To { get; set; }
    }
}
