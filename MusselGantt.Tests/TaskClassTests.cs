namespace MusselGantt;

using AngleSharp.Dom;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class TaskClassTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public TaskClassTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void NamesThatAreNotClassNamesOrAreReservedAreDropped()
    {
        Assert.Equal("mussel-gantt-is-not-started ok -x _z", TaskClasses.Join("ok 1bad mussel-gantt-selected Mussel-Gantt-x a\"b  -x --y _z é", 0, null, false));
        Assert.Equal("mussel-gantt-is-in-progress mussel-gantt-is-late mussel-gantt-is-critical", TaskClasses.Join(null, 40, GanttScheduleState.Late, true));
        Assert.Equal("mussel-gantt-is-complete mussel-gantt-is-ahead", TaskClasses.Join(" ", 100, GanttScheduleState.Ahead, false));
    }

    [Fact]
    public void StateClassesFollowTheProgress()
    {
        var gantt = Sample();
        gantt.SetProgress("c", 100);
        gantt.ClearHistory();
        var view = RenderView(gantt);

        Assert.Contains("mussel-gantt-is-in-progress", Bar(view, "a").ClassList);
        Assert.Contains("mussel-gantt-is-not-started", Bar(view, "b").ClassList);
        Assert.Contains("mussel-gantt-is-complete", Bar(view, "c").ClassList);
        Assert.Contains("mussel-gantt-is-in-progress", Row(view, "a").ClassList);
        Assert.Contains("mussel-gantt-is-complete", Row(view, "c").ClassList);
    }

    [Fact]
    public void LateAndAheadFollowTheProgressDateEvenWithoutStripes()
    {
        var gantt = Sample();
        gantt.SetStatusDate(F(Nov(6)));
        gantt.SetProgress("c", 50);
        gantt.ClearHistory();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowLateTasks, false));

        Assert.Contains("mussel-gantt-is-late", Bar(view, "a").ClassList);
        Assert.Contains("mussel-gantt-is-late", Row(view, "a").ClassList);
        Assert.Contains("mussel-gantt-is-ahead", Bar(view, "c").ClassList);
        Assert.DoesNotContain("mussel-gantt-is-late", Bar(view, "b").ClassList);
        Assert.DoesNotContain("mussel-gantt-is-ahead", Bar(view, "b").ClassList);
        Assert.Empty(view.FindAll(".mussel-gantt-chart .mussel-gantt-late"));
    }

    [Fact]
    public void CriticalTasksGetTheClassOnlyWhileThePathIsShown()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.ShowCriticalPath, true));

        var marked = view.FindAll(".mussel-gantt-chart .mussel-gantt-task").Where(static x => x.QuerySelector(".mussel-gantt-critical-mark") is not null).Select(static x => x.GetAttribute("data-id")).ToList();
        var classed = view.FindAll(".mussel-gantt-chart .mussel-gantt-task.mussel-gantt-is-critical").Select(static x => x.GetAttribute("data-id")).ToList();
        Assert.NotEmpty(classed);
        Assert.Equal(marked, classed);
        Assert.Equal(classed, view.FindAll(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-is-critical").Select(static x => x.GetAttribute("data-id")).ToList());

        view.Render(static parameters => parameters.Add(static p => p.ShowCriticalPath, false));

        Assert.Empty(view.FindAll(".mussel-gantt-is-critical"));
    }

    [Fact]
    public void TheFunctionAddsItsClassesToBarsAndRows()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.TaskClass, static task => task.Id == "a" ? "outsourced  late-risk" : null));

        Assert.Contains("outsourced", Bar(view, "a").ClassList);
        Assert.Contains("late-risk", Bar(view, "a").ClassList);
        Assert.Contains("outsourced", Row(view, "a").ClassList);
        Assert.Contains("late-risk", Row(view, "a").ClassList);
        Assert.DoesNotContain("outsourced", Bar(view, "b").ClassList);
        Assert.DoesNotContain("outsourced", Row(view, "b").ClassList);
    }

    [Fact]
    public void TheTotalRowGetsOnlyTheStateClasses()
    {
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.TaskClass, static _ => "app"));

        var bar = view.FindAll(".mussel-gantt-chart .mussel-gantt-task").Single(static x => !x.HasAttribute("data-id"));
        var row = view.Find(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-total");
        Assert.Contains("mussel-gantt-is-in-progress", bar.ClassList);
        Assert.Contains("mussel-gantt-is-in-progress", row.ClassList);
        Assert.DoesNotContain("app", bar.ClassList);
        Assert.DoesNotContain("app", row.ClassList);
        Assert.Contains("app", Bar(view, "a").ClassList);
    }

    [Fact]
    public async Task TheFunctionRunsOncePerTaskUntilTheGanttOrTheFunctionChanges()
    {
        var gantt = Sample();
        var calls = new List<string>();
        string? Track(GanttTask task)
        {
            calls.Add(task.Id);
            return null;
        }

        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskClass, Track));

        Assert.Equal(["g", "a", "b", "m", "c"], calls);

        calls.Clear();
        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 30));

        Assert.Empty(calls);

        await view.InvokeAsync(() => gantt.SetProgress("c", 50));

        Assert.Contains("c", calls);
        Assert.Contains("mussel-gantt-is-in-progress", Bar(view, "c").ClassList);
    }

    [Fact]
    public async Task EveryBarHasAFrameAndMarksFollowTheMeasuredBarHeight()
    {
        var view = RenderView(Sample());
        var center = view.Instance.Axis.X(Nov(10)) + (view.Instance.Axis.DayWidth / 2);

        Assert.NotNull(Bar(view, "a").QuerySelector("rect.mussel-gantt-frame"));
        Assert.NotNull(Bar(view, "c").QuerySelector("rect.mussel-gantt-frame"));
        Assert.Equal(Svg.Number(center + (28 * 0.3) + 6), Bar(view, "m").QuerySelector(".mussel-gantt-label")!.GetAttribute("x"));

        await view.InvokeAsync(() => view.Instance.OnBarHeight(0.8));

        Assert.Equal(Svg.Number(center + (28 * 0.4) + 6), Bar(view, "m").QuerySelector(".mussel-gantt-label")!.GetAttribute("x"));
    }

    [Fact]
    public async Task TheExportCarriesTheClassesToTheBarsTheRowsAndTheirCells()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample(), static parameters => parameters.Add(static p => p.TaskClass, static task => task.Id == "a" ? "outsourced" : null));

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.NotNull(svg.QuerySelector("svg.mussel-gantt-chart .mussel-gantt-task.outsourced[data-id='a']"));
        Assert.Single(svg.QuerySelectorAll("rect.mussel-gantt-export-fill.outsourced"));
        Assert.Equal(GanttColumn.Defaults.Count(static x => x.Visible), svg.QuerySelectorAll("g.mussel-gantt-export-cell.outsourced").Length);
        Assert.Equal("mussel-gantt-export-cell mussel-gantt-is-not-started", svg.QuerySelectorAll("g.mussel-gantt-export-cell").First(static x => x.TextContent == "b").GetAttribute("class"));
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    private static IElement Bar(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-chart .mussel-gantt-task[data-id='{id}']");

    private static IElement Row(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-table .mussel-gantt-row[data-id='{id}']");

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
