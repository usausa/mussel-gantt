namespace MusselGantt;

public sealed class ApiExampleTests : BunitContext
{
    public ApiExampleTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task QuickStartWorks()
    {
        var start = new DateOnly(2026, 11, 2);
        var gantt = new Gantt();
        gantt.Add(new GanttTask { Id = "design", Name = "Design", Start = start, Finish = start.AddDays(4) });
        gantt.Add(new GanttTask { Id = "build", Name = "Build", Start = start, Finish = start.AddDays(2) });
        gantt.Connect(new GanttDependency { PredecessorId = "design", SuccessorId = "build" });
        gantt.ClearHistory();
        var changed = new List<string>();
        var view = Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, gantt)
            .Add(p => p.TaskChanged, e => changed.Add(String.Join(", ", e.TaskIds))));
        var pushed = (gantt.Find("build")!.Start, gantt.Find("build")!.Finish);

        var result = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Finish, "design", new DateOnly(2026, 11, 9).DayNumber, false, gantt.Snapshot.Version, 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((new DateOnly(2026, 11, 9), new DateOnly(2026, 11, 11)), pushed);
        Assert.Equal((new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 12)), (gantt.Find("build")!.Start, gantt.Find("build")!.Finish));
        Assert.Equal(["design"], changed);
        Assert.Empty(gantt.Snapshot.Violations);
        var copy = new Gantt();
        copy.LoadJson(gantt.ToJson());
        Assert.Equal(gantt.Find("build"), copy.Find("build"));
        Assert.Single(copy.Snapshot.Dependencies);
    }
}
