namespace MusselGantt;

using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

using ViewParameters = Bunit.ComponentParameterCollectionBuilder<MusselGantt.MusselGanttView>;

public sealed partial class ContentParityTests : BunitContext
{
    private static readonly GanttColumn[] AllColumns = [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })];

    private static readonly GanttColumn[] ColumnsWithoutSlack = [.. AllColumns.Where(static x => x.Kind != GanttColumnKind.Slack)];

    private static readonly CultureInfo[] Cultures = [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("ja-JP")];

    private static readonly GanttWbsFormat?[] WbsFormats = [null, new() { Prefix = "P-" }, new() { Levels = [new(GanttWbsCharacters.UppercaseLetters), new() { Length = 2 }] }];

    private static readonly Func<GanttTask, string?>?[] Groupings = [null, null, static x => x.Progress >= 50 ? "done" : x.Progress > 0 ? "started" : null, static x => x.Assignments.Length.ToString(CultureInfo.InvariantCulture)];

    private static readonly IReadOnlyList<string>?[] Palettes = [null, ["#111111"], ["#111111", "#222222"]];

    private static readonly Func<RandomEdits, Gantt, Action<ViewParameters>>[] Settings =
    [
        static (random, _) => Set(static p => p.Columns, random.Next(2) == 0 ? AllColumns : ColumnsWithoutSlack),
        static (random, gantt) => Set(static p => p.Baselines, CreateBaselines(random, gantt)),
        static (random, _) => Set(static p => p.ShowCriticalPath, random.Next(2) == 0),
        static (random, _) => Set(static p => p.CriticalSlackLimit, random.Next(3)),
        static (random, _) => Set(static p => p.MultipleCriticalPaths, random.Next(2) == 0),
        static (random, _) => Set(static p => p.TaskFilter, random.Next(4) == 0 ? static x => x.Progress < 50 : null),
        static (random, _) => Set(static p => p.RowHeight, random.Next(3) == 0 ? 36 : 28),
        static (random, _) => Set(static p => p.ShowProgressLine, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ShowLateTasks, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ShowTotalRow, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ReadOnly, random.Next(4) == 0),
        static (random, _) => Set(static p => p.ProgressDate, random.Next(3) == 0 ? GanttProgressDate.Today : GanttProgressDate.StatusDate),
        static (random, _) => Set(static p => p.ShowTaskPath, random.Next(2) == 0),
        static (random, _) => Set(static p => p.Precision, random.Next(2) == 0 ? GanttPrecision.Hour : GanttPrecision.Day),
        static (random, _) => Set(static p => p.DurationUnit, random.Next(2) == 0 ? GanttDurationUnit.WorkingHours : null),
        static (random, _) => Set(static p => p.Numbering, random.Next(3) == 0 ? GanttNumbering.Wbs : GanttNumbering.Row),
        static (random, _) => Set(static p => p.SingleDayBars, random.Next(2) == 0),
        static (random, _) => Set(static p => p.BarLabels, (GanttBarLabels)random.Next(8)),
        static (random, _) => Set(static p => p.ColorMode, (GanttColorMode)random.Next(3)),
        static (random, _) => Set(static p => p.AutoColorLevel, random.Next(3)),
        static (random, _) => Set(static p => p.Palette, random.Pick(Palettes)),
        static (random, _) => Set(static p => p.Culture, random.Pick(Cultures)),
        static (random, _) => Set(static p => p.FrozenColumns, random.Next(4)),
        static (random, gantt) => Set(static p => p.CollapsedResourceIds, [.. gantt.Snapshot.Resources.Select(static x => x.Id).Where(_ => random.Next(2) == 0)]),
        static (random, gantt) => Set(static p => p.TaskClass, random.Next(2) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 4 == 0 ? "marked" : null : null),
        static (random, gantt) => Set(static p => p.TooltipText, random.Next(3) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 3 == 0 ? $"{x.Name} at {gantt.Snapshot.Version}" : null : null),
        static (random, gantt) => Set(static p => p.TaskPermissions, random.Next(3) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 3 == 0 ? GanttTaskPermissions.Progress : GanttTaskPermissions.All : null),
        static (random, _) => Set(static p => p.ShowDependencyLabels, random.Next(2) == 0),
        static (random, gantt) => Set(static p => p.DependencyClass, random.Next(2) == 0 ? x => ((x.PredecessorId.Length + x.SuccessorId.Length + gantt.Snapshot.Version) % 3) switch { 0 => "marked", 1 => "other marked", _ => null } : null),
        static (random, _) => Set(static p => p.WbsFormat, random.Pick(WbsFormats)),
        static (random, _) => Set(static p => p.FiscalYearStartMonth, random.Next(2) == 0 ? 4 : 1),
        static (random, _) => Set(static p => p.FiscalYearNaming, (GanttFiscalYearNaming)random.Next(2)),
        static (random, _) => Set(static p => p.SortBy, random.Next(2) == 0 ? random.Pick(AllColumns).Id : null),
        static (random, _) => Set(static p => p.SortMode, (GanttSortMode)random.Next(2)),
        static (random, _) => Set(static p => p.HideNonWorkingDays, random.Next(3) == 0),
        static (random, _) => Set(static p => p.CollapsedGroups, random.Next(2) == 0 ? ["done", "0"] : []),
        static (random, _) => Set(static p => p.ViewMode, random.Next(5) == 0 ? GanttViewMode.Resources : GanttViewMode.Tasks),
        static (random, _) => Set(static p => p.GroupBy, random.Pick(Groupings)),
        static (random, _) => Set(static p => p.ShowRollup, random.Next(3) > 0)
    ];

    public ContentParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData(12, 40)]
    public async Task KeptRowsBarsAndLinesMatchANewView(int seeds, int steps)
    {
        for (var seed = 1; seed <= seeds; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var settings = Settings.Select(x => x(random, gantt)).ToArray();
            string[] collapsed = random.Next(3) == 0 ? [.. gantt.Snapshot.Tasks.Select(static x => x.Id).Where(_ => random.Next(6) == 0)] : [];
            var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, collapsed, settings));
            for (var step = 0; step < steps; step++)
            {
                var context = $"seed {seed}, step {step}:";
                if (random.Next(4) == 0)
                {
                    var index = random.Next(settings.Length);
                    settings[index] = Settings[index](random, gantt);
                    view.Render(settings[index]);
                    context = $"{context} setting {index};";
                }

                for (var count = random.Next(3); count > 0; count--)
                {
                    context = $"{context} {RowParityTests.Write(random, gantt)};";
                }

                if (random.Next(6) == 0)
                {
                    gantt.SetStatusDate(F(Nov(2 + random.Next(20))));
                }

                if ((random.Next(6) == 0) && !gantt.Snapshot.Resources.IsEmpty)
                {
                    gantt.Replace(random.Pick(gantt.Snapshot.Resources) with { Name = $"member {step}" });
                }

                await ReapplyAsync(view);
                AssertSame(await NewContentAsync(gantt, CollapsedIn(view), settings), Content(view), context);
            }

            await DisposeComponentsAsync();
        }
    }

    [Theory]
    [InlineData(1, GanttViewMode.Tasks)]
    [InlineData(2, GanttViewMode.Tasks)]
    [InlineData(3, GanttViewMode.Tasks)]
    [InlineData(4, GanttViewMode.Tasks)]
    [InlineData(5, GanttViewMode.Resources)]
    [InlineData(6, GanttViewMode.Resources)]
    public async Task RowsFollowedThroughWritesTogglesAndScrollingMatchANewView(int seed, GanttViewMode mode)
    {
        var random = new RandomEdits(seed);
        var gantt = random.CreateGantt(110);
        var settings = Settings.Select(x => x(random, gantt)).ToArray();
        IReadOnlyCollection<string> collapsed = [];
        var view = Render<MusselGanttView>(parameters =>
        {
            Apply(parameters, gantt, [], settings);
            parameters.Add(static p => p.CollapsedIdsChanged, x => collapsed = x);
        });
        var (first, last) = (0, 40);
        await ArrangeAsync(view);
        for (var step = 0; step < 30; step++)
        {
            var context = $"seed {seed}, step {step}:";
            for (var count = random.Next(3); count > 0; count--)
            {
                context = $"{context} {RowParityTests.Write(random, gantt)};";
            }

            if (random.Next(4) == 0)
            {
                first = random.Next(Int32.Parse(view.Find(".mussel-gantt").GetAttribute("data-rows")!, CultureInfo.InvariantCulture));
                last = first + 10 + random.Next(40);
                context = $"{context} rows {first} to {last};";
            }

            if ((random.Next(4) == 0) && (gantt.Snapshot.Tasks.Where(x => gantt.Snapshot.HasChildren(x.Id)).Select(static x => x.Id).ToArray() is { Length: > 0 } groups))
            {
                var id = random.Pick(groups);
                context = $"{context} toggle {id};";
                await view.InvokeAsync(() => view.Instance.OnToggleAsync(id));
            }

            await ReapplyAsync(view);
            await ScrollAsync(view);
            AssertSame(await NewContentAsync(gantt, [.. collapsed], settings, ArrangeAsync), Content(view), context);
        }

        Task ArrangeAsync(IRenderedComponent<MusselGanttView> target)
        {
            target.Render(Set(static p => p.ViewMode, mode));
            return ScrollAsync(target);
        }

        Task ScrollAsync(IRenderedComponent<MusselGanttView> target)
        {
            var (top, bottom) = (first, last);
            return target.InvokeAsync(() => target.Instance.OnWindow(target.Instance.Axis.Origin.DayNumber, top, bottom, 0, 60));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task BarsOverClosedGroupsMatchANewView(int seed)
    {
        var random = new RandomEdits(seed);
        var gantt = random.CreateGantt(110);
        Action<ViewParameters>[] fixedSettings = [Set(static p => p.ShowRollup, true), Set(static p => p.GroupBy, null), Set(static p => p.ViewMode, GanttViewMode.Tasks)];
        Action<ViewParameters>[] settings = [.. Settings[..^3].Select(x => x(random, gantt)), .. fixedSettings];
        IReadOnlyCollection<string> collapsed = [.. gantt.Snapshot.Tasks.Select(static x => x.Id).Where(x => gantt.Snapshot.HasChildren(x) && (random.Next(2) == 0))];
        var view = Render<MusselGanttView>(parameters =>
        {
            Apply(parameters, gantt, [.. collapsed], settings);
            parameters.Add(static p => p.CollapsedIdsChanged, x => collapsed = x);
        });
        Assert.NotEmpty(view.FindAll("path.mussel-gantt-rollup"));
        for (var step = 0; step < 60; step++)
        {
            var context = $"seed {seed}, step {step}:";
            for (var count = random.Next(3); count > 0; count--)
            {
                context = $"{context} {RowParityTests.Write(random, gantt)};";
            }

            if (random.Next(3) == 0)
            {
                var index = random.Next(Settings.Length - 3);
                settings[index] = Settings[index](random, gantt);
                context = $"{context} setting {index};";
                view.Render(parameters =>
                {
                    settings[index](parameters);
                    parameters.Add(static p => p.CollapsedIds, [.. collapsed]);
                });
            }

            if ((random.Next(3) == 0) && (gantt.Snapshot.Tasks.Where(x => gantt.Snapshot.HasChildren(x.Id)).Select(static x => x.Id).ToArray() is { Length: > 0 } groups))
            {
                var id = random.Pick(groups);
                context = $"{context} toggle {id};";
                await view.InvokeAsync(() => view.Instance.OnToggleAsync(id));
            }

            await ReapplyAsync(view);
            AssertSame(await NewContentAsync(gantt, [.. collapsed], settings), Content(view), context);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task AnExportAfterWritesMatchesOneOfANewView(int seed)
    {
        var random = new RandomEdits(seed);
        var gantt = random.CreateGantt(60);
        var settings = Settings.Select(x => x(random, gantt)).ToArray();
        ExportStaysOpen(JSInterop);
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        for (var step = 0; step < 10; step++)
        {
            var name = RowParityTests.Write(random, gantt);
            await ReapplyAsync(view);
            AssertSame(await NewContentAsync(gantt, [], settings), Content(view), $"seed {seed}, step {step}: {name};");
        }

        await ExportAsync(view);
        AssertSame(await NewContentAsync(gantt, [], settings, ExportAsync), Content(view), $"seed {seed}:");

        static Task ExportAsync(IRenderedComponent<MusselGanttView> target) =>
            target.InvokeAsync(() =>
            {
                _ = target.Instance.ExportSvgAsync();
            });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task APrerenderedViewHasTheContentOfTheInteractiveOne(int seed)
    {
        var random = new RandomEdits(seed);
        var gantt = random.CreateGantt(60);
        var settings = Settings.Select(x => x(random, gantt)).ToArray();
        var expected = await NewContentAsync(gantt, [], settings);
        var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);
        await using var disposal = renderer.ConfigureAwait(true);
        var values = new Dictionary<string, object?>();
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        foreach (var property in typeof(MusselGanttView).GetProperties().Where(static x => x.IsDefined(typeof(ParameterAttribute), true) && x.SetMethod is not null))
        {
            values[property.Name] = property.GetValue(view.Instance);
        }

        var markup = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<MusselGanttView>(ParameterView.FromDictionary(values)).ConfigureAwait(true)).ToHtmlString());

        AssertSame(expected, Content(markup), $"seed {seed}:");
    }

    [Fact]
    public async Task AChangedSettingIsShownWithoutAWrite()
    {
        var random = new RandomEdits(1);
        var gantt = random.CreateGantt();
        var settings = Settings.Select(x => x(random, gantt)).ToArray();
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        for (var index = 0; index < settings.Length; index++)
        {
            for (var count = 0; count < 5; count++)
            {
                var context = $"setting {index}, change {count}: {RowParityTests.Write(random, gantt)};";
                await ReapplyAsync(view);
                settings[index] = Settings[index](random, gantt);
                view.Render(settings[index]);
                await ReapplyAsync(view);
                AssertSame(await NewContentAsync(gantt, CollapsedIn(view), settings), Content(view), context);
            }
        }
    }

    [Fact]
    public async Task ALineStartsAgainWhenItsMarkBecomesAGroup()
    {
        var gantt = Create([Task("b", Nov(4), Nov(5)), Task("a", Nov(2), Nov(2))], [Link("a", "b")]);
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], []));
        await view.InvokeAsync(() => gantt.Add(Task("c", Nov(2), Nov(2), "a")));

        AssertSame(await NewContentAsync(gantt, [], []), Content(view), "a child in the first task:");
    }

    [Theory]
    [InlineData(GanttColorMode.Group, 0)]
    [InlineData(GanttColorMode.Group, 1)]
    [InlineData(GanttColorMode.Resource, 0)]
    public async Task ColorsTakenFromAnotherRowFollowAWrite(GanttColorMode mode, int level)
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(6), "g"),
                Task("b", Nov(4), Nov(9), "g"),
                Task("h", Nov(2), Nov(2)),
                Task("c", Nov(3), Nov(5), "h"),
                .. Enumerable.Range(0, 40).Select(static i => Task($"t{i}", Nov(2), Nov(3), "h"))
            ]);
        gantt.Add(new GanttResource { Id = "r", Name = "r" });
        gantt.Add(new GanttResource { Id = "s", Name = "s" });
        gantt.Replace(gantt.Find("t38")! with { Assignments = [new GanttAssignment("s")] });
        Action<ViewParameters>[] settings = [Set(static p => p.ColorMode, mode), Set(static p => p.AutoColorLevel, level)];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        await CheckAsync(() => gantt.Replace(gantt.Find("h")! with { Color = "#ff0000" }));
        await CheckAsync(() => gantt.Replace(gantt.Find("h")! with { Color = null }));
        await CheckAsync(() => gantt.Move("a", "h"));
        await CheckAsync(() => gantt.Delete(["b"]));
        await CheckAsync(() => gantt.DeleteResources(["r"]));
        await CheckAsync(() => gantt.Replace(gantt.Snapshot.Resources[0] with { Color = "#00ff00" }));

        Task CheckAsync(Action write) => CheckWriteAsync(view, gantt, settings, write);
    }

    [Fact]
    public async Task TheTotalRowFollowsATaskInAnotherBlock()
    {
        var gantt = Create(Enumerable.Range(0, 60).Select(static i => Task($"t{i}", Nov(2), Nov(4))));
        Action<ViewParameters>[] settings = [Set(static p => p.ShowTotalRow, true)];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        await CheckWriteAsync(view, gantt, settings, () => gantt.Replace(Task("t50", Nov(2), Nov(20))));
        await CheckWriteAsync(view, gantt, settings, () => gantt.Replace(gantt.Find("t50")! with { Progress = 100 }));
    }

    [Fact]
    public async Task ATaskShownInSeveralBlocksChangesInAllOfThem()
    {
        var gantt = Create(Enumerable.Range(0, 60).Select(static i => Task($"t{i}", Nov(2 + (i % 3)), Nov(4 + (i % 5)))));
        gantt.Add(new GanttResource { Id = "r", Name = "r" });
        gantt.Add(new GanttResource { Id = "s", Name = "s" });
        using (gantt.BeginUpdate())
        {
            for (var i = 0; i < 60; i++)
            {
                gantt.Replace(gantt.Find($"t{i}")! with { Assignments = i == 0 ? [new("r", 10), new("s", 10)] : [new(i < 30 ? "r" : "s", 3)] });
            }
        }

        Action<ViewParameters>[] settings = [Set(static p => p.ViewMode, GanttViewMode.Resources)];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        await CheckWriteAsync(view, gantt, settings, () => gantt.Replace(gantt.Find("t0")! with { Name = "renamed" }));
        await CheckWriteAsync(view, gantt, settings, () => gantt.Replace(gantt.Find("t29")! with { Assignments = [new("r")] }));
    }

    [Fact]
    public async Task ALineChangesWhenATaskFarFromItMakesItCritical()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(4)), Task("b", Nov(5), Nov(10)), .. Enumerable.Range(0, 50).Select(static i => Task($"t{i}", Nov(2), Nov(3))), Task("z", Nov(2), Nov(6))],
            [Link("a", "b")]);
        Action<ViewParameters>[] settings = [Set(static p => p.ShowCriticalPath, true)];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        await CheckWriteAsync(view, gantt, settings, () => gantt.Replace(gantt.Find("z")! with { Finish = F(Nov(20)) }));
        await CheckWriteAsync(view, gantt, settings, gantt.Undo);
    }

    [Fact]
    public async Task TheBarsOverAClosedGroupFollowTheTasksInIt()
    {
        var gantt = Create(
            [
                .. Enumerable.Range(0, 14).Select(static i => Task($"t{i}", Nov(2), Nov(3))),
                Task("g", Nov(2), Nov(2)),
                Task("h", Nov(2), Nov(2), "g"),
                Task("a", Nov(2), Nov(4), "h"),
                Task("b", Nov(5), Nov(6), "h"),
                Task("i", Nov(9), Nov(10), "h") with { Color = "#00aa00" },
                Task("c", Nov(9), Nov(10), "g"),
                Task("k", Nov(2), Nov(2)),
                Task("d", Nov(2), Nov(4), "k"),
                Task("e", Nov(9), Nov(11), "k"),
                .. Enumerable.Range(14, 38).Select(static i => Task($"t{i}", Nov(2), Nov(3)))
            ]);
        string[] collapsed = ["g", "h", "k"];
        List<Action<ViewParameters>> settings = [Set(static p => p.ShowRollup, true)];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, collapsed, settings));
        Assert.Equal(["g", "k"], view.FindAll(".mussel-gantt-bars .mussel-gantt-task:has(path.mussel-gantt-rollup)").Select(static x => x.GetAttribute("data-id")));

        await CheckAsync(() => gantt.Replace(gantt.Find("b")! with { Finish = F(Nov(12)) }));
        await CheckAsync(() => gantt.Shift("i", 1));
        await CheckAsync(() => gantt.Shift("c", 1));
        await CheckAsync(gantt.Undo);
        await CheckAsync(gantt.Redo);
        await CheckAsync(() => gantt.Replace(gantt.Find("a")! with { Progress = 100 }));
        await CheckAsync(() => gantt.Replace(gantt.Find("a")! with { Color = "#ff0000" }));
        await CheckAsync(() => gantt.Add(Task("f", Nov(16), Nov(17), "h")));
        await CheckAsync(() => gantt.Move("f", "k"));
        await CheckAsync(() => gantt.Move("d", null));
        await CheckAsync(gantt.Undo);
        await CheckAsync(() => gantt.Move("k", "g"));
        await CheckAsync(gantt.Undo);
        await CheckAsync(() => gantt.Delete(["f", "c"]));
        await CheckAsync(gantt.Undo);
        await CheckAsync(() => gantt.Delete(["t0", "t1"]));
        await CheckAsync(() => gantt.Replace(gantt.Find("e")! with { Start = F(Nov(11)), Kind = GanttTaskKind.Milestone }));
        await ShowAsync([], Set(static p => p.TaskFilter, static x => x.Id != "a"));
        settings.RemoveAt(settings.Count - 1);
        await ShowAsync([], Set(static p => p.TaskFilter, null));
        await ShowAsync(["g"]);
        await ShowAsync(["h", "k"]);
        await ShowAsync(collapsed, Set(static p => p.SortBy, "Finish"));
        await ShowAsync(collapsed, Set(static p => p.TaskClass, static x => x.Id == "b" ? "outsourced" : null));
        await ShowAsync(collapsed, Set(static p => p.ShowCriticalPath, true));
        await CheckAsync(() => gantt.Replace(gantt.Find("t20")! with { Finish = F(Nov(25)) }));
        await ShowAsync(collapsed, Set(static p => p.ShowLateTasks, true));
        await CheckAsync(() => gantt.SetStatusDate(F(Nov(5))));
        await ShowAsync(collapsed, Set(static p => p.HideNonWorkingDays, true));
        await ShowAsync(collapsed, Set(static p => p.RowHeight, 40));
        settings.RemoveAt(0);
        await ShowAsync(collapsed, Set(static p => p.ShowRollup, false));
        Assert.Empty(view.FindAll("path.mussel-gantt-rollup"));

        async Task CheckAsync(Action write, [CallerArgumentExpression(nameof(write))] string name = "")
        {
            await view.InvokeAsync(write).ConfigureAwait(true);
            await ReapplyAsync(view).ConfigureAwait(true);
            AssertSame(await NewContentAsync(gantt, collapsed, settings).ConfigureAwait(true), Content(view), name);
        }

        async Task ShowAsync(string[] ids, params Action<ViewParameters>[] added)
        {
            collapsed = ids;
            settings.AddRange(added);
            view.Render(parameters => Apply(parameters, gantt, collapsed, settings));
            await ReapplyAsync(view).ConfigureAwait(true);
            AssertSame(await NewContentAsync(gantt, collapsed, settings).ConfigureAwait(true), Content(view), $"{String.Join(' ', ids)} {settings.Count}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(200)]
    public async Task TheLinesFollowTheFilterOfTheTasksInsideAClosedGroup(int between)
    {
        var gantt = Create([Task("p", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "p"), Task("b", Nov(4), Nov(5), "p"), .. Enumerable.Range(0, between).Select(static x => Task($"t{x}", Nov(2), Nov(3))), Task("c", Nov(9), Nov(10))], [Link("a", "c")]);
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, ["p"], []));
        await ShowEndAsync(view);
        foreach (var setting in new[] { Set(static p => p.TaskFilter, static x => x.Id != "a"), Set(static p => p.TaskFilter, null) })
        {
            view.Render(setting);
            await ShowEndAsync(view);

            AssertSame(await NewContentAsync(gantt, ["p"], [setting], ShowEndAsync), Content(view), "filter");
        }

        Task ShowEndAsync(IRenderedComponent<MusselGanttView> target) =>
            target.InvokeAsync(() => new GanttScriptBridge(target.Instance).SetWindow(target.Instance.Axis.Origin.DayNumber, between, between + 2, target.Instance.FirstDay, target.Instance.LastDay));
    }

    [Fact]
    public async Task TheLinesFollowTheHeadingsOfTheTasksInsideClosedHeadings()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), .. Enumerable.Range(0, 4).Select(static i => Task($"t{i}", Nov(4), Nov(5)) with { Notes = i < 2 ? "y" : "z" })], [Link("a", "t1")]);
        Action<ViewParameters>[] settings = [Set(static p => p.GroupBy, static x => x.Notes), Set(static p => p.CollapsedGroups, [string.Empty, "y", "z"])];
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));

        await view.InvokeAsync(() => gantt.Replace(gantt.Find("t1")! with { Notes = "z" }));
        await ReapplyAsync(view);

        AssertSame(await NewContentAsync(gantt, [], settings), Content(view), "headings");
    }

    private static GanttBaseline[] CreateBaselines(RandomEdits random, Gantt gantt) =>
        [.. Enumerable.Range(0, random.Next(4)).Select(i => new GanttBaseline { Snapshot = i == 0 ? gantt.Snapshot : random.CreateGantt().Snapshot, Name = random.Next(2) == 0 ? $"version {i}" : string.Empty, Color = random.Next(2) == 0 ? "#123456" : null })];

    private static Task ReapplyAsync(IRenderedComponent<MusselGanttView> view) =>
        view.InvokeAsync(async () =>
        {
            await view.Instance.ExecuteFromScriptAsync(GanttCommands.ReapplyFilter, null, null).ConfigureAwait(true);
            await view.Instance.ExecuteFromScriptAsync(GanttCommands.ReapplySort, null, null).ConfigureAwait(true);
        });

    private static async Task CheckWriteAsync(IRenderedComponent<MusselGanttView> view, Gantt gantt, IEnumerable<Action<ViewParameters>> settings, Action write, [CallerArgumentExpression(nameof(write))] string name = "")
    {
        await view.InvokeAsync(write).ConfigureAwait(true);
        AssertSame(await NewContentAsync(gantt, [], settings).ConfigureAwait(true), Content(view), name);
    }

    private static async Task<string> NewContentAsync(Gantt gantt, string[] collapsed, IEnumerable<Action<ViewParameters>> settings, Func<IRenderedComponent<MusselGanttView>, Task>? arrange = null)
    {
        var context = new BunitContext();
        await using (context.ConfigureAwait(true))
        {
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            ExportStaysOpen(context.JSInterop);
            var view = context.Render<MusselGanttView>(parameters => Apply(parameters, gantt, collapsed, settings));
            if (arrange is not null)
            {
                await arrange(view).ConfigureAwait(true);
            }

            return Content(view);
        }
    }

    private static void ExportStaysOpen(BunitJSInterop script) =>
        script.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true).Setup<string>("exportGantt", static _ => true);

    private static void AssertSame(string expected, string actual, string context)
    {
        if (String.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        var at = expected.Zip(actual).TakeWhile(static x => x.First == x.Second).Count();
        Assert.Fail($"{context}\n- {Around(expected, at)}\n+ {Around(actual, at)}");

        static string Around(string text, int at) => text[Math.Max(0, at - 400)..Math.Min(text.Length, at + 200)];
    }

    private static string Content(IRenderedComponent<MusselGanttView> view) => Content(view.Markup);

    private static string Content(string source)
    {
        var markup = PlacedContent.Of(source);
        var id = ViewId().Match(markup).Groups[1].Value;
        var calendars = new List<string>();
        return CalendarKey().Replace(markup[markup.IndexOf('>', StringComparison.Ordinal)..].Replace(id, "view", StringComparison.Ordinal), x =>
        {
            if (!calendars.Contains(x.Value))
            {
                calendars.Add(x.Value);
            }

            return $"data-calendar=\"{calendars.IndexOf(x.Value)}\"";
        });
    }

    private static string[] CollapsedIn(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-row[aria-expanded='false']").Select(static x => x.GetAttribute("data-id")!).Distinct(StringComparer.Ordinal)];

    private static void Apply(ViewParameters parameters, Gantt gantt, string[] collapsed, IEnumerable<Action<ViewParameters>> settings)
    {
        parameters
            .Add(static p => p.Gantt, gantt)
            .Add(static p => p.TimeRange, new GanttTimeRange(S(Nov(1)), S(Nov(30))))
            .Add(static p => p.CollapsedIds, collapsed);
        foreach (var setting in settings)
        {
            setting(parameters);
        }
    }

    private static Action<ViewParameters> Set<T>(Expression<Func<MusselGanttView, T>> parameter, T value) => parameters => parameters.Add(parameter, value);

    [GeneratedRegex("mussel-gantt-arrow-([0-9A-Za-z_-]{8})\"")]
    private static partial Regex ViewId();

    [GeneratedRegex("data-calendar=\"[0-9]+\"")]
    private static partial Regex CalendarKey();
}
