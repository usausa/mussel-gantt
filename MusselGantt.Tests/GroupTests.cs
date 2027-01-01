namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class GroupTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly Func<GanttTask, string?> ByNotes = static x => x.Notes;

    private readonly BunitJSModuleInterop module;

    public GroupTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void TasksWithoutChildrenStandUnderTheHeadingsInTheOrderTheyComeWithTheEmptyOneLast()
    {
        var view = RenderView(Mixed());

        Assert.Equal("[blue 2] a d [red 2] b x [(None) 1] c", Shown(view));
        Assert.Equal(["2", "6", "3", "5", "4"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id] .mussel-gantt-number").Select(static x => x.TextContent));
        Assert.All(view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id] .mussel-gantt-name"), static x => Assert.EndsWith("padding-left:36px", x.GetAttribute("style"), StringComparison.Ordinal));
        Assert.Equal([("1", "2"), ("2", "2"), ("1", "2"), ("2", "2"), ("1", "1")], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => (x.GetAttribute("aria-posinset"), x.GetAttribute("aria-setsize"))));

        var japanese = Render<MusselGanttView>(static parameters => parameters.Add(static p => p.Gantt, Mixed()).Add(static p => p.GroupBy, ByNotes));
        Assert.EndsWith(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja" ? "[(なし) 1] c" : "[(None) 1] c", Shown(japanese), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALineSpansTheTasksOfTheHeadingAndFollowsAWrite()
    {
        var gantt = Mixed();
        var view = RenderView(gantt);
        var axis = view.Instance.Axis;

        Assert.Equal([(axis.X(Nov(4)), axis.XEnd(Nov(20))), (axis.X(Nov(2)), axis.XEnd(Nov(9))), (axis.X(Nov(10)), axis.XEnd(Nov(11)))], Lines(view));

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("c")! with { Finish = F(Nov(18)) }));

        Assert.Equal((axis.X(Nov(10)), axis.XEnd(Nov(18))), Lines(view)[2]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("blue")]
    [InlineData("blue,red,")]
    public async Task ALineFollowsTheTasksThatEnterAndLeaveTheHeading(string collapsed)
    {
        var gantt = Mixed();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedGroups, collapsed.Length > 0 ? collapsed.Split(',') : []));
        var axis = view.Instance.Axis;
        var all = (axis.X(Nov(4)), axis.XEnd(Nov(20)));
        Assert.Equal(all, Lines(view)[0]);

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id != "d"));
        Assert.Equal((axis.X(Nov(4)), axis.XEnd(Nov(5))), Lines(view)[0]);

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, null));
        Assert.Equal(all, Lines(view)[0]);

        view.Render(static parameters => parameters.Add(static p => p.GroupBy, static x => x.Id == "d" ? "red" : x.Notes));
        Assert.Equal([(axis.X(Nov(4)), axis.XEnd(Nov(5))), (axis.X(Nov(2)), axis.XEnd(Nov(20)))], Lines(view)[..2]);

        view.Render(static parameters => parameters.Add(static p => p.GroupBy, ByNotes));
        await view.InvokeAsync(() => gantt.Replace(gantt.Find("d")! with { Notes = "red" }));
        Assert.Equal(all, Lines(view)[0]);

        await Execute(view, GanttCommands.ReapplySort);
        Assert.Equal([(axis.X(Nov(4)), axis.XEnd(Nov(5))), (axis.X(Nov(2)), axis.XEnd(Nov(20)))], Lines(view)[..2]);
    }

    [Fact]
    public async Task AHeadingClosesAndReportsAndItsTasksLeaveTheSelection()
    {
        var reports = new List<string>();
        var view = RenderView(Mixed(), parameters => parameters.Add(p => p.CollapsedGroupsChanged, x => reports.Add(String.Join(',', x))));
        await Select(view, "a", "b");

        Assert.Equal("blue", view.Find(".mussel-gantt-heading [data-toggle-group]").GetAttribute("data-toggle-group"));
        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync("blue"));

        Assert.Equal("[blue 2] [red 2] b x [(None) 1] c", Shown(view));
        Assert.Equal("false", view.Find(".mussel-gantt-heading").GetAttribute("aria-expanded"));
        Assert.Equal(["b"], view.Instance.Selection.TaskIds);
        Assert.Equal(3, Lines(view).Length);

        await Execute(view, GanttCommands.CollapseAll);
        Assert.Equal("[blue 2] [red 2] [(None) 1]", Shown(view));
        await Execute(view, GanttCommands.ExpandAll);
        Assert.Equal("[blue 2] a d [red 2] b x [(None) 1] c", Shown(view));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ExpandToLevel, null, "1"));
        Assert.Equal("[blue 2] [red 2] [(None) 1]", Shown(view));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ExpandToLevel, null, "2"));
        Assert.Equal("[blue 2] a d [red 2] b x [(None) 1] c", Shown(view));
        Assert.Equal(["blue", ",blue,red", string.Empty, ",blue,red", string.Empty], reports.Select(static x => String.Join(',', x.Split(',').Order(StringComparer.Ordinal))));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedGroups, ["red"]));
        Assert.Equal("[blue 2] a d [red 2] [(None) 1] c", Shown(view));
    }

    [Fact]
    public async Task ABoundHeadingTheAppDoesNotCloseOpensAgain()
    {
        var view = RenderView(Mixed(), static parameters => parameters.Add(static p => p.CollapsedGroups, []).Add(static p => p.CollapsedGroupsChanged, static _ => { }));
        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync("blue"));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedGroups, []));

        Assert.Equal("[blue 2] a d [red 2] b x [(None) 1] c", Shown(view));
    }

    [Fact]
    public void TheArrowOfATaskUnderAClosedHeadingStartsAtTheHeading()
    {
        var gantt = Mixed();
        gantt.Connect(new GanttDependency { PredecessorId = "a", SuccessorId = "c" });
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedGroups, ["blue"]));
        var axis = view.Instance.Axis;

        Assert.StartsWith($"M{Svg.Number(axis.XEnd(Nov(5)))} {Svg.Number(view.Instance.RowHeight / 2d)}", view.Find("path.mussel-gantt-link").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAddedTaskStandsAboveTheNextTaskUnderTheHeadingWhateverItsParentIs()
    {
        var gantt = Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("z", Nov(2), Nov(3), "g") with { Notes = "blue" },
            Task("h", Nov(2), Nov(2)),
            Task("b", Nov(2), Nov(3), "h") with { Notes = "blue" }
        ]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.SortBy, "Name"));
        Assert.Equal("[blue 2] b z", Shown(view));

        await view.InvokeAsync(() => gantt.Add(Task("n", Nov(2), Nov(3), "g") with { Notes = "blue" }));

        Assert.Equal("[blue 3] n b z", Shown(view));
    }

    [Fact]
    public async Task ATaskStaysUnderItsHeadingUntilTheGroupingIsAppliedAgain()
    {
        var gantt = Mixed();
        var calls = 0;
        string? Count(GanttTask task)
        {
            calls++;
            return task.Notes;
        }

        var count = Count;
        var view = RenderView(gantt, groupBy: count);
        Assert.Equal(5, calls);

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("a")! with { Notes = "green" }));
        view.Render(parameters => parameters.Add(static p => p.GroupBy, count));
        Assert.Equal((5, "[blue 2] a d [red 2] b x [(None) 1] c"), (calls, Shown(view)));

        await view.InvokeAsync(() => gantt.Add(Task("n", Nov(2), Nov(3)) with { Notes = "gray" }));
        await view.InvokeAsync(() => gantt.Add(Task("m", Nov(2), Nov(3), "g") with { Notes = "blue" }));
        Assert.Equal((7, "[blue 3] a m d [red 2] b x [gray 1] n [(None) 1] c"), (calls, Shown(view)));

        await Execute(view, GanttCommands.ReapplySort);
        Assert.Equal((14, "[green 1] a [red 2] b x [blue 2] m d [gray 1] n [(None) 1] c"), (calls, Shown(view)));

        await view.InvokeAsync(() => gantt.RenameTask("d", "1"));
        Assert.Equal((14, "[green 1] a [red 2] b x [blue 2] m 1 [gray 1] n [(None) 1] c"), (calls, Shown(view)));

        await view.InvokeAsync(() => gantt.LoadJson(Create([Task("p", Nov(2), Nov(3))]).ToJson()));
        Assert.Equal((15, "[(None) 1] p"), (calls, Shown(view)));
    }

    [Fact]
    public async Task TheFilterAndTheSortWorkInsideTheHeadings()
    {
        var view = RenderView(Mixed(), static parameters => parameters
            .Add(static p => p.SortBy, "Name")
            .Add(static p => p.SortMode, GanttSortMode.Descending)
            .Add(static p => p.ShowTotalRow, true)
            .Add(static p => p.TaskFilter, static x => x.Id is not ("c" or "b")));

        Assert.Equal("- [blue 2] d a [red 1] x", Shown(view));

        await Execute(view, GanttCommands.ClearFilter);
        Assert.Equal("- [blue 2] d a [red 2] x b [(None) 1] c", Shown(view));

        await Execute(view, GanttCommands.ClearSort);
        Assert.Equal("- [blue 2] a d [red 2] b x [(None) 1] c", Shown(view));

        view.Render(static parameters => parameters.Add(static p => p.GroupBy, null));
        Assert.Equal("- g a b c x d", Shown(view));
    }

    [Fact]
    public async Task TheTreeAndTheReorderCommandsWaitWhileGrouped()
    {
        var gantt = Mixed();
        var view = RenderView(gantt);
        await Select(view, "b");

        Assert.All([GanttCommands.Indent, GanttCommands.Outdent, GanttCommands.MoveUp, GanttCommands.MoveDown], x => Assert.False(view.Instance.Commands[x].IsEnabled));
        Assert.NotNull(view.Instance.ReorderTargets(null).Reason);
        Assert.False(view.Instance.Commands[GanttCommands.ClearSort].IsEnabled);
        Assert.True(view.Instance.Commands[GanttCommands.ReapplySort].IsEnabled);

        view.Render(static parameters => parameters.Add(static p => p.GroupBy, null));

        Assert.True(view.Instance.Commands[GanttCommands.MoveUp].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.ReapplySort].IsEnabled);
    }

    [Fact]
    public async Task ATaskFromTheEmptyRowGoesToTheEndOfTheTopAndAnInsertedOneToItsNeighbor()
    {
        var gantt = Mixed();
        var view = RenderView(gantt);

        var typed = await view.InvokeAsync(() => view.Instance.CommitCellAsync(null, "Name", "New", gantt.Snapshot.Version, 0, null));

        Assert.Equal((null, "g x d +"), (gantt.Find(typed.Id!)!.ParentId, Marked(gantt.Snapshot.TopLevel)));
        Assert.Equal("[blue 2] a d [red 2] b x [(None) 2] c +", Marked(Shown(view)));

        await Select(view, "b");
        await Execute(view, GanttCommands.InsertTask);

        Assert.Equal("a + b c", Marked(gantt.Snapshot.GetChildren("g")));
    }

    [Fact]
    public async Task APasteAcrossAHeadingLeavesOutTheValuesOnTheHeading()
    {
        var gantt = Mixed();
        var view = RenderView(gantt);
        Assert.Equal("d\r\n\r\nb\r\n", view.Instance.CopyCells(2, 4, "Name", "Name"));

        var result = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(2, "Name", [["D"], ["heading"], ["B"]], Stamp(view), 0, null));

        Assert.True(result.Accepted);
        Assert.Equal(["g", "a", "B", "c", "x", "D"], gantt.Snapshot.Tasks.Select(static x => x.Name));

        await view.InvokeAsync(() => view.Instance.PasteCellsAsync(6, "Name", [["heading"], ["C"], ["new"], ["last"]], Stamp(view), 0, null));

        Assert.Equal(["g", "a", "B", "C", "x", "D", "new", "last"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Theory]
    [InlineData(-1, "+ g x d", "a b c")]
    [InlineData(1, "g x d", "a + b c")]
    [InlineData(3, "g x d", "a + b c")]
    [InlineData(5, "g x + d", "a b c")]
    [InlineData(8, "g x d +", "a b c")]
    public async Task ADroppedTaskGoesNextToTheTaskItIsDroppedOn(int row, string top, string children)
    {
        var gantt = Mixed();
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.CommitDropAsync(new(new ScriptDropItem(null, "New", null, null, null), Nov(4).DayNumber, false, row, Stamp(view)), 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((top, children), (Marked(gantt.Snapshot.TopLevel), Marked(gantt.Snapshot.GetChildren("g"))));
    }

    [Fact]
    public async Task ADropUnderAGroupTheUserCannotChangeIsRefusedOnTheHeadingToo()
    {
        var gantt = Mixed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static x => x.Id == "g" ? GanttTaskPermissions.None : GanttTaskPermissions.All));

        Assert.Equal([(0, 1), (3, 4), (6, 7)], view.Instance.ExternalRows(Stamp(view)).Refused.Select(static x => (x.From, x.To)));

        var result = await view.InvokeAsync(() => view.Instance.CommitDropAsync(new(new ScriptDropItem(null, "New", null, null, null), Nov(4).DayNumber, false, 3, Stamp(view)), 0, null));

        Assert.False(result.Accepted);
    }

    [Fact]
    public async Task LinesAreDrawnBetweenTheShownTasksAndEndAtAClosedHeading()
    {
        var gantt = Mixed();
        gantt.Connect(Link("a", "c"));
        gantt.Connect(Link("x", "g"));
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Equal(["a"], view.FindAll("path.mussel-gantt-link").Select(static x => x.GetAttribute("data-from")));

        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync(string.Empty));

        Assert.Equal(["a"], view.FindAll("path.mussel-gantt-link").Select(static x => x.GetAttribute("data-from")));
    }

    [Fact]
    public async Task TheResourceViewAndTheExportKeepTheirForm()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Mixed(), static parameters => parameters.Add(static p => p.CollapsedGroups, ["red"]));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(["blue (2)", "red (2)", "(None) (1)"], svg.QuerySelectorAll(".mussel-gantt-export-strong").Select(static x => x.TextContent).Where(static x => x.EndsWith(')', StringComparison.Ordinal)));
        Assert.Equal(3, svg.QuerySelectorAll(".mussel-gantt-span").Length);
        Assert.Equal(3, svg.QuerySelectorAll(".mussel-gantt-export-mark").Length);

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        Assert.Empty(view.FindAll(".mussel-gantt-heading"));
        await view.InvokeAsync(() => view.Instance.OnToggleGroupAsync("blue"));
        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));
        Assert.Equal("[blue 2] a d [red 2] [(None) 1] c", Shown(view));
    }

    [Fact]
    public void BlocksFollowTheHeadings()
    {
        var gantt = Create(Enumerable.Range(0, 64).Select(static i => Task($"t{i}", Nov(2), Nov(3)) with { Notes = i < 32 ? "a" : "b" }));
        var groups = RowGroups.Of(gantt.Snapshot, ByNotes);
        var options = new RowOptions([]) { Groups = groups };
        var before = new RowLayout(gantt.Snapshot, options);
        var blocks = new RowBlocks();
        blocks.MoveTo(before, 0, 65, false, null, false);
        var kept = blocks.Items.Select(static x => x.Rows).ToArray();
        gantt.Add(Task("new", Nov(2), Nov(3)) with { Notes = "a" }, beforeId: "t20");
        var after = before.After(gantt.Snapshot, options, gantt.Snapshot.DifferingFrom(before.Snapshot));
        blocks.MoveTo(after, 0, 66, after.SameRows(before), gantt.Snapshot.DifferingFrom(before.Snapshot), true);

        Assert.Equal((33, 34), (before.IndexOfGroup("b"), after.IndexOfGroup("b")));
        Assert.Equal([true, false, true, true, true], blocks.Items.Select((x, i) => ReferenceEquals(x.Rows, kept[i])));
        Assert.False(new RowLayout(gantt.Snapshot, options).SameRows(new RowLayout(gantt.Snapshot, new RowOptions([]) { Groups = RowGroups.Of(gantt.Snapshot, static x => x.Notes + "!") })));
    }

    private static Gantt Mixed() => Create(
    [
        Task("g", Nov(4), Nov(4)),
        Task("a", Nov(4), Nov(5), "g") with { Notes = "blue" },
        Task("b", Nov(6), Nov(9), "g") with { Notes = "red" },
        Task("c", Nov(10), Nov(11), "g"),
        Task("x", Nov(2), Nov(3)) with { Notes = "red" },
        Task("d", Nov(19), Nov(20)) with { Notes = "blue" }
    ]);

    private static (double Left, double Right)[] Lines(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-span").Select(static x => (Double.Parse(x.GetAttribute("x")!, CultureInfo.InvariantCulture), Double.Parse(x.GetAttribute("width")!, CultureInfo.InvariantCulture))).Select(static x => (x.Item1, x.Item1 + x.Item2))];

    private static string Marked(IEnumerable<GanttTask> tasks) => Marked(String.Join(' ', tasks.Select(static x => x.Id)));

    private static string Marked(string ids) => String.Join(' ', ids.Split(' ').Select(static x => (x.Length > 4) && Char.IsAsciiLetterOrDigit(x[0]) ? "+" : x));

    private static string Shown(IRenderedComponent<MusselGanttView> view) =>
        String.Join(' ', view.FindAll(".mussel-gantt-table .mussel-gantt-row:not(.mussel-gantt-new)").Select(static x => x.GetAttribute("data-id") ?? (x.QuerySelector(".mussel-gantt-count") is { } count ? $"[{x.QuerySelector(".mussel-gantt-text")!.TextContent} {count.TextContent}]" : "-")));

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids));

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null, Func<GanttTask, string?>? groupBy = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.GroupBy, groupBy ?? ByNotes);
            configure?.Invoke(parameters);
        });
}
