namespace MusselGantt;

using System.Text;
using System.Text.Json;

using AngleSharp.Dom;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class DragTests : BunitContext
{
    private const double Tolerance = 0.02;

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly GanttOperation[] Operations = [GanttOperation.Move, GanttOperation.Start, GanttOperation.Finish, GanttOperation.Progress, GanttOperation.AddTask, GanttOperation.Drop, GanttOperation.Assign];

    private static readonly GanttTimeRange November = new(S(Nov(1)), S(Nov(30)));

    private static string RoutePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "route.json");

    public DragTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData(GanttOperation.Move, "a", 4, false, "a,b,c,d,g,h,m,total")]
    [InlineData(GanttOperation.Move, "a", 7, true, "a,b,c,d,g,h,m,total")]
    [InlineData(GanttOperation.Finish, "a", 9, false, "a,b,c,d,g,h,m")]
    [InlineData(GanttOperation.Finish, "a", 2, false, "a")]
    [InlineData(GanttOperation.Start, "d", 11, false, "d,h")]
    [InlineData(GanttOperation.Move, "g", 4, false, "a,b,c,d,g,h,m,total")]
    [InlineData(GanttOperation.Move, "c", 5, false, "c")]
    [InlineData(GanttOperation.Move, "z", 18, false, "total,z")]
    [InlineData(GanttOperation.Move, "z", 25, false, "total,z")]
    public async Task TheGhostsAreTheBarsThatTheCommitDraws(GanttOperation operation, string id, int day, bool calendarDays, string expected)
    {
        var gantt = Plan();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.TimeRange, November));
        var source = gantt.Snapshot;
        var before = Bars(view);
        var lines = Lines(view);
        var renders = view.RenderCount;

        var drag = view.Instance.DragTask(new DragRequest(operation, id, Nov(day).DayNumber, calendarDays, source.Version), null);

        Assert.Same(source, gantt.Snapshot);
        Assert.Equal(renders, view.RenderCount);
        var result = await Commit(view, operation, id, Nov(day).DayNumber, calendarDays);
        var after = Bars(view);
        var drawn = Lines(view);
        Assert.True(result.Accepted);
        Assert.Equal(expected, String.Join(',', drag.Ghosts.Select(Key).Order(StringComparer.Ordinal)));
        Assert.All(drag.Ghosts, x => AssertSame(after[Key(x)], x));
        Assert.All(after.Where(x => !SamePlace(before[x.Key], x.Value)), x => Assert.Contains(drag.Ghosts, y => Key(y) == x.Key));
        AssertSame(after[id], drag.Task!);
        Assert.All(drag.Links, x => Assert.Equal(drawn[Key(x)], LineOf(view, x)));
        Assert.All(drawn.Where(x => lines[x.Key] != x.Value), x => Assert.Contains(drag.Links, y => Key(y) == x.Key));
    }

    [Theory]
    [InlineData(GanttPrecision.Day, GanttViewMode.Tasks)]
    [InlineData(GanttPrecision.Hour, GanttViewMode.Tasks)]
    [InlineData(GanttPrecision.Day, GanttViewMode.Resources)]
    [InlineData(GanttPrecision.Hour, GanttViewMode.Resources)]
    public async Task EveryBarThatACommitMovesHasItsGhostInRandomPlans(GanttPrecision precision, GanttViewMode mode)
    {
        var compared = 0;
        var routed = 0;
        var kinds = new HashSet<GanttOperation>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var view = RenderView(gantt, parameters => parameters
                .Add(static p => p.Precision, precision)
                .Add(static p => p.ViewMode, mode)
                .Add(static p => p.ShowTotalRow, true)
                .Add(static p => p.TimeRange, November)
                .Add(static p => p.TaskCorrector, static context => context.After with { Progress = (context.After.Progress + 5) / 10 * 10 })
                .Add(static p => p.TaskValidator, static context => context.Changes.After.Find(context.TaskIds[0])!.Finish > F(Nov(20)) ? "Too late" : null));
            var seen = 0;
            for (var step = 0; step < 40; step++)
            {
                var task = random.Pick(gantt.Snapshot.Tasks);
                var operation = random.Pick(Operations);
                var date = Nov(2 + random.Next(20));
                var value = precision == GanttPrecision.Day ? date.DayNumber : (date.DayNumber * 1440L) + (random.Next(96) * 15);
                var calendarDays = random.Next(3) == 0;
                var selection = new GanttSelection { TaskIds = random.Next(3) == 0 ? [task.Id, random.Pick(gantt.Snapshot.Tasks).Id] : [task.Id] };
                var row = random.Next(view.FindAll(".mussel-gantt-table .mussel-gantt-row").Count + 1) - 1;
                var length = random.Next(5);
                object request = operation switch
                {
                    GanttOperation.AddTask => new NewTaskRequest(value, value + (precision == GanttPrecision.Day ? length : length * 720), calendarDays),
                    GanttOperation.Drop => new DropRequest(new ScriptDropItem(null, "new", null, length, GanttDurationUnit.WorkingDays), value, calendarDays, row, Stamp(view)),
                    GanttOperation.Assign => new AssignRequest(random.Next(4) == 0 ? "new" : random.Pick(gantt.Snapshot.Resources).Id, "new", null, 50, task.Id, -1, -1),
                    GanttOperation.Progress => new DragRequest(operation, task.Id, random.Next(101), calendarDays, gantt.Snapshot.Version),
                    _ => new DragRequest(operation, task.Id, value, calendarDays, gantt.Snapshot.Version)
                };
                var context = $"seed {seed}, step {step}: {request}, {String.Join(',', selection.TaskIds)}";
                var before = Bars(view);
                var lines = Lines(view);

                var drag = Drag(view, request, selection);
                var result = await Release(view, request, selection, seen);

                seen = result.Rejections;
                Assert.True(drag.Reason == result.Reason, $"{context}\n{drag.Reason}\nreason: {result.Reason}");
                if (!result.Accepted)
                {
                    Assert.True((drag.Task is null) && (drag.Dates is null) && (drag.Ghosts.Count == 0) && (drag.Links.Count == 0), context);
                    continue;
                }

                kinds.Add(operation);
                var id = result.Id ?? task.Id;
                var placed = gantt.Find(id)!;
                Assert.Equal([TimePlace.Minutes(placed.Start), TimePlace.Minutes(placed.Finish)], drag.Dates!.Times);
                var after = Bars(view);
                if (view.FindAll($".mussel-gantt-bars [data-id='{id}']") is [var shown, ..])
                {
                    Assert.True((Number(shown.GetAttribute("data-start")), Number(shown.GetAttribute("data-finish"))) == (drag.Dates.Start, drag.Dates.Finish), $"{context}\n{drag.Dates}\nbar: {shown.GetAttribute("data-start")} {shown.GetAttribute("data-finish")}");
                    Assert.True(Same(after[id], BarOf(drag.Task!)), $"{context}\n{id}: {BarOf(drag.Task!)}\nbar: {after[id]}");
                }

                foreach (var ghost in drag.Ghosts)
                {
                    if (after.TryGetValue(Key(ghost), out var bar))
                    {
                        Assert.True(Same(bar, BarOf(ghost)), $"{context}\n{Key(ghost)}: {BarOf(ghost)}\nbar: {bar}");
                        compared++;
                    }
                }

                foreach (var (key, bar) in after)
                {
                    Assert.True(!before.TryGetValue(key, out var old) || SamePlace(old, bar) || drag.Ghosts.Any(x => Key(x) == key), $"{context}\n{key}: {old}\nbar: {bar}");
                }

                if (operation == GanttOperation.Drop)
                {
                    continue;
                }

                var drawn = Lines(view);
                foreach (var link in drag.Links)
                {
                    if (drawn.TryGetValue(Key(link), out var line))
                    {
                        Assert.True(LineOf(view, link) == line, $"{context}\n{Key(link)}: {LineOf(view, link)}\nline: {line}");
                        routed++;
                    }
                }

                foreach (var (key, line) in drawn)
                {
                    Assert.True(!lines.TryGetValue(key, out var old) || (old == line) || drag.Links.Any(x => Key(x) == key), $"{context}\n{key}: {old}\nline: {line}");
                }
            }

            await DisposeComponentsAsync();
        }

        Assert.True(compared > 40, $"Only {compared} ghosts were compared.");
        Assert.Equal(mode == GanttViewMode.Tasks, routed > 40);
        Assert.Equal(mode == GanttViewMode.Tasks ? Operations.Length : Operations.Length - 1, kinds.Count);
    }

    [Theory]
    [InlineData(GanttPrecision.Day, 3, 3, false, false, "")]
    [InlineData(GanttPrecision.Day, 3, 3, false, true, "")]
    [InlineData(GanttPrecision.Day, 5, 10, false, false, "")]
    [InlineData(GanttPrecision.Day, 21, 29, true, false, "total")]
    [InlineData(GanttPrecision.Hour, 3, 5, false, false, "")]
    public async Task TheShadowOfANewTaskIsTheBarThatTheCommitDraws(GanttPrecision precision, int start, int finish, bool calendarDays, bool singleDayBars, string expected)
    {
        var gantt = Plan();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.Precision, precision)
            .Add(static p => p.ShowTotalRow, true)
            .Add(static p => p.SingleDayBars, singleDayBars)
            .Add(static p => p.TimeRange, November));
        var request = precision == GanttPrecision.Day
            ? new NewTaskRequest(Nov(start).DayNumber, Nov(finish).DayNumber, calendarDays)
            : new NewTaskRequest(TimePlace.Minutes(At(Nov(start), 10)), TimePlace.Minutes(At(Nov(finish), 15)), calendarDays);
        var source = gantt.Snapshot;
        var before = Bars(view);
        var renders = view.RenderCount;

        var drag = view.Instance.DragAddTask(request);

        Assert.Same(source, gantt.Snapshot);
        Assert.Equal(renders, view.RenderCount);
        Assert.Equal(expected, String.Join(',', drag.Ghosts.Select(Key)));
        AssertDrawn(view, before, drag, await Release(view, request));
    }

    [Theory]
    [InlineData(2, 6, 3, "g,s,total", "g>s")]
    [InlineData(2, 6, 0, "", "")]
    [InlineData(5, 9, 8, "total", "")]
    public async Task TheShadowsOfADropAreTheBarsThatTheCommitDraws(int row, int day, double length, string expected, string lines)
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(4), "g"), Task("b", Nov(5), Nov(6), "g"), Task("s", Nov(9), Nov(10))], [Link("g", "s")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.TimeRange, November));
        var request = new DropRequest(new ScriptDropItem("w1", "Work", "#123456", length, null), Nov(day).DayNumber, false, row, Stamp(view));
        var source = gantt.Snapshot;
        var before = Bars(view);
        var renders = view.RenderCount;

        var drag = view.Instance.DragDrop(request);

        Assert.Same(source, gantt.Snapshot);
        Assert.Equal(renders, view.RenderCount);
        Assert.Equal((expected, lines), (String.Join(',', drag.Ghosts.Select(Key).Order(StringComparer.Ordinal)), String.Join(',', drag.Links.Select(Key))));
        AssertDrawn(view, before, drag, await Release(view, request));
    }

    [Fact]
    public async Task ADropOnAResourceUsesItsCalendar()
    {
        var gantt = Staffed();
        CloseWednesdays(gantt, "p2");
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TimeRange, November).Add(static p => p.ViewMode, GanttViewMode.Resources));
        var request = new DropRequest(new ScriptDropItem("w1", "Work", null, 3, null), Nov(3).DayNumber, false, 4, Stamp(view));
        var before = Bars(view);

        var drag = view.Instance.DragDrop(request);
        var other = view.Instance.DragDrop(request with { Row = 0 });
        var stale = view.Instance.DragDrop(request with { RowStamp = request.RowStamp + 1 });

        Assert.Equal((160, 120), (drag.Task!.Right - drag.Task.Left, other.Task!.Right - other.Task.Left));
        Assert.Equal((null, "The schedule has changed. Try again."), (stale.Task, stale.Reason));
        AssertDrawn(view, before, drag, await Release(view, request));
    }

    [Fact]
    public async Task ANewTaskAndADropTakeThePlaceThatTheFunctionGives()
    {
        var gantt = Plan();
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.TimeRange, November)
            .Add(static p => p.TaskCorrector, static context => context.After with { Start = S(Nov(16)), Finish = F(Nov(18)) }));
        var added = new NewTaskRequest(Nov(11).DayNumber, Nov(12).DayNumber, false);
        var dropped = new DropRequest(new ScriptDropItem("w1", "Work", null, 5, null), Nov(10).DayNumber, false, 8, Stamp(view));

        var drawn = view.Instance.DragAddTask(added);
        var placed = view.Instance.DragDrop(dropped);

        Assert.All([drawn, placed], static x => Assert.Equal((Nov(16).DayNumber, Nov(18).DayNumber, 3), (x.Dates!.Start, x.Dates.Finish, x.Dates.Duration)));
        AssertDrawn(view, Bars(view), drawn, await Release(view, added));
        AssertDrawn(view, Bars(view), placed, await Release(view, dropped with { RowStamp = Stamp(view) }));
    }

    [Fact]
    public async Task ATaskThatStaysGetsAGhostWhenItsViolationComesOrGoes()
    {
        var gantt = Create([Task("p", Nov(2), Nov(4)), Task("q", Nov(5), Nov(6)) with { Mode = GanttTaskMode.Manual }], [Link("p", "q")]);
        var view = RenderView(gantt);

        var free = view.Instance.DragTask(new DragRequest(GanttOperation.Start, "p", Nov(3).DayNumber, false, gantt.Snapshot.Version), null);
        var comes = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "p", Nov(4).DayNumber, false, gantt.Snapshot.Version), null);
        await Commit(view, GanttOperation.Move, "p", Nov(4).DayNumber);
        var stays = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "p", Nov(5).DayNumber, false, gantt.Snapshot.Version), null);
        var goes = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "p", Nov(2).DayNumber, false, gantt.Snapshot.Version), null);

        Assert.Equal([false, true, true, false], new[] { free, comes, stays, goes }.Select(static x => Assert.Single(x.Links).Bad));
        Assert.Equal(["p"], free.Ghosts.Select(static x => x.Id));
        Assert.Equal([("p", false, false), ("q", true, true)], comes.Ghosts.Select(static x => (x.Id, x.Still, IsBad(x))));
        Assert.Equal(["p"], stays.Ghosts.Select(static x => x.Id));
        Assert.Equal([("p", false, false), ("q", true, false)], goes.Ghosts.Select(static x => (x.Id, x.Still, IsBad(x))));
    }

    [Fact]
    public void OnlyTheDrawnRowsGetGhosts()
    {
        var gantt = Create(Enumerable.Range(0, 300).Select(static x => Task($"t{x}", Nov(2), Nov(3))), Enumerable.Range(1, 299).Select(static x => Link("t0", $"t{x}", GanttDependencyType.StartToStart)));
        var view = RenderView(gantt);

        var drag = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "t0", Nov(4).DayNumber, false, gantt.Snapshot.Version), null);

        Assert.InRange(view.Instance.RenderLast, 1, 298);
        Assert.Equal(Enumerable.Range(view.Instance.RenderFirst, view.Instance.RenderLast - view.Instance.RenderFirst + 1), drag.Ghosts.Select(static x => x.Row));
    }

    [Fact]
    public void ACollapsedGroupIsShownInsteadOfItsSubtasks()
    {
        var gantt = Plan();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["h"]).Add(static p => p.TaskFilter, static x => x.Id != "m"));

        var drag = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, gantt.Snapshot.Version), null);

        Assert.Equal([("g", 0), ("a", 1), ("b", 2), ("c", 3), ("h", 4)], drag.Ghosts.Select(static x => (x.Id, x.Row)));
    }

    [Fact]
    public void TheLinesOfHiddenTasksGoToTheRowsThatShowThem()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("b", Nov(4), Nov(5), "g"), Task("c", Nov(6), Nov(6), "g"), Task("d", Nov(9), Nov(9))], [Link("a", "b"), Link("b", "c"), Link("c", "d")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));
        var request = new DragRequest(GanttOperation.Move, "a", Nov(3).DayNumber, false, gantt.Snapshot.Version);

        var shown = view.Instance.DragTask(request, null);
        view.Render(static parameters => parameters.Add(static p => p.ShowDependencies, false));
        var hidden = view.Instance.DragTask(request, null);

        Assert.Equal([("a", "b", 0, 1), ("c", "d", 1, 2)], shown.Links.Select(static x => (x.From, x.To, x.FromRow, x.ToRow)));
        Assert.Empty(hidden.Links);
    }

    [Fact]
    public async Task ALineThatPassesTheDrawnRowsIsRoutedBetweenTheRowsOutside()
    {
        var gantt = Create(Enumerable.Range(0, 300).Select(static x => Task($"t{x}", Nov(2), Nov(3))), [Link("t0", "t299"), Link("t299", "t1", GanttDependencyType.StartToStart), Link("t0", "t5")]);
        var view = RenderView(gantt);
        await view.InvokeAsync(() => new GanttScriptBridge(view.Instance).SetWindow(view.Instance.Axis.Origin.DayNumber, 150, 170, view.Instance.FirstDay, view.Instance.LastDay));

        var drag = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "t0", Nov(4).DayNumber, false, gantt.Snapshot.Version), null);

        Assert.InRange(view.Instance.RenderFirst, 6, 150);
        Assert.Empty(drag.Ghosts);
        Assert.Equal([("t0", "t299", 0, 299), ("t299", "t1", 299, 1)], drag.Links.Select(static x => (x.From, x.To, x.FromRow, x.ToRow)).OrderBy(static x => x.FromRow));
    }

    [Fact]
    public void OnTheResourceViewEveryBarOfAMovedTaskHasAGhostOnItsRowAndLane()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.CollapsedResourceIds, ["p1"]));

        var moved = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, gantt.Snapshot.Version), null);

        Assert.Equal([("a", 0, 0), ("c", 0, 1), ("c", 2, 0)], moved.Ghosts.Select(static x => (x.Id, x.Row, x.Lane)));
        Assert.Equal(PlacesOf(view, "a", "c"), moved.Ghosts.Select(static x => (x.Row, x.Lane)));
        Assert.Empty(moved.Links);
    }

    [Fact]
    public void ADragToAnotherResourceUsesItsCalendar()
    {
        var gantt = Staffed();
        CloseWednesdays(gantt, "p2");
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));
        var request = new DragRequest(GanttOperation.Move, "a", Nov(3).DayNumber, false, gantt.Snapshot.Version, 1, 4, Stamp(view));

        var dropped = view.Instance.DragTask(request, null);
        var kept = view.Instance.DragTask(request with { FromRow = -1, ToRow = -1 }, null);
        var stale = view.Instance.DragTask(request with { RowStamp = request.RowStamp + 1 }, null);

        Assert.Equal((120, 80), (dropped.Task!.Right - dropped.Task.Left, kept.Task!.Right - kept.Task.Left));
        Assert.Null(stale.Task);
    }

    [Fact]
    public void ABarThatStopsIsAnsweredWithThePlaceAndTheDatesWhereItStops()
    {
        var gantt = Plan();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;

        var stopped = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "b", Nov(3).DayNumber, false, version), null);
        var start = view.Instance.DragTask(new DragRequest(GanttOperation.Start, "b", Nov(3).DayNumber, false, version), null);
        var free = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "b", Nov(9).DayNumber, false, version), null);

        Assert.Equal([(Nov(5), Nov(6)), (Nov(5), Nov(10)), (Nov(9), Nov(10))], new[] { stopped, start, free }.Select(static x => (Day(x.Dates!.Start), Day(x.Dates.Finish))));
        Assert.Equal([TimePlace.Minutes(S(Nov(5))), TimePlace.Minutes(F(Nov(6)))], stopped.Dates!.Times);
        Assert.Equal((80, 160), (stopped.Task!.Right - stopped.Task.Left, free.Task!.Left - stopped.Task.Left));
        Assert.All([stopped, start, free], static x => Assert.Null(x.Reason));
        Assert.Empty(stopped.Ghosts);

        static DateOnly Day(long value) => DateOnly.FromDayNumber((int)value);
    }

    [Fact]
    public void ARefusedPlaceHasTheTextOfTheFunctionAndIsCheckedOnce()
    {
        var gantt = Plan();
        var asked = new List<(GanttOperation, string, DateTime)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskValidator, context =>
        {
            var after = context.Changes.After.Find("d")!;
            asked.Add((context.Operation, String.Join(',', context.TaskIds), after.Finish));
            return after.Finish > F(Nov(16)) ? "Frozen from the 17th" : null;
        }));
        var request = new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, gantt.Snapshot.Version);

        var free = view.Instance.DragTask(request, null);
        var refused = view.Instance.DragTask(request with { Value = Nov(5).DayNumber }, null);
        var again = view.Instance.DragTask(request with { Value = Nov(5).DayNumber }, null);
        var both = view.Instance.DragTask(request with { Value = Nov(5).DayNumber }, new GanttSelection { TaskIds = ["a", "z"] });

        Assert.Equal((null, true), (free.Reason, free.Ghosts.Count > 1));
        Assert.All([refused, again, both], static x => Assert.Equal(("Frozen from the 17th", null, null, 0), (x.Reason, x.Task, x.Dates, x.Ghosts.Count + x.Links.Count)));
        Assert.Equal([(GanttOperation.Move, "a", F(Nov(16))), (GanttOperation.Move, "a", F(Nov(17))), (GanttOperation.Move, "a,z", F(Nov(17)))], asked);
    }

    [Fact]
    public void ATaskThatIsNotAddedYetIsCheckedOnceAtEachPlaceByATemporaryId()
    {
        var gantt = Plan();
        var asked = new List<(GanttOperation Operation, string? Value, string Id)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskValidator, context =>
        {
            var id = Assert.Single(context.TaskIds);
            Assert.Equal([id], context.Changes.AddedTasks);
            asked.Add((context.Operation, context.Value, id));
            return context.Changes.After.Find(id)!.Finish > F(Nov(16)) ? "Frozen from the 17th" : null;
        }));
        var added = new NewTaskRequest(Nov(11).DayNumber, Nov(16).DayNumber, false);
        var dropped = new DropRequest(new ScriptDropItem("w1", "Work", null, 3, null), Nov(12).DayNumber, false, 8, Stamp(view));

        var drawn = view.Instance.DragAddTask(added);
        var late = view.Instance.DragAddTask(added with { Finish = Nov(17).DayNumber });
        var again = view.Instance.DragAddTask(added with { Finish = Nov(17).DayNumber });
        var placed = view.Instance.DragDrop(dropped);
        var refused = view.Instance.DragDrop(dropped with { Start = Nov(13).DayNumber });

        Assert.All([drawn, placed], static x => Assert.Equal((null, false, false), (x.Reason, x.Task is null, x.Dates is null)));
        Assert.All([late, again, refused], static x => Assert.Equal(("Frozen from the 17th", null, null, 0), (x.Reason, x.Task, x.Dates, x.Ghosts.Count + x.Links.Count)));
        Assert.Equal([(GanttOperation.AddTask, null), (GanttOperation.AddTask, null), (GanttOperation.Drop, "w1"), (GanttOperation.Drop, "w1")], asked.Select(static x => (x.Operation, x.Value)));
        Assert.All(asked, x => Assert.Null(gantt.Find(x.Id)));
    }

    [Fact]
    public async Task TheProgressIsAnsweredAsTheCommitDrawsIt()
    {
        var gantt = Plan();
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.TimeRange, November)
            .Add(static p => p.TaskCorrector, static context => context.After with { Progress = (context.After.Progress + 5) / 10 * 10 })
            .Add(static p => p.TaskValidator, static context => context.Changes.After.Find("d")!.Progress > 50 ? "Half at most" : null));
        var request = new DragRequest(GanttOperation.Progress, "d", 37, false, gantt.Snapshot.Version);

        var drag = view.Instance.DragTask(request, null);
        var refused = view.Instance.DragTask(request with { Value = 58 }, null);

        Assert.Equal((40, null), (drag.Task!.Progress, drag.Reason));
        Assert.Empty(drag.Ghosts);
        Assert.Equal((null, "Half at most"), (refused.Task, refused.Reason));
        AssertDrawn(view, Bars(view), drag, await Release(view, request));
    }

    [Theory]
    [InlineData(GanttDurationUnit.WorkingDays, 2)]
    [InlineData(GanttDurationUnit.WorkingHours, 8)]
    [InlineData(GanttDurationUnit.WorkingMinutes, 480)]
    public async Task TheDurationIsTheOneOfTheTable(GanttDurationUnit unit, double expected)
    {
        var gantt = Plan();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "half", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }], GanttCalendar.Default.Id);
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.DurationUnit, unit)
            .Add(static p => p.TimeRange, November)
            .Add(static p => p.TaskCorrector, static context => context.After with { CalendarId = "half" }));
        var request = new DragRequest(GanttOperation.Move, "z", Nov(16).DayNumber, false, gantt.Snapshot.Version);

        var drag = view.Instance.DragTask(request, null);

        Assert.Equal(expected, drag.Dates!.Duration);
        AssertDrawn(view, Bars(view), drag, await Release(view, request));
    }

    [Fact]
    public void ADragThatTheCommitWouldRefuseHasNoGhosts()
    {
        var gantt = Plan();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static x => x.Id == "z" ? GanttTaskPermissions.Progress : GanttTaskPermissions.All));
        var version = gantt.Snapshot.Version;
        gantt.SetDates("c", S(Nov(12)), F(Nov(13)));

        var locked = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "z", Nov(18).DayNumber, false, version), null);
        var stale = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "c", Nov(10).DayNumber, false, version), null);
        var gone = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "none", Nov(10).DayNumber, false, version), null);
        var other = view.Instance.DragTask(new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, version), null);

        Assert.All([locked, stale, gone], static x => Assert.Null(x.Task));
        Assert.All([locked, stale, gone], static x => Assert.Empty(x.Ghosts));
        Assert.Equal(["This task can't be changed.", "The schedule has changed. Try again.", "The schedule has changed. Try again.", null], new[] { locked, stale, gone, other }.Select(static x => x.Reason));
        Assert.NotEmpty(other.Ghosts);
    }

    [Fact]
    public void TheSamePlaceIsCalculatedOnceUntilTheScheduleOrTheSelectionChanges()
    {
        var gantt = Plan();
        var corrected = new List<string>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskCorrector, context =>
        {
            corrected.Add(context.After.Id);
            return context.After;
        }));
        var request = new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, gantt.Snapshot.Version);
        var both = new GanttSelection { TaskIds = ["a", "z"] };

        view.Instance.DragTask(request, null);
        view.Instance.DragTask(request, null);
        Assert.Equal(["a"], corrected);

        view.Instance.DragTask(request, both);
        view.Instance.DragTask(request, both);
        Assert.Equal(["a", "a", "z"], corrected);

        gantt.SetProgress("z", 10);
        view.Instance.DragTask(request, both);
        view.Instance.DragTask(request with { Value = Nov(5).DayNumber }, both);
        Assert.Equal(["a", "a", "z", "a", "z", "a", "z"], corrected);
    }

    [Theory]
    [InlineData(160_000, false)]
    [InlineData(160_001, true)]
    public void ACalculationOfMoreThanSixteenMillisecondsIsHeavy(long ticks, bool heavy)
    {
        var gantt = Plan();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TimeProvider, new SteppingTime(ticks)));

        Assert.Equal(heavy, view.Instance.DragTask(new DragRequest(GanttOperation.Move, "a", Nov(4).DayNumber, false, gantt.Snapshot.Version), null).Heavy);
    }

    [Fact]
    public async Task TheScriptGetsTheGhostsWithTheAxisTheyAreMeasuredOn()
    {
        var gantt = Create([Task("a", Nov(2), Nov(3)) with { Color = "#123456", Progress = 50 }, Task("b", Nov(4), Nov(5))], [Link("a", "b")]);
        var view = RenderView(gantt);
        var bridge = new GanttScriptBridge(view.Instance);
        var stamp = Stamp(view);

        var answer = await bridge.DragTaskAsync("finish", "a", Nov(4).DayNumber, false, gantt.Snapshot.Version, -1, -1, stamp, null);
        await DisposeComponentsAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => bridge.DragTaskAsync("move", "a", Nov(4).DayNumber, false, gantt.Snapshot.Version, -1, -1, 0, null));

        var origin = Nov(2).DayNumber - answer.GetProperty("origin").GetInt32();
        Assert.Equal((40, stamp, false), (answer.GetProperty("dayWidth").GetDouble(), answer.GetProperty("rowStamp").GetInt32(), answer.GetProperty("heavy").GetBoolean()));
        Assert.Equal(("a", origin * 40, (origin + 3) * 40), PlaceOf(answer.GetProperty("task")));
        Assert.Equal((Nov(2).DayNumber, Nov(4).DayNumber, 2), (answer.GetProperty("dates").GetProperty("start").GetInt32(), answer.GetProperty("dates").GetProperty("finish").GetInt32(), answer.GetProperty("dates").GetProperty("times").GetArrayLength()));
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("reason").ValueKind);
        var ghosts = answer.GetProperty("ghosts").EnumerateArray().ToArray();
        Assert.Equal([("a", origin * 40, (origin + 3) * 40), ("b", (origin + 3) * 40, (origin + 5) * 40)], ghosts.Select(PlaceOf));
        Assert.Equal("#123456", ghosts[0].GetProperty("color").GetString());
        Assert.False(ghosts[1].TryGetProperty("color", out _));
        Assert.Equal((50, "mussel-gantt-task mussel-gantt-is-in-progress"), (ghosts[0].GetProperty("progress").GetInt32(), ghosts[0].GetProperty("classes").GetString()));
        Assert.Equal((1, 0, (int)BarShape.Bar, false), (ghosts[1].GetProperty("row").GetInt32(), ghosts[1].GetProperty("lane").GetInt32(), ghosts[1].GetProperty("shape").GetInt32(), ghosts[1].GetProperty("still").GetBoolean()));
        var link = Assert.Single(answer.GetProperty("links").EnumerateArray());
        Assert.Equal(("a", "b", 0, 1), (link.GetProperty("from").GetString(), link.GetProperty("to").GetString(), link.GetProperty("fromRow").GetInt32(), link.GetProperty("toRow").GetInt32()));
        Assert.Equal(((origin + 3) * 40, (origin + 3) * 40), (link.GetProperty("fromX").GetInt32(), link.GetProperty("toX").GetInt32()));
        Assert.Equal((true, true, false), (link.GetProperty("exitRight").GetBoolean(), link.GetProperty("enterLeft").GetBoolean(), link.GetProperty("bad").GetBoolean()));

        static (string? Id, int Left, int Right) PlaceOf(JsonElement x) => (x.GetProperty("id").GetString(), x.GetProperty("left").GetInt32(), x.GetProperty("right").GetInt32());
    }

    [Fact]
    public async Task TheScriptGetsTheShadowsOfANewTaskAndOfADrop()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g")]);
        var view = RenderView(gantt);
        var bridge = new GanttScriptBridge(view.Instance);
        var stamp = Stamp(view);

        var added = await bridge.DragAddTaskAsync(Nov(4).DayNumber, Nov(9).DayNumber, false);
        var dropped = await bridge.DragDropAsync("w1", "Work", "#123456", 16, (int)GanttDurationUnit.WorkingHours, Nov(4).DayNumber, false, 0, stamp);
        await DisposeComponentsAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => bridge.DragAddTaskAsync(Nov(4).DayNumber, Nov(9).DayNumber, false));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => bridge.DragDropAsync(null, null, null, null, null, Nov(4).DayNumber, false, 0, 0));

        Assert.Equal((Nov(4).DayNumber, Nov(9).DayNumber, 4d), DatesOf(added));
        Assert.Equal((Nov(4).DayNumber, Nov(5).DayNumber, 2d), DatesOf(dropped));
        Assert.All([added, dropped], static x => Assert.Equal("g", Assert.Single(x.GetProperty("ghosts").EnumerateArray()).GetProperty("id").GetString()));
        Assert.All([added, dropped], x => Assert.Equal(("mussel-gantt-task mussel-gantt-is-not-started", (int)BarShape.Bar, stamp, false), (x.GetProperty("task").GetProperty("classes").GetString(), x.GetProperty("task").GetProperty("shape").GetInt32(), x.GetProperty("rowStamp").GetInt32(), x.GetProperty("task").TryGetProperty("color", out _))));

        static (int Start, int Finish, double Duration) DatesOf(JsonElement x) => (x.GetProperty("dates").GetProperty("start").GetInt32(), x.GetProperty("dates").GetProperty("finish").GetInt32(), x.GetProperty("dates").GetProperty("duration").GetDouble());
    }

    [Fact]
    public void TheRouteFixtureMatchesTheLines()
    {
        var expected = Routes();
        if (Environment.GetEnvironmentVariable("MUSSELGANTT_UPDATE_FIXTURES") == "1")
        {
            File.WriteAllText(RoutePath, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));
        }

        Assert.True(File.Exists(RoutePath), "Run the tests once with MUSSELGANTT_UPDATE_FIXTURES=1 to write the fixture.");
        Assert.Equal(expected, File.ReadAllText(RoutePath).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static string Routes()
    {
        const double x = 100.25;
        const double y = 42;
        const double height = 28;
        double[] across = [-60, -24.25, -24, -12.5, 0, 12.5, 24, 24.25, 60];
        double[] down = [-56, -28, 28, 84];
        var lines = new List<string>();
        foreach (var (exitRight, enterLeft) in new[] { (true, true), (true, false), (false, true), (false, false) })
        {
            foreach (var dx in across)
            {
                lines.AddRange(down.Select(dy => JsonSerializer.Serialize<object[]>([x, y, exitRight, x + dx, y + dy, enterLeft, height, Geometry.Route(x, y, exitRight, x + dx, y + dy, enterLeft, height)])));
            }
        }

        return $"{{\n  \"lines\": [\n    {String.Join(",\n    ", lines)}\n  ]\n}}\n";
    }

    private static Gantt Plan() => Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(4), "g") with { Progress = 40 },
            Task("b", Nov(5), Nov(6), "g"),
            Milestone("m", Nov(6), "g"),
            Task("c", Nov(9), Nov(10)) with { Mode = GanttTaskMode.Manual },
            Task("h", Nov(9), Nov(9)),
            Task("d", Nov(9), Nov(12), "h"),
            Task("e", Nov(10), Nov(10), "h") with { Progress = 50 },
            Task("z", Nov(23), Nov(24))
        ],
        [Link("a", "b"), Link("b", "m"), Link("b", "c"), Link("m", "d")]);

    private static Gantt Staffed()
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "p1", Name = "Kim" });
            gantt.Add(new GanttResource { Id = "p2", Name = "Lee" });
            gantt.Add(Task("a", Nov(2), Nov(3)) with { Assignments = [new GanttAssignment("p1")] });
            gantt.Add(Task("b", Nov(4), Nov(9)) with { Assignments = [new GanttAssignment("p1")] });
            gantt.Add(Task("c", Nov(4), Nov(5)) with { Assignments = [new GanttAssignment("p1"), new GanttAssignment("p2")] });
            gantt.Connect(Link("a", "c"));
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static void CloseWednesdays(Gantt gantt, string resourceId)
    {
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "short", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Wednesday }, new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }] }], GanttCalendar.Default.Id);
        gantt.Replace(gantt.Snapshot.FindResource(resourceId)! with { CalendarId = "short" });
    }

    private static ScriptDrag Drag(IRenderedComponent<MusselGanttView> view, object request, GanttSelection? selection) => request switch
    {
        NewTaskRequest added => view.Instance.DragAddTask(added),
        DropRequest dropped => view.Instance.DragDrop(dropped),
        AssignRequest assigned => view.Instance.DragAssign(assigned),
        DragRequest dragged => view.Instance.DragTask(dragged, selection),
        _ => throw new ArgumentOutOfRangeException(nameof(request))
    };

    private static Task<ScriptCommitResult> Release(IRenderedComponent<MusselGanttView> view, object request, GanttSelection? selection = null, int seen = 0) => request switch
    {
        NewTaskRequest added => view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(added, seen, selection)),
        DropRequest dropped => view.InvokeAsync(() => view.Instance.CommitDropAsync(dropped, seen, selection)),
        AssignRequest assigned => view.InvokeAsync(() => view.Instance.CommitAssignAsync(assigned, seen, selection)),
        DragRequest dragged => Commit(view, dragged.Operation, dragged.Id, dragged.Value, dragged.CalendarDays, selection, seen),
        _ => throw new ArgumentOutOfRangeException(nameof(request))
    };

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, GanttOperation operation, string id, long value, bool calendarDays = false, GanttSelection? selection = null, int seen = 0) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(operation, id, value, calendarDays, view.Instance.Gantt.Snapshot.Version, seen, selection));

    private static void AssertDrawn(IRenderedComponent<MusselGanttView> view, Dictionary<string, Bar> before, ScriptDrag drag, ScriptCommitResult result)
    {
        Assert.True(result.Accepted, result.Reason);
        var id = drag.Task!.Id;
        if (result.Id is { } created)
        {
            Assert.NotEqual(created, id);
            id = created;
        }

        var after = Bars(view);
        var bar = view.Find($".mussel-gantt-bars [data-id='{id}']");
        AssertSame(after[id], drag.Task);
        Assert.Equal((Number(bar.GetAttribute("data-start")), Number(bar.GetAttribute("data-finish"))), (drag.Dates!.Start, drag.Dates.Finish));
        Assert.Equal(view.Find($".mussel-gantt-table [data-id='{id}'] [data-col='Duration']").TextContent.TrimEnd('d', 'h', 'm'), drag.Dates.Duration.ToString(CultureInfo.InvariantCulture));
        Assert.All(drag.Ghosts, x => AssertSame(after[Key(x)], x));
        Assert.All(after.Where(x => before.TryGetValue(x.Key, out var old) && (x.Key != id) && !SamePlace(old, x.Value)), x => Assert.Contains(drag.Ghosts, y => Key(y) == x.Key));
    }

    private static Dictionary<string, Bar> Bars(IRenderedComponent<MusselGanttView> view) =>
        view.FindAll(".mussel-gantt-bars .mussel-gantt-task").DistinctBy(static x => x.GetAttribute("data-id")).ToDictionary(static x => x.GetAttribute("data-id") ?? "total", BarOf, StringComparer.Ordinal);

    private static Dictionary<string, (string Path, bool Bad)> Lines(IRenderedComponent<MusselGanttView> view) =>
        view.FindAll(".mussel-gantt-links .mussel-gantt-link").ToDictionary(static x => $"{x.GetAttribute("data-from")}>{x.GetAttribute("data-to")}", static x => (x.GetAttribute("d")!, x.ClassList.Contains("mussel-gantt-link-bad")), StringComparer.Ordinal);

    private static (string Path, bool Bad) LineOf(IRenderedComponent<MusselGanttView> view, ScriptGhostLink link)
    {
        double height = view.Instance.RowHeight;
        return (Geometry.Route(link.FromX, (link.FromRow + 0.5) * height, link.ExitRight, link.ToX, (link.ToRow + 0.5) * height, link.EnterLeft, height), link.Bad);
    }

    private static Bar BarOf(IElement bar)
    {
        var bad = bar.ClassList.Contains("mussel-gantt-bad");
        if (bar.QuerySelector(".mussel-gantt-diamond")?.GetAttribute("transform") is { } transform)
        {
            var center = Number(transform[(transform.IndexOf('(', StringComparison.Ordinal) + 1)..transform.IndexOf(',', StringComparison.Ordinal)]);
            return new Bar(BarShape.Diamond, center, 0, 0, bad);
        }

        if (bar.QuerySelector("circle.mussel-gantt-rest") is { } dot)
        {
            return new Bar(BarShape.Dot, Number(dot.GetAttribute("cx")), 0, 0, bad);
        }

        var rest = bar.QuerySelector(".mussel-gantt-rest")!;
        return new Bar(BarShape.Bar, Number(rest.GetAttribute("x")), Number(rest.GetAttribute("width")), Number(bar.QuerySelector(".mussel-gantt-done")?.GetAttribute("width") ?? "0"), bad);
    }

    private static Bar BarOf(ScriptGhost ghost) => ghost.Shape == BarShape.Bar
        ? new Bar(ghost.Shape, ghost.Left, ghost.Right - ghost.Left, ghost.Done - ghost.Left, IsBad(ghost))
        : new Bar(ghost.Shape, (ghost.Left + ghost.Right) / 2, 0, 0, IsBad(ghost));

    private static (int Row, int Lane)[] PlacesOf(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        [.. view.FindAll(".mussel-gantt-bars .mussel-gantt-task").Where(x => ids.Contains(x.GetAttribute("data-id"))).Select(static x => ((int)Number(x.GetAttribute("data-row")), (int)Number(x.GetAttribute("data-lane") ?? "0"))).Order()];

    private static double Number(string? text) => Double.Parse(text!, CultureInfo.InvariantCulture);

    private static bool IsBad(ScriptGhost ghost) => ghost.Classes.Split(' ').Contains("mussel-gantt-bad");

    private static string Key(ScriptGhost ghost) => ghost.Id.Length > 0 ? ghost.Id : "total";

    private static string Key(ScriptGhostLink link) => $"{link.From}>{link.To}";

    private static bool Same(Bar x, Bar y) => SamePlace(x, y) && (Math.Abs(x.Done - y.Done) <= Tolerance);

    private static bool SamePlace(Bar x, Bar y) => (x.Shape == y.Shape) && (x.Bad == y.Bad) && (Math.Abs(x.Left - y.Left) <= Tolerance) && (Math.Abs(x.Width - y.Width) <= Tolerance);

    private static void AssertSame(Bar bar, ScriptGhost ghost) => Assert.True(Same(bar, BarOf(ghost)), $"{Key(ghost)}: {BarOf(ghost)}\nbar: {bar}");

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.DayWidth, 40);
            configure?.Invoke(parameters);
        });

    private sealed record Bar(BarShape Shape, double Left, double Width, double Done, bool Bad);

    private sealed class SteppingTime(long step) : TimeProvider
    {
        private long timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => timestamp += step;
    }
}
