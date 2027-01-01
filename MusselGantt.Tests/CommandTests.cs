namespace MusselGantt;

using System.Text.Json;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CommandTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public CommandTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void EveryCommandHasADisplayNameInBothLanguages()
    {
        var view = RenderView(Sample());

        foreach (var command in view.Instance.Commands.All)
        {
            Assert.True(GanttTexts.English.Commands.ContainsKey(command.Name), command.Name);
            Assert.True(MusselGantt.Languages.Japanese.JapaneseTexts.Default.Commands.ContainsKey(command.Name), command.Name);
        }

        Assert.Equal("Indent", view.Instance.Commands[GanttCommands.Indent].DisplayName);
    }

    [Fact]
    public void ShiftArrowsIndentAndTheFinishNudgesHaveNoKeys()
    {
        var commands = RenderView(Sample()).Instance.Commands;

        Assert.Equal(["Alt+Shift+ArrowRight"], commands[GanttCommands.Indent].Keys);
        Assert.Equal(["Alt+Shift+ArrowLeft"], commands[GanttCommands.Outdent].Keys);
        Assert.Empty(commands[GanttCommands.EndEarlier].Keys);
        Assert.Empty(commands[GanttCommands.EndLater].Keys);
        Assert.Equal(["Alt+ArrowRight"], commands[GanttCommands.MoveLater].Keys);
    }

    [Fact]
    public async Task IndentOutdentAndMovesFollowTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "a");
        Assert.False(view.Instance.Commands[GanttCommands.Indent].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.MoveUp].IsEnabled);
        await Select(view, "b");
        Assert.False(view.Instance.Commands[GanttCommands.Indent].IsEnabled);
        await Select(view, "c");
        await Execute(view, GanttCommands.Indent);
        Assert.Equal("g", gantt.Find("c")!.ParentId);
        await Execute(view, GanttCommands.Outdent);
        Assert.Null(gantt.Find("c")!.ParentId);
        await Select(view, "b");
        await Execute(view, GanttCommands.MoveUp);
        Assert.Equal(["b", "a", "m"], gantt.Snapshot.GetChildren("g").Select(static x => x.Id));
    }

    [Fact]
    public async Task OutdentTakesTheSiblingsBelowOrMovesNothing()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Milestone("m", Nov(2), "g"),
                Task("a", Nov(2), Nov(2), "g"),
                Task("b", Nov(4), Nov(4), "g"),
                Task("x", Nov(3), Nov(3))
            ],
            [Link("a", "x"), Link("x", "b")]);
        var view = RenderView(gantt);

        await Select(view, "m");
        Assert.False(view.Instance.Commands[GanttCommands.Outdent].IsEnabled);
        await Select(view, "a");
        await Execute(view, GanttCommands.Outdent);
        Assert.Equal(["m", "a", "b"], gantt.Snapshot.GetChildren("g").Select(static x => x.Id));
        Assert.False(gantt.CanUndo);

        gantt.Disconnect("x", "b");
        await Execute(view, GanttCommands.Outdent);
        Assert.Equal(["g", "a", "x"], gantt.Snapshot.TopLevel.Select(static x => x.Id));
        Assert.Equal(["b"], gantt.Snapshot.GetChildren("a").Select(static x => x.Id));
    }

    [Theory]
    [InlineData(GanttCommands.Indent, "a,b,c", "a|b>a|c>a|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.Indent, "x,y", "a|b|c|g|x>g|y>x|h|z>h")]
    [InlineData(GanttCommands.Outdent, "a,x,y", "a|b|c|g|x|y|h|z>h")]
    [InlineData(GanttCommands.MoveUp, "a,c", "a|c|b|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.MoveUp, "a,b,g", "a|b|g|x>g|y>g|c|h|z>h")]
    [InlineData(GanttCommands.MoveUp, "b,c", "b|c|a|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.MoveUp, "b,x,y,z", "b|a|c|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.MoveUp, "x,y,h", "a|b|c|h|z>h|g|x>g|y>g")]
    [InlineData(GanttCommands.MoveDown, "b,x,y,h", "a|c|b|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.MoveDown, "a,b", "c|a|b|g|x>g|y>g|h|z>h")]
    [InlineData(GanttCommands.MoveDown, "a,x,y,z", "b|a|c|g|x>g|y>g|h|z>h")]
    public async Task TheTasksThatCannotMoveStayAndTheOthersKeepTheirOrder(string command, string selected, string expected)
    {
        var gantt = Rows();
        var view = RenderView(gantt);

        await Select(view, selected.Split(','));
        await Execute(view, command);

        Assert.Equal(expected, RowsOf(gantt));
        Assert.Empty(Reasons());
    }

    [Theory]
    [InlineData(GanttCommands.Indent, "a")]
    [InlineData(GanttCommands.Indent, "a,x")]
    [InlineData(GanttCommands.Outdent, "a,b")]
    [InlineData(GanttCommands.MoveUp, "a,b,c")]
    [InlineData(GanttCommands.MoveUp, "a,b,x,y,z")]
    [InlineData(GanttCommands.MoveDown, "g,h")]
    [InlineData(GanttCommands.MoveDown, "x,y,h")]
    public async Task ACommandWithoutATaskToMoveIsDisabled(string command, string selected)
    {
        var gantt = Rows();
        var view = RenderView(gantt);

        await Select(view, selected.Split(','));
        Assert.False(view.Instance.Commands[command].IsEnabled);
        await Execute(view, command);

        Assert.Equal("a|b|c|g|x>g|y>g|h|z>h", RowsOf(gantt));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task OnlyACycleShowsItsReason()
    {
        var gantt = Create(
            [Task("a", Nov(2), Nov(2)), Task("b", Nov(4), Nov(4)), Task("c", Nov(5), Nov(5)), Task("x", Nov(3), Nov(3))],
            [Link("a", "x"), Link("x", "b")]);
        var view = RenderView(gantt);

        await Select(view, "a", "b", "c");
        await Execute(view, GanttCommands.Indent);

        Assert.Equal("a|b|c>b|x", RowsOf(gantt));
        Assert.Equal(["This would create a circular dependency."], Reasons());
    }

    [Fact]
    public async Task LinkJoinsTheTasksInTableOrderAndUnlinkClearsOneTask()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "c", "a");
        await Execute(view, GanttCommands.Link);
        Assert.NotNull(gantt.Snapshot.FindDependency("a", "c"));
        await Select(view, "b");
        await Execute(view, GanttCommands.Unlink);
        Assert.Null(gantt.Snapshot.FindDependency("a", "b"));
        Assert.Null(gantt.Snapshot.FindDependency("b", "m"));
        Assert.NotNull(gantt.Snapshot.FindDependency("a", "c"));
    }

    [Fact]
    public async Task InsertAddsAnAutoTaskBeforeTheActiveRow()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "b");
        await Execute(view, GanttCommands.InsertTask);

        var children = gantt.Snapshot.GetChildren("g");
        var inserted = children[1];
        Assert.Equal(["a", inserted.Id, "b", "m"], children.Select(static x => x.Id));
        Assert.Equal((Nov(2), Nov(2), GanttTaskMode.Auto), (DaysOf(gantt, inserted).Start, DaysOf(gantt, inserted).Finish, inserted.Mode));
        Assert.Equal((inserted.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));
    }

    [Fact]
    public async Task DeleteRaisesTheEventsAndUndoBringsTheTasksBack()
    {
        var gantt = Sample();
        GanttDeletingEventArgs? deleting = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Deleting, e => deleting = e));

        await Select(view, "g");
        await Execute(view, GanttCommands.Delete);
        Assert.Equal(["c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(["g"], deleting!.TaskIds);
        Assert.Contains("a", deleting.Changes.DeletedTasks);
        await Execute(view, GanttCommands.Undo);
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.Contains("g", view.Instance.Selection.TaskIds);
        await Execute(view, GanttCommands.Redo);
        Assert.Single(gantt.Snapshot.Tasks);
    }

    [Fact]
    public async Task DeletingASelectedDependencyKeepsTheTasks()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await view.InvokeAsync(() => view.Instance.SelectAsync([], [new GanttDependencyKey("a", "b")]));
        await Execute(view, GanttCommands.Delete);

        Assert.Null(gantt.Snapshot.FindDependency("a", "b"));
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public async Task NudgesMoveByOneWorkingDay()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "c");
        await Execute(view, GanttCommands.MoveLater);
        Assert.Equal((Nov(12), Nov(16)), DatesOf(gantt, "c"));
        await Execute(view, GanttCommands.EndEarlier);
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "c"));
        await Select(view, "g");
        Assert.False(view.Instance.Commands[GanttCommands.EndLater].IsEnabled);
    }

    [Theory]
    [InlineData(3, GanttLagUnit.WorkingDays, 16, 18)]
    [InlineData(-7, GanttLagUnit.WorkingDays, 2, 4)]
    [InlineData(7, GanttLagUnit.CalendarDays, 18, 20)]
    [InlineData(3, GanttLagUnit.CalendarDays, 16, 18)]
    [InlineData(-9, GanttLagUnit.CalendarDays, 2, 4)]
    [InlineData(16, GanttLagUnit.WorkingHours, 13, 17)]
    [InlineData(480, GanttLagUnit.WorkingMinutes, 12, 16)]
    [InlineData(1, GanttLagUnit.WorkingWeeks, 18, 20)]
    [InlineData(-0.05, GanttLagUnit.WorkingMonths, 10, 12)]
    public async Task MoveByShiftsTheSelectedTasksByTheGivenAmountInOneStep(double value, GanttLagUnit unit, int start, int finish)
    {
        var gantt = Sample();
        var changing = new List<GanttTaskChangingEventArgs>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskChanging, changing.Add));

        await Select(view, "c");
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(value, unit)));

        Assert.Equal((Nov(start), Nov(finish)), DatesOf(gantt, "c"));
        Assert.Equal((GanttOperation.Move, "c"), (Assert.Single(changing).Operation, Assert.Single(changing[0].TaskIds)));
        await Execute(view, GanttCommands.Undo);
        Assert.Equal((Nov(11), Nov(13)), DatesOf(gantt, "c"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task MoveByMovesGroupsAndNeedsAnAmountInTheRange()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var command = view.Instance.Commands[GanttCommands.MoveBy];
        Assert.False(command.IsEnabled);
        Assert.Empty(command.Keys);

        await Select(view, "g", "c");
        Assert.True(command.IsEnabled);
        await Execute(view, GanttCommands.MoveBy, "5");
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(100, GanttLagUnit.Percent)));
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(0)));
        Assert.False(gantt.CanUndo);
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(5)));
        Assert.Equal((Nov(9), Nov(13)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(16), Nov(16)), DatesOf(gantt, "b"));
        Assert.Equal(F(Nov(17)), gantt.Find("m")!.Start);
        Assert.Equal((Nov(18), Nov(20)), DatesOf(gantt, "c"));

        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(1e12)));
        Assert.Equal(["The value 'Mon 11/9/2026' is out of range."], Reasons());
    }

    [Theory]
    [InlineData(1e12, GanttLagUnit.CalendarDays)]
    [InlineData(-1e12, GanttLagUnit.CalendarDays)]
    [InlineData(1e12, GanttLagUnit.WorkingHours)]
    [InlineData(-1e12, GanttLagUnit.WorkingMinutes)]
    [InlineData(2912387, GanttLagUnit.CalendarDays)]
    public async Task MoveByRefusesAmountsThatLeaveTheDates(double value, GanttLagUnit unit)
    {
        var gantt = Create([]);
        gantt.Add(new GanttTask { Id = "a", Name = "a", Start = new DateTime(2026, 2, 26), Finish = new DateTime(2026, 2, 26, 17, 0, 0) });
        gantt.ClearHistory();
        var view = RenderView(gantt);

        await Select(view, "a");
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(value, unit)));

        Assert.Single(Reasons());
        Assert.False(gantt.CanUndo);
    }

    [Theory]
    [InlineData(GanttViewMode.Tasks)]
    [InlineData(GanttViewMode.Resources)]
    public async Task TheToggleOfARowTellsWhetherAllRowsCanBeExpanded(GanttViewMode mode)
    {
        var gantt = Sample();
        gantt.Add(new GanttResource { Id = "team", Name = "Team" });
        gantt.Add(new GanttResource { Id = "kim", Name = "Kim", ParentId = "team" });
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ViewMode, mode));
        var enabled = new List<bool>();

        for (var i = 0; i < 2; i++)
        {
            await view.InvokeAsync(() => mode == GanttViewMode.Tasks ? view.Instance.OnToggleAsync("g") : view.Instance.OnToggleResourceAsync("team"));
            enabled.Add(view.Instance.Commands[GanttCommands.ExpandAll].IsEnabled);
        }

        Assert.Equal([true, false], enabled);
    }

    [Fact]
    public async Task ACopiedRowHasTheTextOfEachShownColumn()
    {
        var gantt = Sample();
        gantt.Replace(gantt.Find("c")! with { Mode = GanttTaskMode.Manual });
        var controller = module.SetupModule("attach", static _ => true);
        GanttColumn[] columns = [.. GanttColumn.Defaults.Where(static x => x.Kind is GanttColumnKind.Name or GanttColumnKind.Slack or GanttColumnKind.Mode).Select(static x => x with { Visible = true })];
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Columns, columns));

        foreach (var (id, row) in new[] { ("a", 1), ("c", 4) })
        {
            await Select(view, id);
            await Execute(view, GanttCommands.Copy);
            var copied = (string)controller.Invocations["writeClipboard"][^1].Arguments[0]!;
            Assert.Equal(view.Instance.CopyCells(row, row, columns[0].Id, columns[^1].Id), copied);
            Assert.DoesNotContain(copied.TrimEnd().Split('\t'), String.IsNullOrEmpty);
        }
    }

    [Fact]
    public async Task CopyAndPasteAddsTheTreeWithNewIds()
    {
        var gantt = Sample();
        GanttPastingEventArgs? pasting = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Pasting, e => pasting = e));

        await Select(view, "g");
        Assert.False(view.Instance.Commands[GanttCommands.Paste].IsEnabled);
        await Execute(view, GanttCommands.Copy);
        await Select(view, "c");
        await Execute(view, GanttCommands.Paste);

        var top = gantt.Snapshot.TopLevel;
        Assert.Equal(3, top.Length);
        var copy = top[1];
        Assert.NotEqual("g", copy.Id);
        Assert.Equal(["a", "b", "m"], gantt.Snapshot.GetChildren(copy.Id).Select(static x => x.Name));
        var copied = gantt.Snapshot.GetChildren(copy.Id);
        Assert.NotNull(gantt.Snapshot.FindDependency(copied[0].Id, copied[1].Id));
        Assert.Equal(4, pasting!.Tasks.Count);
        Assert.Equal(4, view.Instance.Selection.TaskIds.Count);
    }

    [Fact]
    public async Task GroupsOpenAndCloseFromTheCommands()
    {
        var gantt = Sample();
        IReadOnlyCollection<string>? collapsed = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedIdsChanged, ids => collapsed = ids));

        await Select(view, "g", "a");
        await Execute(view, GanttCommands.Collapse);
        Assert.Equal(["g"], collapsed!);
        Assert.Equal(["g"], view.Instance.Selection.TaskIds);
        await Execute(view, GanttCommands.ExpandAll);
        Assert.Empty(collapsed!);
        await Execute(view, GanttCommands.ExpandToLevel, "1");
        Assert.Equal(["g"], collapsed!);
    }

    [Fact]
    public async Task TaskInformationNeedsTheAppToRunIt()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        string? opened = null;

        await Select(view, "a");
        Assert.False(view.Instance.Commands[GanttCommands.TaskInformation].IsEnabled);
        await view.InvokeAsync(() => view.Instance.Commands.SetExecute(GanttCommands.TaskInformation, context =>
        {
            opened = context.Selection.TaskIds[0];
            return System.Threading.Tasks.Task.CompletedTask;
        }));
        await view.InvokeAsync(() => view.Instance.Commands.SetCanExecute(GanttCommands.TaskInformation, static _ => true));
        await Execute(view, GanttCommands.TaskInformation);

        Assert.Equal("a", opened);
    }

    [Fact]
    public async Task MenusListTheCommandsAndTheColumns()
    {
        var gantt = new Gantt { Options = new MusselGanttOptions() };
        gantt.Options.Menu.Hidden.Add(GanttCommands.Cut);
        gantt.Options.Menu.Items.Add(new GanttMenuItem { Name = "Note", Text = "Add note" });
        gantt.Add(Task("a", Nov(2), Nov(3)));
        string? clicked = null;
        IReadOnlyList<GanttColumn>? changed = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.MenuItemClicked, e => clicked = e.Name)
            .Add(static p => p.ColumnsChanged, columns => changed = columns));
        var selection = new GanttSelection { TaskIds = ["a"], ActiveTaskId = "a", ActiveColumnId = "Start" };

        var cell = await view.InvokeAsync(() => view.Instance.MenuAsync("cell", "Start", selection));
        var column = await view.InvokeAsync(() => view.Instance.MenuAsync("column", "Number", null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.HideColumn, "Start", null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync("Note", null, null));

        string[] names = [.. cell.Where(static x => x.Name.Length > 0).Select(static x => x.Name)];
        Assert.DoesNotContain(GanttCommands.Cut, names);
        Assert.Equal("Note", names[^1]);
        Assert.Contains(cell, static x => (x.Name == GanttCommands.ShowColumn) && (x.Label == "Show Notes") && (x.Argument == "Notes"));
        Assert.Contains(cell, static x => (x.Name == GanttCommands.HideColumn) && x.Enabled && (x.Argument == "Start"));
        Assert.Equal("Alt+Shift+→", cell.Single(static x => x.Name == GanttCommands.Indent).Key);
        Assert.False(column.Single(static x => x.Name == GanttCommands.HideColumn).Enabled);
        Assert.DoesNotContain(column, static x => x.Name == GanttCommands.Copy);
        Assert.False(changed!.Single(static x => x.Kind == GanttColumnKind.Start).Visible);
        Assert.Equal("Note", clicked);
    }

    [Fact]
    public async Task HiddenAndDeletedTasksLeaveTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Select(view, "a", "c");
        Assert.Equal(["c"], view.Instance.Selection.TaskIds);
        await view.InvokeAsync(() => gantt.Delete(["c"]));
        await view.WaitForAssertionAsync(() => Assert.Empty(view.Instance.Selection.TaskIds));
    }

    [Fact]
    public async Task SelectionChangesAreReportedOnceAfterAShortWait()
    {
        var gantt = Sample();
        var reported = new List<GanttSelection>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.SelectionChanged, reported.Add));

        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["a"] }));
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["b"] }));

        for (var i = 0; (i < 100) && (reported.Count == 0); i++)
        {
            await System.Threading.Tasks.Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        await System.Threading.Tasks.Task.Delay(100, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(reported);
        Assert.Equal(["b"], reported[0].TaskIds);
    }

    [Fact]
    public async Task ReadOnlyKeepsOnlyTheCommandsThatDoNotEdit()
    {
        var gantt = Sample();
        gantt.SetProgress("a", 50);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ReadOnly, true));

        await Select(view, "g");
        var commands = view.Instance.Commands;
        Assert.False(commands[GanttCommands.Undo].IsEnabled);
        Assert.False(commands[GanttCommands.Delete].IsEnabled);
        Assert.False(commands[GanttCommands.MoveLater].IsEnabled);
        Assert.True(commands[GanttCommands.Copy].IsEnabled);
        Assert.True(commands[GanttCommands.Collapse].IsEnabled);
        Assert.True(commands[GanttCommands.SelectAll].IsEnabled);
    }

    [Fact]
    public async Task ChangingReadOnlyRefreshesTheCommandsWithoutAnotherSelection()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Sample());
        await Select(view, "c");
        var command = view.Instance.Commands[GanttCommands.Delete];
        var changes = 0;
        view.Instance.Commands.Changed += (_, _) => changes++;

        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, true));
        Assert.False(command.IsEnabled);
        Assert.False(SentDelete());

        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, false));
        Assert.True(command.IsEnabled);
        Assert.True(SentDelete());

        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, false));
        Assert.Equal(2, changes);
        Assert.Empty(controller.Invocations["setCommands"]);
        Assert.DoesNotContain(controller.Invocations["changeCommands"], static x => ((JsonElement)x.Arguments[0]!).EnumerateArray().Any(static y => y.GetProperty("name").GetString() == GanttCommands.ResourceView));

        bool SentDelete() =>
            ((JsonElement)controller.Invocations["changeCommands"][^1].Arguments[0]!).EnumerateArray().Single(static x => x.GetProperty("name").GetString() == GanttCommands.Delete).GetProperty("enabled").GetBoolean();
    }

    [Fact]
    public async Task RowsTakenOutOfAShiftRangeStayOutOfTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        using var json = JsonDocument.Parse("""{"tasks":[],"links":[],"from":1,"to":4,"excluded":["b"],"rows":true}""");

        var selection = view.Instance.SelectionOf(json.RootElement)!;
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Delete, selection, null));

        Assert.Equal(["a", "m", "c"], selection.TaskIds);
        Assert.Equal(["g", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public async Task CommandsOnRowsChosenBeforeTheRowsChangedAreRefusedAndChangeNoOtherTask()
    {
        var gantt = Sample();
        var rejected = new List<GanttCommitRejectedEventArgs>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, rejected.Add));
        var bridge = new GanttScriptBridge(view.Instance);
        using var stale = JsonDocument.Parse($$"""{"tasks":[],"links":[],"from":1,"to":2,"rows":true,"stamp":{{Stamp(view)}},"excluded":[]}""");
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var selection = view.Instance.SelectionOf(stale.RootElement)!;
        await view.InvokeAsync(() => bridge.ExecuteCommandAsync(GanttCommands.Delete, null, stale.RootElement));
        await view.InvokeAsync(() => bridge.MenuItemAsync(GanttCommands.Delete, null, stale.RootElement));

        Assert.Empty(selection.TaskIds);
        Assert.Equal(["g", "a", "b", "m", "c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([(GanttOperation.Command, GanttReasonKind.Changed), (GanttOperation.Command, GanttReasonKind.Changed)], rejected.Select(static x => (x.Operation, x.Reason.Kind)));
        Assert.Equal("The schedule has changed. Try again.", rejected[0].Reason.Message);
        using var current = JsonDocument.Parse($$"""{"tasks":[],"links":[],"from":1,"to":2,"rows":true,"stamp":{{Stamp(view)}},"excluded":[]}""");
        await view.InvokeAsync(() => bridge.ExecuteCommandAsync(GanttCommands.Delete, null, current.RootElement));
        Assert.Equal(["g", "a", "b", "m"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public async Task InsertingWithoutASelectionFollowsTheLastShownRow()
    {
        var gantt = CollapsedLastGroup();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Execute(view, GanttCommands.InsertTask);

        var task = gantt.Snapshot.Tasks[^1];
        Assert.Equal((string.Empty, Nov(4)), (task.Name, DaysOf(gantt, task).Start));
        Assert.Null(task.ParentId);
    }

    [Fact]
    public async Task PastingWithoutASelectionFollowsTheLastShownRow()
    {
        var gantt = CollapsedLastGroup();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Select(view, "x");
        await Execute(view, GanttCommands.Copy);
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Paste, GanttSelection.Empty, null));

        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.Null(gantt.Snapshot.Tasks[^1].ParentId);
    }

    private static Gantt Rows() => Create(
        [
            Task("a", Nov(2), Nov(2)),
            Task("b", Nov(2), Nov(2)),
            Task("c", Nov(2), Nov(2)),
            Task("g", Nov(2), Nov(2)),
            Task("x", Nov(2), Nov(2), "g"),
            Task("y", Nov(2), Nov(2), "g"),
            Task("h", Nov(2), Nov(2)),
            Task("z", Nov(2), Nov(2), "h")
        ]);

    private static string RowsOf(Gantt gantt) =>
        String.Join('|', gantt.Snapshot.Tasks.Select(static x => x.ParentId is null ? x.Id : $"{x.Id}>{x.ParentId}"));

    [Fact]
    public async Task MovingByNothingLeavesATaskOnANonWorkingDay()
    {
        var gantt = Create([Task("a", Nov(7), Nov(7))]);
        var view = RenderView(gantt);

        await Select(view, "a");
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.MoveBy, new GanttLag(0)));

        Assert.False(gantt.CanUndo);
        Assert.Equal(S(Nov(7)), gantt.Find("a")!.Start);
    }

    [Theory]
    [InlineData(false, 0, "g")]
    [InlineData(true, 0, "g")]
    [InlineData(true, 3, "b")]
    [InlineData(false, 4, "c")]
    [InlineData(false, 5, null)]
    public async Task TheFirstBarIsTheOneOfTheTopRowInViewAndOnlyTheTimelineMoves(bool total, int first, string? id)
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.Setup<int[]>("visibleUnits").SetResult([first, first + 3]);
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ShowTotalRow, total));

        await Execute(view, GanttCommands.ScrollToFirstBar);

        Assert.Equal(id is null ? [] : [[(double)DatesOf(gantt, id).Start.DayNumber, -1, false, PlaceStamp(view)]], controller.Invocations["reveal"].Select(static x => x.Arguments));
        Assert.Empty(view.Instance.Commands[GanttCommands.ScrollToFirstBar].Keys);
        Assert.False(RenderView(new Gantt()).Instance.Commands[GanttCommands.ScrollToFirstBar].IsEnabled);
        Assert.False(RenderView(gantt, static parameters => parameters.Add(static p => p.Layout, GanttLayout.Table)).Instance.Commands[GanttCommands.ScrollToFirstBar].IsEnabled);
    }

    [Theory]
    [InlineData(GanttPrecision.Day)]
    [InlineData(GanttPrecision.Hour)]
    public async Task AJumpAskedTogetherWithAnotherPlanCarriesTheDayAndTheRowOfThePlanToBeDrawn(GanttPrecision precision)
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(p => p.Precision, precision));
        var other = Sample();
        other.Add(new GanttTask { Id = "late", Name = "late", Start = At(Nov(2).AddDays(700), 10), Finish = At(Nov(3).AddDays(700), 15) });
        other.Add(new GanttTask { Id = "early", Name = "early", Start = At(Nov(2).AddDays(-900), 10), Finish = At(Nov(3).AddDays(-900), 15) });
        var before = PlaceStamp(view);

        async Task Load()
        {
            gantt.LoadJson(other.ToJson());
            await view.Instance.Commands.ExecuteAsync(GanttCommands.ScrollToStart).ConfigureAwait(true);
            await view.Instance.Commands.ExecuteAsync(GanttCommands.ScrollToEnd).ConfigureAwait(true);
            await view.Instance.SelectAsync(["early"]).ConfigureAwait(true);
            await view.Instance.Commands.ExecuteAsync(GanttCommands.ScrollToTask).ConfigureAwait(true);
        }

        var button = Render(builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, Load));
            builder.CloseElement();
        });
        await button.Find("button").ClickAsync();

        var calls = controller.Invocations["reveal"].Select(static x => x.Arguments).ToList();
        var hourly = precision == GanttPrecision.Hour;
        var start = Nov(2).AddDays(-900).DayNumber + (hourly ? 10 / 24d : 0);
        var finish = Nov(3).AddDays(700).DayNumber + (hourly ? 15 / 24d : 1);
        var row = view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id")).ToList().IndexOf("early");
        Assert.Equal([start, finish, start], calls.Select(static x => (double)x[0]!));
        Assert.Equal([-1, -1, row], calls.Select(static x => (int)x[1]!));
        Assert.Equal([false, true, false], calls.Select(static x => (bool)x[2]!));
        Assert.Equal([before + 1, before + 1, before + 1], calls.Select(static x => (int)x[3]!));
        Assert.Equal(before + 1, PlaceStamp(view));
    }

    [Fact]
    public async Task AJumpWhileTheAppStillTakesTheCollapsedGroupsCarriesTheRowToBeDrawn()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var taken = new TaskCompletionSource();
        var view = RenderView(Sample(), parameters => parameters.Add(static p => p.CollapsedIdsChanged, _ => taken.Task));
        await Select(view, "c");
        var collapsing = System.Threading.Tasks.Task.CompletedTask;

        async Task Collapse()
        {
            collapsing = view.Instance.Commands.ExecuteAsync(GanttCommands.CollapseAll);
            await view.Instance.Commands.ExecuteAsync(GanttCommands.ScrollToTask).ConfigureAwait(true);
        }

        var button = Render(builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, Collapse));
            builder.CloseElement();
        });
        await button.Find("button").ClickAsync();

        var call = controller.Invocations["reveal"].Single().Arguments;
        Assert.Equal([1, PlaceStamp(view)], [(int)call[1]!, (int)call[3]!]);
        taken.SetResult();
        await collapsing.ConfigureAwait(true);
    }

    [Theory]
    [InlineData(GanttPrecision.Day, false)]
    [InlineData(GanttPrecision.Day, true)]
    [InlineData(GanttPrecision.Hour, false)]
    public async Task FittingAskedTogetherWithAChangeCarriesTheDaysOfWhatIsToBeDrawn(GanttPrecision precision, bool hides)
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var other = Create([Task("x", Nov(20), Nov(25)) with { Start = At(Nov(20), 10), Finish = At(Nov(25), 15) }]);
        var host = Render<ChangingHost>(parameters => parameters.Add(static p => p.Gantt, gantt).Add(p => p.Act, async x =>
        {
            (x.Precision, x.Hides) = (precision, hides);
            gantt.LoadJson(other.ToJson());
            await x.View.Commands.ExecuteAsync(GanttCommands.ZoomToFit).ConfigureAwait(true);
        }));
        var view = host.FindComponent<MusselGanttView>();

        await host.Find("button").ClickAsync();

        var call = Assert.Single(controller.Invocations["zoomToFit"]).Arguments;
        var hourly = precision == GanttPrecision.Hour;
        Assert.Equal([Nov(20).DayNumber + (hourly ? 10 / 24d : 0), Nov(25).DayNumber + (hourly ? 15 / 24d : 1)], call.Take(2).Select(static x => (double)x!));
        Assert.Equal(PlaceStamp(view), (int)call[2]!);
        Assert.Equal(hides ? "true" : null, view.Find(".mussel-gantt").GetAttribute("data-hides-off-days"));
    }

    [Theory]
    [InlineData(GanttCommands.ZoomIn, "zoomCommand")]
    [InlineData(GanttCommands.ZoomOut, "zoomCommand")]
    [InlineData(GanttCommands.ResetZoom, "zoomCommand")]
    [InlineData(GanttCommands.ZoomToFit, "zoomToFit")]
    [InlineData(GanttCommands.ScrollToTask, "reveal")]
    [InlineData(GanttCommands.ScrollToToday, "reveal")]
    [InlineData(GanttCommands.ScrollToStart, "reveal")]
    [InlineData(GanttCommands.ScrollToEnd, "reveal")]
    [InlineData(GanttCommands.ScrollToFirstBar, "reveal")]
    public async Task ACommandOnThePlaceIsSentAfterThePrecisionAskedTogether(string name, string method)
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.Setup<int[]>("visibleUnits").SetResult([0, 9]);
        var host = Render<ChangingHost>(parameters => parameters.Add(static p => p.Gantt, Sample()).Add(p => p.Act, async x =>
        {
            (x.Precision, x.DayWidth) = (GanttPrecision.Hour, 720);
            await x.View.Commands.ExecuteAsync(name).ConfigureAwait(true);
        }));
        await Select(host.FindComponent<MusselGanttView>(), "c");
        var before = controller.Invocations.Count;

        await host.Find("button").ClickAsync();

        string[] shown = ["setState", method];
        Assert.Equal(shown, controller.Invocations.Skip(before).Select(static x => x.Identifier).Where(shown.Contains));
        Assert.True(((JsonElement)controller.Invocations["setState"][^1].Arguments[0]!).GetProperty("hourly").GetBoolean());
    }

    [Fact]
    public async Task CommandsOnThePlaceCalledWithoutWaitingAreSentInTheirOrder()
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.SetupVoid("setState", static _ => true);
        var told = new TaskCompletionSource();
        var view = Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.DayWidthChanged, _ => told.Task));
        view.Render(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 5000));
        Assert.Empty(controller.Invocations["setState"]);

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.Commands.ExecuteAsync(GanttCommands.ZoomToFit);
            _ = view.Instance.Commands.ExecuteAsync(GanttCommands.ScrollToStart);
        });
        await view.InvokeAsync(static () => { });

        Assert.Equal(["setState", "zoomToFit", "reveal"], controller.Invocations.Select(static x => x.Identifier).Where(static x => x is "setState" or "zoomToFit" or "reveal"));
    }

    [Fact]
    public async Task ACommandOnThePlaceBeforeTheScriptIsAttachedLosesNoChange()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance, Hold = "attach" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var view = RenderView(Sample());
        await view.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await view.WaitForAssertionAsync(() => Assert.Contains("attach", runtime.Module.Calls));

        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, true));
        await view.InvokeAsync(() => view.Instance.Commands.ExecuteAsync(GanttCommands.ZoomIn));
        Assert.Empty(instance.Calls);
        await view.InvokeAsync(runtime.Module.Resume.SetResult);

        await view.WaitForAssertionAsync(() => Assert.Contains("setState", instance.Calls));
    }

    [Fact]
    public async Task ACommandOnThePlaceLooksAtTheLayoutAskedTogether()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var host = Render<ChangingHost>(static parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.Act, static async x =>
        {
            x.Layout = x.Layout == GanttLayout.Table ? GanttLayout.Both : GanttLayout.Table;
            await x.View.Commands.ExecuteAsync(GanttCommands.ZoomIn).ConfigureAwait(true);
            await x.View.Commands.ExecuteAsync(GanttCommands.ZoomToFit).ConfigureAwait(true);
        }));

        await host.Find("button").ClickAsync();
        Assert.Empty(controller.Invocations["zoomCommand"]);
        Assert.Empty(controller.Invocations["zoomToFit"]);

        await host.Find("button").ClickAsync();
        Assert.Single(controller.Invocations["zoomCommand"]);
        Assert.Single(controller.Invocations["zoomToFit"]);
    }

    [Fact]
    public async Task OnlyACommandOnThePlaceCalledByTheAppWaitsForTheRendering()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Sample());

        await view.InvokeAsync(() =>
        {
            var commands = view.Instance.Commands;
            Assert.True(view.Instance.ExecuteFromScriptAsync(GanttCommands.ZoomIn, null, null).IsCompleted);
            Assert.Single(controller.Invocations["zoomCommand"]);
            Assert.True(view.Instance.ExecuteFromScriptAsync(GanttCommands.ZoomToFit, null, null).IsCompleted);
            Assert.Single(controller.Invocations["zoomToFit"]);
            Assert.True(commands.ExecuteAsync(GanttCommands.SelectAll).IsCompleted);
            Assert.NotEmpty(view.Instance.Selection.TaskIds);
            Assert.False(commands.ExecuteAsync(GanttCommands.ZoomIn).IsCompleted);
            Assert.Single(controller.Invocations["zoomCommand"]);
        });
        await view.InvokeAsync(static () => { });

        Assert.Equal(2, controller.Invocations["zoomCommand"].Count);
        Assert.Empty(controller.Invocations["setState"]);
    }

    [Fact]
    public void ThePlaceStampChangesOnlyWithTheAxisAndTheRows()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var stamp = PlaceStamp(view);

        view.InvokeAsync(() => gantt.Replace(gantt.Find("c")! with { Name = "renamed" }));
        Assert.Equal(stamp, PlaceStamp(view));

        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 30));
        Assert.Equal(stamp + 1, PlaceStamp(view));

        view.Render(static parameters => parameters.Add(static p => p.HideNonWorkingDays, true));
        Assert.Equal(stamp + 2, PlaceStamp(view));

        view.Render(static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));
        Assert.Equal(stamp + 3, PlaceStamp(view));

        view.InvokeAsync(() => gantt.SetCalendar(gantt.Snapshot.Calendar with { WeekDays = [new() { Day = DayOfWeek.Sunday }] }));
        Assert.Equal(stamp + 4, PlaceStamp(view));
    }

    private static int PlaceStamp(IRenderedComponent<MusselGanttView> view) =>
        Int32.Parse(view.Find(".mussel-gantt").GetAttribute("data-place")!, CultureInfo.InvariantCulture);

    private IEnumerable<string> Reasons() =>
        module.Invocations["showReason"].Select(static x => (string)x.Arguments[0]!);

    private static Gantt CollapsedLastGroup() =>
        Create([Task("x", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("a", Nov(4), Nov(5), "g"), Task("b", Nov(9), Nov(10), "g")]);

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids));

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name, string? argument = null) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, argument));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });

    public sealed class ChangingHost : ComponentBase
    {
        [Parameter]
        public Gantt Gantt { get; set; } = default!;

        [Parameter]
        public Func<ChangingHost, Task> Act { get; set; } = default!;

        public MusselGanttView View { get; private set; } = default!;

        public GanttPrecision Precision { get; set; }

        public GanttLayout Layout { get; set; }

        public double DayWidth { get; set; } = 24;

        public bool Hides { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, () => Act(this)));
            builder.CloseElement();
            builder.OpenComponent<MusselGanttView>(2);
            builder.AddComponentParameter(3, nameof(MusselGanttView.Gantt), Gantt);
            builder.AddComponentParameter(4, nameof(MusselGanttView.Culture), English);
            builder.AddComponentParameter(5, nameof(MusselGanttView.Precision), Precision);
            builder.AddComponentParameter(6, nameof(MusselGanttView.Layout), Layout);
            builder.AddComponentParameter(7, nameof(MusselGanttView.DayWidth), DayWidth);
            builder.AddComponentParameter(8, nameof(MusselGanttView.HideNonWorkingDays), Hides);
            builder.AddComponentReferenceCapture(9, x => View = (MusselGanttView)x);
            builder.CloseComponent();
        }
    }
}
