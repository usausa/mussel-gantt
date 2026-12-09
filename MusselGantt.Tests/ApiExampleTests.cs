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
        var gantt = new Gantt();
        gantt.Add(new GanttTask { Id = "design", Name = "Design", Start = new DateTime(2026, 11, 2, 8, 0, 0), Finish = new DateTime(2026, 11, 6, 17, 0, 0) });
        gantt.Add(new GanttTask { Id = "build", Name = "Build", Start = new DateTime(2026, 11, 2, 8, 0, 0), Finish = new DateTime(2026, 11, 4, 17, 0, 0) });
        gantt.Connect(new GanttDependency { PredecessorId = "design", SuccessorId = "build" });
        gantt.ClearHistory();
        var changed = new List<string>();
        var view = Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, gantt)
            .Add(p => p.TaskChanged, e => changed.Add(String.Join(", ", e.TaskIds))));
        var pushed = (gantt.Find("build")!.Start, gantt.Find("build")!.Finish);

        var result = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Finish, "design", new DateOnly(2026, 11, 9).DayNumber, false, gantt.Snapshot.Version, 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((new DateTime(2026, 11, 9, 8, 0, 0), new DateTime(2026, 11, 11, 17, 0, 0)), pushed);
        Assert.Equal((new DateTime(2026, 11, 10, 8, 0, 0), new DateTime(2026, 11, 12, 17, 0, 0)), (gantt.Find("build")!.Start, gantt.Find("build")!.Finish));
        Assert.Equal(["design"], changed);
        Assert.Empty(gantt.Snapshot.Violations);
        var copy = new Gantt();
        copy.LoadJson(gantt.ToJson());
        Assert.Equal(gantt.Find("build"), copy.Find("build"));
        Assert.Single(copy.Snapshot.Dependencies);
    }
}
