namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CriticalPathViewTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public CriticalPathViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void TheCriticalPathStaysHiddenUntilItIsTurnedOn()
    {
        var view = RenderView(Chain());

        Assert.Empty(view.FindAll(".mussel-gantt-critical-mark, .mussel-gantt-link-critical, .mussel-gantt-slack"));
        Assert.Empty(view.FindAll(".mussel-gantt-cell[data-col='Slack']"));
        Assert.False(view.Instance.Commands[GanttCommands.CriticalPath].IsChecked);
        Assert.DoesNotContain("Total Slack", Tooltip(view, "d"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCriticalPathMarksTheBarsTheLinksAndTheSlack()
    {
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowCriticalPath, true));
        var axis = view.Instance.Axis;

        Assert.Equal(["a", "b", "c"], CriticalBars(view));
        var mark = view.Find(".mussel-gantt-task[data-id='a'] rect.mussel-gantt-critical-mark");
        Assert.Equal((Svg.Number(axis.X(Nov(2))), "72"), (mark.GetAttribute("x"), mark.GetAttribute("width")));
        Assert.Equal("mussel-gantt-link mussel-gantt-link-critical", LinkClass(view, "a", "b"));
        Assert.Equal("mussel-gantt-link mussel-gantt-link-critical", LinkClass(view, "b", "c"));
        Assert.Equal("mussel-gantt-link", LinkClass(view, "d", "c"));
        Assert.Equal("mussel-gantt-arrow mussel-gantt-arrow-critical", MarkerClass(view, "a", "b"));
        var slack = view.Find(".mussel-gantt-task[data-id='d'] rect.mussel-gantt-slack");
        Assert.Equal((Svg.Number(axis.XEnd(Nov(3))), "72"), (slack.GetAttribute("x"), slack.GetAttribute("width")));
        var pattern = view.Find(".mussel-gantt-task[data-id='d'] pattern.mussel-gantt-slack-dashes");
        Assert.Equal($"url(#{pattern.Id})", slack.GetAttribute("fill"));
        Assert.Equal(Svg.Number(axis.XEnd(Nov(6)) - 1.5), view.Find(".mussel-gantt-task[data-id='d'] rect.mussel-gantt-slack-end").GetAttribute("x"));
        Assert.Equal("144", view.Find(".mussel-gantt-task[data-id='e'] rect.mussel-gantt-slack").GetAttribute("width"));
        Assert.Empty(view.FindAll(".mussel-gantt-task[data-id='a'] .mussel-gantt-slack, .mussel-gantt-task[data-id='done'] .mussel-gantt-slack, .mussel-gantt-task[data-id='done'] .mussel-gantt-critical-mark"));
        Assert.EndsWith("\nTotal Slack: 3d", Tooltip(view, "d"), StringComparison.Ordinal);
        Assert.EndsWith("\nTotal Slack: 0d", Tooltip(view, "a"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheCommandAndTheMenuTurnTheCriticalPathOnAndOff()
    {
        var changes = new List<bool>();
        var view = RenderView(Chain(), parameters => parameters.Add(static p => p.ShowCriticalPathChanged, changes.Add));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]).AsTask());

        var before = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.CriticalPath, null, null));
        var after = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));

        var item = before.Single(static x => x.Name == GanttCommands.CriticalPath);
        Assert.Equal(("Critical Path", false), (item.Label, item.Checked));
        Assert.Equal(GanttCommands.TaskPath, before[before.IndexOf(item) - 1].Name);
        Assert.True(after.Single(static x => x.Name == GanttCommands.CriticalPath).Checked);
        Assert.Equal([true], changes);
        Assert.Equal(["a", "b", "c"], CriticalBars(view));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.CriticalPath, null, null));

        Assert.Equal([true, false], changes);
        Assert.Empty(view.FindAll(".mussel-gantt-critical-mark, .mussel-gantt-link-critical, .mussel-gantt-slack"));
    }

    [Fact]
    public void TheParametersChooseTheCriticalTasks()
    {
        var view = RenderView(Chain());

        view.Render(static parameters => parameters.Add(static p => p.ShowCriticalPath, true).Add(static p => p.CriticalSlackLimit, 3));

        Assert.True(view.Instance.Commands[GanttCommands.CriticalPath].IsChecked);
        Assert.Equal(["a", "b", "c", "d"], CriticalBars(view));
        Assert.Equal("mussel-gantt-link", LinkClass(view, "d", "c"));

        view.Render(static parameters => parameters.Add(static p => p.CriticalSlackLimit, 0).Add(static p => p.MultipleCriticalPaths, true));

        Assert.Equal(["a", "b", "c", "e"], CriticalBars(view));
    }

    [Fact]
    public void TheSlackColumnShowsTheSlackWithoutTheCriticalPath()
    {
        var columns = GanttColumn.Defaults.Select(static x => x.Kind == GanttColumnKind.Slack ? x with { Visible = true } : x).ToArray();
        var view = RenderView(Chain(), parameters => parameters.Add(static p => p.Columns, columns));

        Assert.Equal("Total Slack", view.Find(".mussel-gantt-colhead[data-col='Slack']").TextContent.Trim());
        Assert.Equal(["0d", "3d", "4d", string.Empty], SlackTexts(view, "a", "d", "e", "done"));
        Assert.Equal("true", SlackCell(view, "d").GetAttribute("aria-readonly"));
        Assert.Contains("mussel-gantt-end", SlackCell(view, "d").ClassName, StringComparison.Ordinal);
        Assert.Equal("0d\r\n0d\r\n0d\r\n3d", view.Instance.CopyCells(0, 3, "Slack", "Slack").ReplaceLineEndings("\r\n").TrimEnd());
        Assert.Empty(view.FindAll(".mussel-gantt-critical-mark"));
    }

    [Fact]
    public void TheSlackColumnShownWhileTheCriticalPathIsShownFillsItsCells()
    {
        var columns = GanttColumn.Defaults.Select(static x => x.Kind == GanttColumnKind.Slack ? x with { Visible = true } : x).ToArray();
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowCriticalPath, true));

        view.Render(parameters => parameters.Add(static p => p.Columns, columns));

        Assert.Equal(["0d", "3d", "4d", string.Empty], SlackTexts(view, "a", "d", "e", "done"));
    }

    [Fact]
    public async Task TheTaskPathKeepsItsColorsOverTheCriticalPath()
    {
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowCriticalPath, true).Add(static p => p.ShowTaskPath, true));

        await view.InvokeAsync(() => view.Instance.SelectAsync(["d"]).AsTask());

        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor mussel-gantt-path-slack", LinkClass(view, "d", "c"));
        Assert.Equal("mussel-gantt-link mussel-gantt-link-critical mussel-gantt-off-path", LinkClass(view, "a", "b"));
        Assert.Equal("mussel-gantt-arrow mussel-gantt-arrow-critical", MarkerClass(view, "a", "b"));
        Assert.Equal(["a", "b", "c"], CriticalBars(view));
        Assert.NotNull(view.Find(".mussel-gantt-task.mussel-gantt-off-path[data-id='e'] rect.mussel-gantt-slack"));

        await view.InvokeAsync(() => view.Instance.SelectAsync(["b"]).AsTask());

        Assert.Equal("mussel-gantt-link mussel-gantt-path-predecessor", LinkClass(view, "a", "b"));
        Assert.Equal("mussel-gantt-link mussel-gantt-path-successor", LinkClass(view, "b", "c"));
    }

    [Fact]
    public async Task TheExportDrawsTheCriticalPathWhileItIsShown()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Chain(), static parameters => parameters.Add(static p => p.ShowCriticalPath, true));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(3, svg.QuerySelectorAll(".mussel-gantt-critical-mark").Length);
        Assert.Equal(2, svg.QuerySelectorAll(".mussel-gantt-link-critical").Length);
        Assert.Equal(3, svg.QuerySelectorAll("marker").Length);
        var pattern = svg.QuerySelector(".mussel-gantt-task[data-id='d'] pattern.mussel-gantt-slack-dashes")!;
        Assert.StartsWith("mussel-gantt-export-", pattern.Id, StringComparison.Ordinal);
        Assert.Equal($"url(#{pattern.Id})", svg.QuerySelector(".mussel-gantt-task[data-id='d'] rect.mussel-gantt-slack")!.GetAttribute("fill"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private static Gantt Chain() => Create(
        [
            Task("a", Nov(2), Nov(4)),
            Task("b", Nov(5), Nov(6)),
            Task("c", Nov(9), Nov(11)),
            Task("d", Nov(2), Nov(3)),
            Task("e", Nov(4), Nov(5)),
            Task("done", Nov(2), Nov(3)) with { Progress = 100 }
        ],
        [Link("a", "b"), Link("b", "c"), Link("d", "c")]);

    private static string[] CriticalBars(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-bars .mussel-gantt-task").Where(static x => x.QuerySelector("rect.mussel-gantt-critical-mark") is not null).Select(static x => x.GetAttribute("data-id")!)];

    private static string? LinkClass(IRenderedComponent<MusselGanttView> view, string from, string to) =>
        view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("class");

    private static string? MarkerClass(IRenderedComponent<MusselGanttView> view, string from, string to)
    {
        var url = view.Find($".mussel-gantt-links path[data-from='{from}'][data-to='{to}']").GetAttribute("marker-end")!;
        return view.Find($"marker[id='{url[5..^1]}']").GetAttribute("class");
    }

    private static string Tooltip(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] title").TextContent;

    private static string[] SlackTexts(IRenderedComponent<MusselGanttView> view, params string[] ids) => [.. ids.Select(x => SlackCell(view, x).TextContent)];

    private static AngleSharp.Dom.IElement SlackCell(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell[data-col='Slack']");

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
