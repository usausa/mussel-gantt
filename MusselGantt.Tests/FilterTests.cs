namespace MusselGantt;

using Microsoft.AspNetCore.Components.Web;

using static MusselGantt.ViewTestData;

public sealed class FilterTests : BunitContext
{
    private const string EmptyExport = """{"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly Func<GanttTask, bool> AOrK = static x => x.Id is "a" or "k";

    private static readonly Func<GanttTask, bool> NamedAOrK = static x => x.Name is "a" or "k";

    private readonly BunitJSModuleInterop module;

    public FilterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void AFilterKeepsTheMatchesAndTheirAncestorsWithTheirNumbers()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, AOrK));

        Assert.Equal(["g", "a", "h", "k"], ShownIds(view));
        Assert.Equal(["2", "3", "5", "7"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id] .mussel-gantt-number").Select(static x => x.TextContent));
        Assert.Equal("true", view.Find(".mussel-gantt-row[data-id='g']").GetAttribute("aria-expanded"));
        Assert.Equal(2, view.FindAll(".mussel-gantt-table .mussel-gantt-toggle").Count);
    }

    [Fact]
    public async Task AMatchedGroupWhoseChildrenAreAllHiddenHasNoToggle()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id == "g"));

        var row = view.Find(".mussel-gantt-row[data-id='g']");
        Assert.Equal(["g"], ShownIds(view));
        Assert.Null(row.GetAttribute("aria-expanded"));
        Assert.Empty(row.QuerySelectorAll(".mussel-gantt-toggle"));
        Assert.Contains("mussel-gantt-group", row.ClassName, StringComparison.Ordinal);
        Assert.EndsWith("padding-left:20px", row.QuerySelector(".mussel-gantt-name")!.GetAttribute("style"), StringComparison.Ordinal);

        await Execute(view, GanttCommands.ClearFilter);

        Assert.Single(view.Find(".mussel-gantt-row[data-id='g']").QuerySelectorAll(".mussel-gantt-toggle"));
    }

    [Fact]
    public void TheTotalRowAndTheTimeRangeStayOnEveryTask()
    {
        var plain = RenderView(Tree(), static parameters => parameters.Add(static p => p.ShowTotalRow, true));
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.TaskFilter, static x => x.Id == "a"));

        Assert.Equal(plain.Find(".mussel-gantt-row.mussel-gantt-total").TextContent, view.Find(".mussel-gantt-row.mussel-gantt-total").TextContent);
        Assert.EndsWith("padding-left:4px", view.Find(".mussel-gantt-row.mussel-gantt-total .mussel-gantt-name").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(plain.Instance.Axis, view.Instance.Axis);
    }

    [Fact]
    public async Task TheFilterIsDecidedWhenItIsApplied()
    {
        var gantt = Tree();
        var calls = 0;
        bool Count(GanttTask task)
        {
            calls++;
            return NamedAOrK(task);
        }

        var filter = Count;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskFilter, filter));

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("a")! with { Name = "renamed" }));
        await view.InvokeAsync(() => gantt.Add(Task("y", Nov(2), Nov(3), "x")));
        await view.InvokeAsync(() => gantt.Delete(["k"]));
        view.Render(parameters => parameters.Add(static p => p.TaskFilter, filter));

        Assert.Equal(7, calls);
        Assert.Equal(["x", "y", "g", "a", "h"], ShownIds(view));

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, NamedAOrK));

        Assert.Empty(ShownIds(view));
    }

    [Fact]
    public async Task LoadingOrReplacingTheGanttAppliesTheFilterAgain()
    {
        var gantt = Tree();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskFilter, AOrK));
        var json = Create([Task("a", Nov(2), Nov(3)), Task("n", Nov(4), Nov(5)), Task("k", Nov(4), Nov(5))]).ToJson();

        await view.InvokeAsync(() => gantt.LoadJson(json));

        Assert.Equal(["a", "k"], ShownIds(view));

        view.Render(static parameters => parameters.Add(static p => p.Gantt, Create([Task("p", Nov(2), Nov(3)), Task("k", Nov(4), Nov(5))])));

        Assert.Equal(["k"], ShownIds(view));
    }

    [Fact]
    public async Task AnExceptionOfTheFilterWhileLoadingReachesTheErrorBoundary()
    {
        var gantt = Tree();
        var json = Create([Task("broken", Nov(2), Nov(3))]).ToJson();
        var boundary = Render<ErrorBoundary>(parameters => parameters
            .AddChildContent<MusselGanttView>(child => child
                .Add(static p => p.Gantt, gantt)
                .Add(static p => p.TaskFilter, static x => x.Id == "broken" ? throw new InvalidOperationException("Broken filter") : true))
            .Add(static p => p.ErrorContent, static ex => ex.Message));

        await boundary.InvokeAsync(() => gantt.LoadJson(json));

        await boundary.WaitForAssertionAsync(() => Assert.Equal("Broken filter", boundary.Markup));
    }

    [Fact]
    public async Task FilteringKeepsTheCollapsedGroups()
    {
        IReadOnlyCollection<string>? reported = null;
        var view = RenderView(Tree(), parameters => parameters
            .Add(static p => p.CollapsedIds, ["g"])
            .Add(p => p.CollapsedIdsChanged, x => reported = x)
            .Add(static p => p.TaskFilter, static x => x.Id == "a"));

        Assert.Equal(["g"], ShownIds(view));
        Assert.Equal("false", view.Find(".mussel-gantt-row[data-id='g']").GetAttribute("aria-expanded"));
        Assert.Null(reported);

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        Assert.Equal(["g", "a"], ShownIds(view));
    }

    [Fact]
    public async Task ClearingTheFilterShowsEveryTaskAndReportsNull()
    {
        var reports = new List<Func<GanttTask, bool>?>();
        var view = RenderView(Tree(), parameters => parameters
            .Add(static p => p.TaskFilter, AOrK)
            .Add(p => p.TaskFilterChanged, reports.Add));

        await Execute(view, GanttCommands.ClearFilter);

        Assert.Null(Assert.Single(reports));
        Assert.Equal(7, ShownIds(view).Length);
        Assert.False(view.Instance.Commands[GanttCommands.ClearFilter].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.ReapplyFilter].IsEnabled);
    }

    [Fact]
    public async Task ReapplyingTheFilterHidesTasksAddedSince()
    {
        var gantt = Tree();
        var reports = new List<Func<GanttTask, bool>?>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskFilter, AOrK)
            .Add(p => p.TaskFilterChanged, reports.Add));

        await view.InvokeAsync(() => gantt.Add(Task("y", Nov(2), Nov(3))));
        Assert.Contains("y", ShownIds(view));

        await Execute(view, GanttCommands.ReapplyFilter);

        Assert.Equal(["g", "a", "h", "k"], ShownIds(view));
        Assert.Empty(reports);
    }

    [Fact]
    public void TheFilterCommandsWorkOnlyWhileFilteringAndInReadOnlyViews()
    {
        var view = RenderView(Tree());
        var commands = view.Instance.Commands;

        Assert.Equal(["Ctrl+F3"], commands[GanttCommands.ReapplyFilter].Keys);
        Assert.Equal(["F3"], commands[GanttCommands.ClearFilter].Keys);
        Assert.False(commands[GanttCommands.ReapplyFilter].IsEnabled);
        Assert.False(commands[GanttCommands.ClearFilter].IsEnabled);

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, AOrK));

        Assert.True(commands[GanttCommands.ReapplyFilter].IsEnabled);
        Assert.True(commands[GanttCommands.ClearFilter].IsEnabled);

        var readOnly = RenderView(Tree(), static parameters => parameters.Add(static p => p.ReadOnly, true).Add(static p => p.TaskFilter, AOrK));

        Assert.True(readOnly.Instance.Commands[GanttCommands.ReapplyFilter].IsEnabled);
        Assert.True(readOnly.Instance.Commands[GanttCommands.ClearFilter].IsEnabled);
    }

    [Fact]
    public void LinesWithAHiddenEndAreNotDrawn()
    {
        var view = RenderView(Tree(), static parameters => parameters
            .Add(static p => p.TaskFilter, static x => x.Id is "a" or "b" or "k")
            .Add(static p => p.CollapsedIds, ["h"])
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));

        Assert.Equal(["g", "a", "b", "h"], ShownIds(view));
        Assert.Equal(["a", "b"], view.FindAll("path.mussel-gantt-link").Select(static x => x.GetAttribute("data-from")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheTreeCommandsWaitWhileTasksAreHidden()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "a" or "b" or "c"));
        await Select(view, "b");

        Assert.False(view.Instance.Commands[GanttCommands.Indent].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.Outdent].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.MoveUp].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.MoveDown].IsEnabled);
        Assert.True(view.Instance.Commands[GanttCommands.InsertTask].IsEnabled);

        var all = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, static _ => true));
        await Select(all, "b");

        Assert.True(all.Instance.Commands[GanttCommands.Outdent].IsEnabled);
        Assert.True(all.Instance.Commands[GanttCommands.MoveUp].IsEnabled);
    }

    [Fact]
    public async Task HiddenTasksAndTheirLinesLeaveTheSelection()
    {
        var view = RenderView(Tree());
        await view.InvokeAsync(() => view.Instance.SelectAsync(["x", "a", "b"], [new GanttDependencyKey("x", "a"), new GanttDependencyKey("a", "b")]));

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "a" or "b"));

        Assert.Equal(["a", "b"], view.Instance.Selection.TaskIds);
        Assert.Equal([new GanttDependencyKey("a", "b")], view.Instance.Selection.Dependencies);
        Assert.Null(view.Instance.Selection.ActiveTaskId);
    }

    [Fact]
    public async Task TheActiveRowIsHeldWhenTheFilterChangesAndTheRowsAroundItAreDrawn()
    {
        var view = RenderView(Many(300), static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id.EndsWith('0', StringComparison.Ordinal)));

        Assert.Null(view.Find(".mussel-gantt").GetAttribute("data-anchor"));

        await Select(view, "t250");
        await Execute(view, GanttCommands.ClearFilter);
        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, null));

        Assert.Equal("1 25 250", view.Find(".mussel-gantt").GetAttribute("data-anchor"));
        Assert.Equal("208", view.Find(".mussel-gantt").GetAttribute("data-first"));
        Assert.Single(view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id='t250']"));

        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id == "t3"));

        Assert.Equal("2 250 -1", view.Find(".mussel-gantt").GetAttribute("data-anchor"));
        Assert.Equal("0", view.Find(".mussel-gantt").GetAttribute("data-first"));

        await Execute(view, GanttCommands.ReapplyFilter);

        Assert.Equal("3 -1 -1", view.Find(".mussel-gantt").GetAttribute("data-anchor"));
    }

    [Fact]
    public async Task SelectingAllTakesTheShownRows()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, AOrK));

        await Execute(view, GanttCommands.SelectAll);

        Assert.Equal(["g", "a", "h", "k"], view.Instance.Selection.TaskIds);
    }

    [Fact]
    public async Task DeletingAndCopyingAGroupTakeItsHiddenChildren()
    {
        var gantt = Tree();
        IReadOnlyList<string>? deleted = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskFilter, static x => x.Id is "g" or "a")
            .Add(p => p.Deleting, e => deleted = e.Changes.DeletedTasks));
        await Select(view, "g");

        await Execute(view, GanttCommands.Copy);
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Paste, GanttSelection.Empty, null));

        Assert.Equal(["g", "a", "g", "a", "b"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id] .mussel-gantt-text").Select(static x => x.TextContent));

        await Select(view, "g");
        await Execute(view, GanttCommands.Delete);

        Assert.Equal(["a", "b", "g"], deleted!.Where(static x => x.Length == 1).Order(StringComparer.Ordinal));
        Assert.Null(gantt.Find("b"));
    }

    [Fact]
    public async Task TheExportTakesTheShownRows()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "g" or "k"));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(["2", "5", "7"], svg.QuerySelectorAll(".mussel-gantt-export-muted").Select(static x => x.TextContent));
        Assert.Single(svg.QuerySelectorAll(".mussel-gantt-export-mark"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TheEmptyRowFollowsTheLastShownRowWhileFiltering()
    {
        var gantt = Tree();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id == "a"));

        var result = await view.InvokeAsync(() => view.Instance.CommitCellAsync(null, "Name", "New", gantt.Snapshot.Version, 0, null));

        Assert.Equal("g", gantt.Find(result.Id!)!.ParentId);
        Assert.Equal(["g", "a", result.Id], ShownIds(view));
    }

    private static Gantt Tree() => Create(
        [
            Task("x", Nov(2), Nov(3)),
            Task("g", Nov(4), Nov(4)),
            Task("a", Nov(4), Nov(5), "g"),
            Task("b", Nov(6), Nov(9), "g"),
            Task("h", Nov(10), Nov(10)),
            Task("c", Nov(10), Nov(11), "h"),
            Task("k", Nov(12), Nov(13), "h")
        ],
        [Link("x", "a"), Link("a", "b"), Link("b", "k"), Link("c", "k")]);

    private static string?[] ShownIds(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id"))];

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids));

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
