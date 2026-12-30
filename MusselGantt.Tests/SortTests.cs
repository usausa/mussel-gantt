namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class SortTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public SortTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData("Number", "x g a b c m", "m g c b a x")]
    [InlineData("Name", "m g b a c x", "x g c a b m")]
    [InlineData("Duration", "m x g a c b", "g b a c x m")]
    [InlineData("Start", "m g a b c x", "x g c b a m")]
    [InlineData("Finish", "m x g a b c", "g b c a x m")]
    [InlineData("Predecessors", "x g c b a m", "x g b c a m")]
    [InlineData("Resources", "x g c a b m", "x g a c b m")]
    [InlineData("Progress", "m g c b a x", "x g a b c m")]
    [InlineData("Mode", "x g b c a m", "x g a b c m")]
    [InlineData("Notes", "x g c b a m", "x g b c a m")]
    [InlineData("Slack", "g b c a m x", "m g a b c x")]
    [InlineData("BaselineStart", "m g a b c x", "g c b a m x")]
    [InlineData("BaselineFinish", "m g a c b x", "g b c a m x")]
    [InlineData("StartVariance", "m g a b c x", "g c a b m x")]
    [InlineData("FinishVariance", "m g a b c x", "g c a b m x")]
    [InlineData("Deadline", "m x g c a b", "m x g c a b")]
    [InlineData("Constraint", "x g a b c m", "x g b a c m")]
    [InlineData("ConstraintDate", "x g a b c m", "x g b a c m")]
    [InlineData("Calendar", "x g b a c m", "x g b a c m")]
    [InlineData("IgnoreResourceCalendars", "x m g a c b", "x m g b a c")]
    public void EachColumnSortsTheTasksOfAGroupByItsValueWithTheEmptyOnesLast(string column, string ascending, string descending)
    {
        var gantt = Values(out var baseline);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.SortBy, column).Add(p => p.Baseline, baseline));

        Assert.Equal(ascending, Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.SortMode, GanttSortMode.Descending));

        Assert.Equal(descending, Shown(view));
    }

    [Fact]
    public void ARandomTreeIsShownInTheOrderOfItsSiblingsAndEveryRowIsFoundWhereItIsShown()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var snapshot = random.CreateGantt(40).Snapshot;
            var ids = snapshot.Tasks.Select(static x => x.Id).ToArray();
            var options = new RowOptions(ids.Where(_ => random.Next(6) == 0).ToHashSet(StringComparer.Ordinal))
            {
                Total = random.Next(2) == 0,
                Empty = random.Next(2) == 0,
                Filtered = random.Next(2) == 0 ? ids.Where(_ => random.Next(3) == 0).ToHashSet(StringComparer.Ordinal) : null
            };
            var descending = random.Next(2) == 0;
            var plain = new RowLayout(snapshot, options);
            var layout = new RowLayout(snapshot, options with { Sort = RowSort.Of(snapshot, x => snapshot.Tasks[x].Progress, descending, English.CompareInfo) });
            var shown = Enumerable.Range(0, plain.Count).Select(x => plain[x]).Where(static x => x >= 0).ToHashSet();
            int[] expected = [.. options.Total ? [RowLayout.TotalRow] : (int[])[], .. Children(-1), .. options.Empty ? [RowLayout.EmptyRow] : (int[])[]];

            Assert.Equal(expected, Enumerable.Range(0, layout.Count).Select(x => layout[x]));
            Assert.Equal(plain.FilteredCount, layout.FilteredCount);
            for (var row = 0; row < ids.Length; row++)
            {
                var anchor = plain.AnchorOf(row);
                Assert.Equal(anchor < 0 ? -1 : Array.IndexOf(expected, plain[anchor]), layout.AnchorOf(row));
                Assert.Equal(plain.CanToggle(row), layout.CanToggle(row));
            }

            IEnumerable<int> Children(int parent)
            {
                var children = Enumerable.Range(0, ids.Length).Where(x => shown.Contains(x) && (snapshot.ParentAt(x) == parent));
                return (descending ? children.OrderByDescending(x => snapshot.Tasks[x].Progress) : children.OrderBy(x => snapshot.Tasks[x].Progress)).SelectMany(x => Children(x).Prepend(x));
            }
        }
    }

    [Fact]
    public async Task RowsStayWhereTheyAreUntilTheSortIsAppliedAgain()
    {
        var gantt = Letters();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));
        Assert.Equal("z g c b a", Shown(view));

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("a")! with { Name = "zz" }));
        view.Render(static parameters => parameters.Add(static p => p.SortBy, "Name"));
        Assert.Equal("z g c b a", Shown(view));

        await Execute(view, GanttCommands.ReapplySort);
        Assert.Equal("z g a c b", Shown(view));
        Assert.Equal(["5", "1", "2", "4", "3"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id] .mussel-gantt-number").Select(static x => x.TextContent));

        await view.InvokeAsync(() => gantt.Delete(["c"]));
        await view.InvokeAsync(gantt.Undo);
        Assert.Equal("z g a c b", Shown(view));
    }

    [Fact]
    public async Task LoadingAppliesTheSortAgainAndRenamingKeepsIt()
    {
        var gantt = Letters();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));

        await view.InvokeAsync(() => gantt.RenameTask("b", "1"));
        Assert.Equal("z g c 1 a", Shown(view));

        await view.InvokeAsync(() => gantt.LoadJson(Create([Task("p", Nov(2), Nov(3)), Task("q", Nov(2), Nov(3))]).ToJson()));
        Assert.Equal("q p", Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.Gantt, Letters()));
        Assert.Equal("z g c b a", Shown(view));
    }

    [Fact]
    public async Task AddedTasksStandAboveTheNextTaskOfTheModelOrLast()
    {
        var gantt = Letters();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));

        await view.InvokeAsync(() => gantt.Add(Task("n", Nov(2), Nov(3), "g"), beforeId: "b"));
        await view.InvokeAsync(() => gantt.Add(Task("m", Nov(2), Nov(3), "g"), beforeId: "n"));
        await view.InvokeAsync(() => gantt.Add(Task("e", Nov(2), Nov(3), "g")));

        Assert.Equal("z g c m n b a e", Shown(view));
    }

    [Theory]
    [InlineData(GanttCommands.InsertTask, "z g c + b a", "a + b c")]
    [InlineData(GanttCommands.InsertPredecessor, "z g c + b a", "a + b c")]
    [InlineData(GanttCommands.InsertSuccessor, "z g c b + a", "+ a b c")]
    [InlineData(GanttCommands.Paste, "z g c + b a", "a + b c")]
    public async Task InsertedRowsStandBetweenTheRowsTheUserSees(string command, string shown, string model)
    {
        var gantt = Letters();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));
        await Select(view, "a");
        await Execute(view, GanttCommands.Copy);
        await Select(view, "b");

        await Execute(view, command);

        Assert.Equal(shown, Marked(Shown(view)));
        Assert.Equal(model, Marked(String.Join(' ', gantt.Snapshot.GetChildren("g").Select(static x => x.Id))));
    }

    [Theory]
    [InlineData(3, "z g c b + a")]
    [InlineData(1, "z g + c b a")]
    [InlineData(-1, "+ z g c b a")]
    public async Task ADroppedTaskStandsBelowTheRowItIsDroppedOn(int row, string shown)
    {
        var gantt = Letters();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));

        await view.InvokeAsync(() => view.Instance.CommitDropAsync(new(new ScriptDropItem(null, "New", null, null, null), Nov(4).DayNumber, false, row, Stamp(view)), 0, null));

        Assert.Equal(shown, Marked(Shown(view)));
    }

    [Fact]
    public async Task TheTreeAndTheReorderCommandsWaitWhileSorted()
    {
        var gantt = Letters();
        var controller = module.SetupModule("attach", static _ => true);
        controller.Mode = JSRuntimeMode.Loose;
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name"));
        await Select(view, "b");
        string[] commands = [GanttCommands.Indent, GanttCommands.Outdent, GanttCommands.MoveUp, GanttCommands.MoveDown];

        Assert.All(commands, x => Assert.False(view.Instance.Commands[x].IsEnabled));
        Assert.NotNull(view.Instance.ReorderTargets(null).Reason);
        Assert.Equal(false, controller.Invocations["setMovable"][^1].Arguments[0]);

        await Execute(view, GanttCommands.ClearSort);

        Assert.All(commands, x => Assert.True(view.Instance.Commands[x].IsEnabled));
        Assert.Null(view.Instance.ReorderTargets(null).Reason);
        Assert.Equal(true, controller.Invocations["setMovable"][^1].Arguments[0]);
        Assert.Equal("g a b c z", Shown(view));
    }

    [Fact]
    public async Task TheMenuSortsByTheColumnAndTheHeadingShowsIt()
    {
        var reports = new List<string>();
        var view = RenderView(Letters(), parameters => parameters
            .Add(static p => p.Columns, [.. GanttColumn.Defaults, new GanttColumn { Kind = GanttColumnKind.Custom, Key = "plain" }, new GanttColumn { Kind = GanttColumnKind.Custom, Key = "rank", SortValue = static x => x.Id == "b" ? null : -x.Id[0] }])
            .Add(p => p.SortByChanged, x => reports.Add($"by {x}"))
            .Add(p => p.SortModeChanged, x => reports.Add($"mode {x}")));
        Assert.Empty(view.FindAll(".mussel-gantt-sort"));
        Assert.False(view.Instance.Commands[GanttCommands.ClearSort].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.SortAscending].IsChecked);

        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.SortDescending, "Name", null));

        Assert.Equal("z g c b a", Shown(view));
        Assert.Contains("mussel-gantt-sort-descending", view.Find("[data-col='Name'] .mussel-gantt-sort").ClassName, StringComparison.Ordinal);
        Assert.Equal(["by Name", "mode Descending"], reports);
        Assert.Equal([(GanttCommands.SortAscending, true, false), (GanttCommands.SortDescending, true, true), (GanttCommands.ClearSort, true, null)], await SortItemsAsync("Name"));
        Assert.Equal([(GanttCommands.SortAscending, false, false), (GanttCommands.SortDescending, false, false), (GanttCommands.ClearSort, true, null)], await SortItemsAsync("plain"));

        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.SortAscending, "rank", null));

        Assert.Equal("z g c a b", Shown(view));
        Assert.Equal("mussel-gantt-sort", view.Find("[data-col='rank'] .mussel-gantt-sort").ClassName);

        await Execute(view, GanttCommands.ClearSort);

        Assert.Empty(view.FindAll(".mussel-gantt-sort"));
        Assert.Equal(["by Name", "mode Descending", "by rank", "mode Ascending", "by "], reports);

        async Task<(string, bool, bool?)[]> SortItemsAsync(string column) =>
            [.. (await view.InvokeAsync(() => view.Instance.MenuAsync("column", column, null)).ConfigureAwait(true)).Take(3).Select(static x => (x.Name, x.Enabled, x.Checked))];
    }

    [Fact]
    public async Task ABoundSortFollowsTheAppAndAPassedOneStaysWithTheUser()
    {
        var modes = new List<GanttSortMode>();
        var by = "Name";
        var mode = GanttSortMode.Ascending;
        IRenderedComponent<MusselGanttView>? view = null;
        void Pass() => view!.Render(parameters => parameters.Add(static p => p.SortBy, by).Add(static p => p.SortMode, mode));
        view = RenderView(Letters(), parameters => parameters
            .Add(static p => p.SortBy, by)
            .Add(static p => p.SortMode, mode)
            .Add(p => p.SortByChanged, x =>
            {
                by = x!;
                Pass();
                modes.Add(Shown(view!) == "z g c b a" ? GanttSortMode.Descending : GanttSortMode.Ascending);
            })
            .Add(p => p.SortModeChanged, x =>
            {
                mode = x;
                Pass();
            }));

        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.SortDescending, "Number", null));

        Assert.Equal([GanttSortMode.Descending], modes);
        Assert.Equal(("Number", GanttSortMode.Descending), (by, mode));
        Assert.Equal("z g c b a", Shown(view));

        var passed = RenderView(Letters(), static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));
        await Execute(passed, GanttCommands.ClearSort);
        passed.Render(static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));

        Assert.Equal("g a b c z", Shown(passed));
    }

    [Fact]
    public async Task ABoundSettingTheAppDoesNotTakeGoesBack()
    {
        var view = RenderView(Letters(), static parameters => parameters
            .Add(static p => p.SortBy, null)
            .Add(static p => p.SortMode, GanttSortMode.Ascending)
            .Add(static p => p.FrozenColumns, 1)
            .Add(static p => p.SortByChanged, static _ => { })
            .Add(static p => p.SortModeChanged, static _ => { })
            .Add(static p => p.FrozenColumnsChanged, static _ => { }));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.SortDescending, "Name", null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.FreezeColumns, "Name", null));

        view.Render(static parameters => parameters.Add(static p => p.SortBy, "Name"));
        Assert.Equal("g a b c z", Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.SortBy, null).Add(static p => p.FrozenColumns, 1));
        Assert.Equal("g a b c z", Shown(view));
        Assert.Empty(view.FindAll(".mussel-gantt-sort"));
        Assert.Single(view.FindAll(".mussel-gantt-header .mussel-gantt-frozen .mussel-gantt-colhead"));
    }

    [Fact]
    public async Task AnAppThatGivesTheSameColumnAgainKeepsTheRowsAsTheyWere()
    {
        var view = RenderView(Letters(), static parameters => parameters.Add(static p => p.SortBy, null).Add(static p => p.SortByChanged, static _ => { }));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.SortAscending, "Name", null));

        view.Render(static parameters => parameters.Add(static p => p.SortBy, null));

        Assert.Equal("g a b c z", Shown(view));
        Assert.Empty(view.FindAll(".mussel-gantt-sort"));
    }

    [Fact]
    public void NamesAreSortedInTheOrderOfTheCulture()
    {
        var gantt = Create([Task("1", Nov(2), Nov(3)) with { Name = "\u00e4" }, Task("2", Nov(2), Nov(3)) with { Name = "z" }]);

        Assert.Equal("1 2", Shown(RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name"))));
        Assert.Equal("2 1", Shown(Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, gantt).Add(static p => p.SortBy, "Name").Add(static p => p.Culture, CultureInfo.GetCultureInfo("sv-SE")))));
    }

    [Fact]
    public void AColumnThatIsUnknownOrCannotBeSortedLeavesTheRowsAlone()
    {
        var view = RenderView(Letters(), static parameters => parameters.Add(static p => p.SortBy, "plain").Add(static p => p.SortMode, GanttSortMode.Descending));
        Assert.Equal("g a b c z", Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.Columns, [new GanttColumn { Kind = GanttColumnKind.Name, Key = "plain" }]));
        Assert.Equal("z g c b a", Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.Columns, [new GanttColumn { Kind = GanttColumnKind.Name, Key = "other" }]));
        Assert.Equal("z g c b a", Shown(view));
    }

    [Fact]
    public async Task TheSelectionTheClipboardAndTheLinksFollowTheShownOrder()
    {
        var gantt = Letters();
        var controller = module.SetupModule("attach", static _ => true);
        controller.Mode = JSRuntimeMode.Loose;
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a", "b"], []));

        await Execute(view, GanttCommands.Copy);
        await Execute(view, GanttCommands.Link);

        Assert.Equal(["b", "a"], ((string)controller.Invocations["writeClipboard"].Single().Arguments[0]!).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Select(static x => x.Split('\t')[0]));
        Assert.Equal([new GanttDependencyKey("b", "a")], gantt.Snapshot.Dependencies.Select(static x => x.Key));
        Assert.Equal((3, 4), view.Instance.MoveTargets(GanttOperation.Move, "b", null).Rows.Select(static x => (x.From, x.To)).Single());
        Assert.Equal((1, 4), view.Instance.MoveTargets(GanttOperation.Move, "g", new GanttSelection { TaskIds = ["g"] }).Rows.Select(static x => (x.From, x.To)).Single());
    }

    [Fact]
    public void TheTasksOfEachResourceAreSorted()
    {
        var gantt = Letters();
        gantt.Add(new GanttResource { Id = "r", Name = "r" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        gantt.Replace(gantt.Find("c")! with { Assignments = [new("r")] });
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name").Add(static p => p.SortMode, GanttSortMode.Descending).Add(static p => p.ViewMode, GanttViewMode.Resources));

        Assert.Equal("c a z b", Shown(view));
    }

    [Fact]
    public async Task TheColumnsAreFrozenUpToAColumnAndReleasedToTheNumber()
    {
        var reports = new List<int>();
        var view = RenderView(Letters(), parameters => parameters.Add(p => p.FrozenColumnsChanged, reports.Add));
        Assert.False(view.Instance.Commands[GanttCommands.UnfreezeColumns].IsEnabled);

        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.FreezeColumns, "Name", null));

        Assert.Equal(2, view.FindAll(".mussel-gantt-header .mussel-gantt-frozen .mussel-gantt-colhead").Count);
        Assert.False((await view.InvokeAsync(() => view.Instance.MenuAsync("column", "Name", null))).Single(static x => x.Name == GanttCommands.FreezeColumns).Enabled);
        Assert.True((await view.InvokeAsync(() => view.Instance.MenuAsync("column", "Start", null))).Single(static x => x.Name == GanttCommands.FreezeColumns).Enabled);

        view.Render(static parameters => parameters.Add(static p => p.FrozenColumns, 1));
        Assert.Equal(2, view.FindAll(".mussel-gantt-header .mussel-gantt-frozen .mussel-gantt-colhead").Count);

        await Execute(view, GanttCommands.UnfreezeColumns);

        Assert.Single(view.FindAll(".mussel-gantt-header .mussel-gantt-frozen .mussel-gantt-colhead"));
        Assert.Equal([2, 1], reports);

        view.Render(static parameters => parameters.Add(static p => p.Columns, [new GanttColumn { Kind = GanttColumnKind.Name }]));
        await Execute(view, GanttCommands.UnfreezeColumns);

        Assert.Equal([2, 1, 0], reports);
    }

    private static Gantt Letters() => Create(
    [
        Task("g", Nov(4), Nov(4)),
        Task("a", Nov(4), Nov(5), "g"),
        Task("b", Nov(6), Nov(9), "g"),
        Task("c", Nov(10), Nov(11), "g"),
        Task("z", Nov(2), Nov(3))
    ]);

    private static string Marked(string ids) => String.Join(' ', ids.Split(' ').Select(static x => x.Length > 1 ? "+" : x));

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids));

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private static Gantt Values(out GanttSnapshot baseline)
    {
        var gantt = Create([]);
        gantt.SetCalendars([gantt.Snapshot.Calendar, new GanttCalendar { Id = "night", Name = "Night" }], gantt.Snapshot.Calendar.Id);
        gantt.Add(new GanttResource { Id = "s", Name = "Sam" });
        gantt.Add(new GanttResource { Id = "r", Name = "Ann" });
        gantt.Add(Task("g", Nov(4), Nov(4)) with { Name = "Mid" });
        gantt.Add(Task("a", Nov(4), Nov(5), "g") with { Name = "delta", Progress = 50, Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(4))), Assignments = [new("s")] });
        gantt.Add(Task("b", Nov(9), Nov(12), "g") with { Name = "charlie", Progress = 20, Notes = "second\nline", Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(30))), CalendarId = "night", IgnoreResourceCalendars = true });
        gantt.Add(Task("c", Nov(10), Nov(10), "g") with { Name = "Echo", Notes = "First", Deadline = F(Nov(20)), Assignments = [new("r")] });
        gantt.Add(Milestone("m", Nov(3)) with { Name = "alpha", Deadline = F(Nov(18)) });
        baseline = gantt.Snapshot;
        gantt.Add(Task("x", Nov(5), Nov(6)) with { Name = "Zulu", Progress = 100 }, beforeId: "g");
        gantt.Connect(Link("x", "c"));
        gantt.Connect(Link("a", "b"));
        gantt.Replace(gantt.Find("c")! with { Start = S(Nov(11)), Finish = F(Nov(12)) });
        gantt.Replace(gantt.Find("m")! with { Start = F(Nov(2)), Finish = F(Nov(2)) });
        return gantt;
    }

    private static string Shown(IRenderedComponent<MusselGanttView> view) =>
        String.Join(' ', view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id")));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
