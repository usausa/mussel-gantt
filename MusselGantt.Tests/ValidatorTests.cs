namespace MusselGantt;

using Microsoft.AspNetCore.Components.Web;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ValidatorTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public ValidatorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheCorrectedAndPushedDatesAreCheckedOnceBeforeTheEvents()
    {
        var gantt = Sample();
        var start = gantt.Snapshot;
        var steps = new List<string>();
        var contexts = new List<GanttTaskValidationContext>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, context =>
            {
                steps.Add("correct");
                return context.After with { Start = S(Nov(9)), Finish = F(Nov(13)) };
            })
            .Add(static p => p.TaskValidator, context =>
            {
                steps.Add("validate");
                contexts.Add(context);
                return null;
            })
            .Add(static p => p.TaskChanging, _ => steps.Add("changing"))
            .Add(static p => p.TaskChanged, _ => steps.Add("changed")));

        var result = await Move(view, "a", Nov(4));

        var context = Assert.Single(contexts);
        Assert.True(result.Accepted);
        Assert.Equal(["correct", "validate", "changing", "changed"], steps);
        Assert.Equal((GanttOperation.Move, null), (context.Operation, context.Value));
        Assert.Equal(["a"], context.TaskIds);
        Assert.Same(start, context.Snapshot);
        Assert.Equal((start, GanttChangeOrigin.User), (context.Changes.Before, context.Changes.Origin));
        Assert.Equal(["a", "b", "g", "m"], context.Changes.UpdatedTasks.Order(StringComparer.Ordinal));
        Assert.Equal((S(Nov(9)), S(Nov(16))), (context.Changes.After.Find("a")!.Start, context.Changes.After.Find("b")!.Start));
    }

    [Theory]
    [InlineData("No work in the freeze", GanttReasonKind.App, "No work in the freeze")]
    [InlineData("", GanttReasonKind.Canceled, "The change was canceled.")]
    public async Task AReturnedTextRefusesTheChange(string returned, GanttReasonKind kind, string shown)
    {
        var gantt = Sample();
        var start = gantt.Snapshot;
        var changing = 0;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.ShowChangePreview, true)
            .Add(static p => p.TaskValidator, _ => returned)
            .Add(static p => p.TaskChanging, _ => changing++)
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Move(view, "a", Nov(4));

        Assert.Equal((false, shown), (result.Accepted, result.Reason));
        Assert.Equal((GanttOperation.Move, kind, shown), (rejected!.Operation, rejected.Reason.Kind, rejected.Reason.Message));
        Assert.Equal(0, changing);
        Assert.Same(start, gantt.Snapshot);
    }

    [Fact]
    public async Task EachOperationIsCheckedWithTheTasksItChanges()
    {
        var gantt = Sample();
        var calls = new List<(GanttOperation, string)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskValidator, context =>
        {
            calls.Add((context.Operation, String.Join(',', context.TaskIds)));
            return null;
        }));

        await Select(view, "g");
        await Execute(view, GanttCommands.MoveLater);
        await Select(view, "a");
        await Execute(view, GanttCommands.EndLater);
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "c", Nov(17).DayNumber, false, gantt.Snapshot.Version, 0, new GanttSelection { TaskIds = ["g", "a", "c"] }));
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Start, "c", Nov(18).DayNumber, false, gantt.Snapshot.Version, 0, null));
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Finish, "c", Nov(20).DayNumber, false, gantt.Snapshot.Version, 0, null));
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "c", 30, false, gantt.Snapshot.Version, 0, null));
        await Commit(view, "c", "Name", "Review");
        await view.InvokeAsync(() => view.Instance.FillCellsAsync(1, 2, "Progress", "Progress", "60", Stamp(view), 0, null));
        await view.InvokeAsync(() => view.Instance.FillAsync(1, 1, "Name", "Name", 2, false, Stamp(view), 0, null));

        Assert.Equal(
            [
                (GanttOperation.Move, "g"),
                (GanttOperation.Finish, "a"),
                (GanttOperation.Move, "g,c"),
                (GanttOperation.Start, "c"),
                (GanttOperation.Finish, "c"),
                (GanttOperation.Progress, "c"),
                (GanttOperation.Cell, "c"),
                (GanttOperation.Cell, "a,b"),
                (GanttOperation.Fill, "b")
            ],
            calls);
    }

    [Fact]
    public async Task NewTasksAreCheckedByTheirIds()
    {
        var gantt = Sample();
        var calls = new List<(GanttOperation, int, string?)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskValidator, context =>
        {
            Assert.Equal(context.Changes.AddedTasks, context.TaskIds);
            calls.Add((context.Operation, context.TaskIds.Count, context.Value));
            return null;
        }));

        await Run(view, x => x.CommitAddTaskAsync(new(Nov(16).DayNumber, Nov(18).DayNumber, false), 0, null));
        await Run(view, x => x.CommitDropAsync(new(new ScriptDropItem("w1", "Dropped", null, 2, null), Nov(12).DayNumber, false, 0, Stamp(view)), 0, null));
        await Commit(view, null, "Name", "Typed");
        await view.InvokeAsync(() => view.Instance.PasteCellsAsync(gantt.Snapshot.Tasks.Length, "Start", [["2026-11-16"], ["?"]], Stamp(view), 0, null));
        await Select(view, "c");
        await Execute(view, GanttCommands.InsertTask);
        await Select(view, "g");
        await Execute(view, GanttCommands.Copy);
        await Execute(view, GanttCommands.Paste);

        Assert.Equal(
            [
                (GanttOperation.AddTask, 1, null),
                (GanttOperation.Drop, 1, "w1"),
                (GanttOperation.Cell, 1, null),
                (GanttOperation.Cell, 2, null),
                (GanttOperation.Command, 1, null),
                (GanttOperation.Paste, 5, null)
            ],
            calls);
        Assert.Equal(16, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public async Task ARefusedInsertedTaskIsNotAdded()
    {
        var gantt = Sample();
        var version = gantt.Snapshot.Version;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskValidator, static _ => "Locked")
            .Add(static p => p.CommitRejected, e => rejected = e));

        await Select(view, "c");
        await Execute(view, GanttCommands.InsertTask);

        Assert.Equal((GanttOperation.Command, GanttReasonKind.App, "Locked"), (rejected!.Operation, rejected.Reason.Kind, rejected.Reason.Message));
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    [Fact]
    public async Task AScheduleThatChangesInTheBeforeEventIsCheckedAgain()
    {
        var gantt = Sample();
        var versions = new List<long>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskValidator, context =>
            {
                versions.Add(context.Snapshot.Version);
                return versions.Count == 1 ? null : "Locked";
            })
            .Add(static p => p.TaskChanging, _ => gantt.SetProgress("c", 10)));
        var version = gantt.Snapshot.Version;

        var result = await Move(view, "a", Nov(4));

        Assert.Equal((false, "Locked"), (result.Accepted, result.Reason));
        Assert.Equal([version, version + 1], versions);
        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "a"));
    }

    [Fact]
    public async Task WhatIsNotCorrectedOrDoesNotChangeIsNotChecked()
    {
        var gantt = Sample();
        var calls = 0;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskValidator, _ =>
        {
            calls++;
            return "Locked";
        }));

        Assert.True((await Move(view, "a", Nov(2))).Accepted);
        await Select(view, "c");
        await Execute(view, GanttCommands.Indent);
        Assert.Equal("g", gantt.Find("c")!.ParentId);
        await Execute(view, GanttCommands.SetManual);
        await Execute(view, GanttCommands.Reschedule);
        await Run(view, x => x.CommitConnectAsync("a", "c", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, 0, null));
        await view.InvokeAsync(() => view.Instance.ClearCellsAsync(2, 2, "Name", "Name", Stamp(view), 0, null));
        Assert.Equal((GanttTaskMode.Manual, true, string.Empty), (gantt.Find("c")!.Mode, gantt.Snapshot.FindDependency("a", "c") is not null, gantt.Find("b")!.Name));
        await Execute(view, GanttCommands.Undo);
        await Select(view, "c");
        await Execute(view, GanttCommands.Delete);
        gantt.SetStart("a", S(Nov(3)));

        Assert.Equal(0, calls);
        Assert.Null(gantt.Find("c"));
    }

    [Theory]
    [InlineData("commit")]
    [InlineData("bar")]
    [InlineData("new")]
    [InlineData("drop")]
    public async Task AnExceptionOfTheFunctionReachesTheErrorBoundary(string asked)
    {
        var gantt = Sample();
        var boundary = Render<ErrorBoundary>(parameters => parameters
            .AddChildContent<MusselGanttView>(child => child
                .Add(static p => p.Gantt, gantt)
                .Add(static p => p.TaskValidator, static _ => throw new GanttException("Broken rule")))
            .Add(static p => p.ErrorContent, static ex => ex.Message));
        var view = boundary.FindComponent<MusselGanttView>();
        var bridge = new GanttScriptBridge(view.Instance);
        var version = gantt.Snapshot.Version;

        await Assert.ThrowsAsync<GanttException>(() => boundary.InvokeAsync(() => asked switch
        {
            "bar" => bridge.DragTaskAsync("move", "a", Nov(4).DayNumber, false, version, -1, -1, 0, null),
            "new" => bridge.DragAddTaskAsync(Nov(4).DayNumber, Nov(5).DayNumber, false),
            "drop" => bridge.DragDropAsync(null, "Work", null, 2, null, Nov(4).DayNumber, false, 0, Stamp(view)),
            _ => bridge.CommitTaskAsync("move", "a", Nov(4).DayNumber, false, version, 0, null)
        }));

        Assert.Equal("Broken rule", boundary.Markup);
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    private static Task<ScriptCommitResult> Run(IRenderedComponent<MusselGanttView> view, Func<MusselGanttView, Task<ScriptCommitResult>> action) =>
        view.InvokeAsync(() => action(view.Instance));

    private static Task<ScriptCommitResult> Move(IRenderedComponent<MusselGanttView> view, string id, DateOnly day) =>
        Run(view, x => x.CommitTaskAsync(GanttOperation.Move, id, day.DayNumber, false, x.Gantt.Snapshot.Version, 0, null));

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string? id, string column, string text) =>
        Run(view, x => x.CommitCellAsync(id, column, text, x.Gantt.Snapshot.Version, 0, null));

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids).AsTask());

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>> configure) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure(parameters);
        });
}
