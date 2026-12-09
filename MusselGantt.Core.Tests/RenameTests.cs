namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class RenameTests
{
    [Fact]
    public void RenamingATaskFollowsItsChildrenAndDependencies()
    {
        var gantt = Create(Task("g", Nov(2), Nov(3)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(4)));
        gantt.Connect(Link("g", "b"));
        gantt.ClearHistory();

        gantt.RenameTask("g", "10");

        Assert.Null(gantt.Find("g"));
        Assert.Equal("10", gantt.Find("a")!.ParentId);
        Assert.NotNull(gantt.Snapshot.FindDependency("10", "b"));
        Assert.Null(gantt.Snapshot.FindDependency("g", "b"));
        Assert.Equal(["10", "a", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void RenamingRaisesOneChangeWithThePair()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var before = gantt.Snapshot;
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        gantt.RenameTask("a", "1");

        var change = Assert.Single(changes);
        Assert.Equal([new GanttIdChange("a", "1")], change.RenamedTasks);
        Assert.Empty(change.RenamedResources);
        Assert.Equal(GanttChangeOrigin.Api, change.Origin);
        Assert.Same(before, change.Before);
        Assert.Equal(before.Version + 1, change.After.Version);
        Assert.Empty(change.UpdatedTasks);
    }

    [Fact]
    public void RenamingIsNotAStepAndRewritesTheHistory()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));
        gantt.Connect(Link("a", "b"));
        gantt.SetProgress("a", 30);

        gantt.RenameTask("a", "7");
        Assert.True(gantt.CanUndo);
        var targets = gantt.UndoStep();

        Assert.Equal(["7"], targets!);
        Assert.Equal(0, gantt.Find("7")!.Progress);
        Assert.NotNull(gantt.Snapshot.FindDependency("7", "b"));
        gantt.Undo();
        Assert.Null(gantt.Snapshot.FindDependency("7", "b"));
        Assert.Null(gantt.Find("a"));
        Assert.False(gantt.CanUndo);
        gantt.Redo();
        gantt.Redo();
        Assert.NotNull(gantt.Snapshot.FindDependency("7", "b"));
        Assert.Equal(30, gantt.Find("7")!.Progress);
    }

    [Fact]
    public void RenamingKeepsTheSavedMark()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.MarkSaved();

        gantt.RenameTask("a", "1");

        Assert.False(gantt.IsModified);
    }

    [Fact]
    public void ARenameThatMeetsAnOldTaskClearsTheHistory()
    {
        var gantt = Create(Task("old", Nov(2), Nov(2)), Task("new", Nov(3), Nov(3)));
        gantt.Delete(["old"]);

        gantt.RenameTask("new", "old");

        Assert.False(gantt.CanUndo);
        Assert.NotNull(gantt.Find("old"));
    }

    [Fact]
    public void RenamingToTheSameIdDoesNothing()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var count = 0;
        gantt.Changed += (_, _) => count++;

        gantt.RenameTask("a", "a");

        Assert.Equal(0, count);
    }

    [Theory]
    [InlineData("x", "1")]
    [InlineData("a", "b")]
    [InlineData("a", "")]
    public void RenamingATaskChecksTheIds(string id, string newId)
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));

        Assert.Throws<GanttException>(() => gantt.RenameTask(id, newId));
        Assert.NotNull(gantt.Find("a"));
    }

    [Fact]
    public void RenamingInsideAnUpdateThrows()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));

        using (gantt.BeginUpdate())
        {
            Assert.Throws<InvalidOperationException>(() => gantt.RenameTask("a", "1"));
            Assert.Throws<InvalidOperationException>(() => gantt.RenameResource("r", "1"));
        }

        Assert.NotNull(gantt.Find("a"));
    }

    [Fact]
    public void RenamingAResourceFollowsTheAssignmentsAndTheHistory()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.Add(new GanttResource { Id = "r", Name = "R" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        gantt.RenameResource("r", "5");

        Assert.Equal(["5"], gantt.Find("a")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal("R", gantt.Snapshot.FindResource("5")!.Name);
        Assert.Equal([new GanttIdChange("r", "5")], Assert.Single(changes).RenamedResources);
        gantt.Undo();
        Assert.Empty(gantt.Find("a")!.Assignments);
        Assert.NotNull(gantt.Snapshot.FindResource("5"));
        gantt.Undo();
        Assert.Empty(gantt.Snapshot.Resources);
    }

    [Theory]
    [InlineData("x", "1")]
    [InlineData("r", "s")]
    [InlineData("r", "")]
    public void RenamingAResourceChecksTheIds(string id, string newId)
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.Add(new GanttResource { Id = "r" });
        gantt.Add(new GanttResource { Id = "s" });

        Assert.Throws<GanttException>(() => gantt.RenameResource(id, newId));
        Assert.NotNull(gantt.Snapshot.FindResource("r"));
    }
}
