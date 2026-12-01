namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class TaskPathTests
{
    [Fact]
    public void ThePathHoldsEveryLinkedTaskAndMarksTheOnesWithoutSlack()
    {
        var gantt = Chain();

        var path = gantt.Snapshot.GetTaskPath("build");

        Assert.Equal(["needs", "survey", "design"], Ids(path.Predecessors));
        Assert.Equal(["needs", "design"], Ids(path.DrivingPredecessors));
        Assert.Equal(["test", "launch"], Ids(path.Successors));
        Assert.Equal(["test"], Ids(path.DrivenSuccessors));
        Assert.Equal(["needs>design", "survey>design", "design>build", "build>test", "test>launch"], Keys(path.Dependencies));
        Assert.Equal(["needs>design", "design>build", "build>test"], Keys(path.DrivingDependencies));
    }

    [Fact]
    public void StartedAndManualTasksStopTheDrivingChain()
    {
        var started = Chain();
        started.Replace(started.Find("design")! with { Progress = 50 });
        var manual = Chain();
        manual.Replace(manual.Find("build")! with { Mode = GanttTaskMode.Manual });

        Assert.Equal(["design"], Ids(started.Snapshot.GetTaskPath("build").DrivingPredecessors));
        var path = manual.Snapshot.GetTaskPath("build");
        Assert.Empty(path.DrivingPredecessors);
        Assert.Equal(["test"], Ids(path.DrivenSuccessors));
    }

    [Fact]
    public void GroupLinksCountForTheTasksInside()
    {
        var gantt = Create(
            Task("needs", Nov(2), Nov(4)),
            Task("other", Nov(4), Nov(6)),
            Task("g", Nov(9), Nov(9)),
            Task("build", Nov(9), Nov(11), "g"),
            Task("test", Nov(12), Nov(13), "g"),
            Milestone("launch", Nov(18)));
        gantt.Connect(Link("needs", "build"));
        gantt.Connect(Link("other", "g"));
        gantt.Connect(Link("build", "test"));
        gantt.Connect(Link("test", "launch"));

        var inside = gantt.Snapshot.GetTaskPath("test");
        Assert.Equal(["needs", "other", "build"], Ids(inside.Predecessors));
        Assert.Equal(["other", "build"], Ids(inside.DrivingPredecessors));
        Assert.Contains(inside.Dependencies, static x => x.Key == new GanttDependencyKey("other", "g"));

        var group = gantt.Snapshot.GetTaskPath("g");
        Assert.Equal(["needs", "other"], Ids(group.Predecessors));
        Assert.Equal(["other"], Ids(group.DrivingPredecessors));
        Assert.Equal(["launch"], Ids(group.Successors));
        Assert.DoesNotContain(group.Dependencies, static x => x.Key == new GanttDependencyKey("build", "test"));
    }

    [Fact]
    public void UnknownTasksHaveNoPath()
    {
        var path = Chain().Snapshot.GetTaskPath("missing");

        Assert.Empty(path.Predecessors);
        Assert.Empty(path.Dependencies);
    }

    private static Gantt Chain()
    {
        var gantt = Create(
            Task("needs", Nov(2), Nov(4)),
            Task("survey", Nov(2), Nov(3)),
            Task("design", Nov(5), Nov(6)),
            Task("build", Nov(9), Nov(11)),
            Task("test", Nov(12), Nov(13)),
            Milestone("launch", Nov(18)),
            Task("other", Nov(4), Nov(6)));
        gantt.Connect(Link("needs", "design"));
        gantt.Connect(Link("survey", "design"));
        gantt.Connect(Link("design", "build"));
        gantt.Connect(Link("build", "test"));
        gantt.Connect(Link("test", "launch"));
        gantt.ClearHistory();
        return gantt;
    }

    private static string[] Ids(IEnumerable<GanttTask> tasks) => [.. tasks.Select(static x => x.Id)];

    private static string[] Keys(IEnumerable<GanttDependency> dependencies) => [.. dependencies.Select(static x => $"{x.PredecessorId}>{x.SuccessorId}")];
}
