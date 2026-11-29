namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class ConnectRuleTests
{
    private static GanttReasonKind? Check(Gantt gantt, GanttDependency candidate, GanttDependencyKey? replacing = null) =>
        DependencyRules.Check(gantt.Snapshot, candidate, replacing, static id => id)?.Kind;

    [Fact]
    public void AllowedDependenciesHaveNoReason()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)));

        Assert.Null(Check(gantt, Link("a", "b")));
    }

    [Fact]
    public void FamilyPairsAreRefused()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"));

        Assert.Equal(GanttReasonKind.SelfOrFamily, Check(gantt, Link("a", "a")));
        Assert.Equal(GanttReasonKind.SelfOrFamily, Check(gantt, Link("g", "a")));
        Assert.Equal(GanttReasonKind.SelfOrFamily, Check(gantt, Link("a", "g")));
    }

    [Fact]
    public void PairsWithADependencyAreRefusedInEitherDirection()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)));
        gantt.Connect(Link("a", "b"));

        Assert.Equal(GanttReasonKind.Duplicate, Check(gantt, Link("a", "b", GanttDependencyType.StartToStart)));
        Assert.Equal(GanttReasonKind.Duplicate, Check(gantt, Link("b", "a")));
        Assert.Null(Check(gantt, Link("a", "b", GanttDependencyType.StartToStart), new GanttDependencyKey("a", "b")));
    }

    [Fact]
    public void GroupsFollowOnlyStartBoundDependencies()
    {
        var gantt = Create(Task("p", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("a", Nov(4), Nov(5), "g"));

        Assert.Equal(GanttReasonKind.GroupSuccessor, Check(gantt, Link("p", "g", GanttDependencyType.FinishToFinish)));
        Assert.Null(Check(gantt, Link("p", "g", GanttDependencyType.StartToStart)));
    }

    [Fact]
    public void CyclesAreRefusedThroughGroups()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("x", Nov(2), Nov(3), "g"), Task("y", Nov(4), Nov(5)), Task("z", Nov(6), Nov(6)));
        gantt.Connect(Link("x", "y"));
        gantt.Connect(Link("y", "z"));

        Assert.Equal(GanttReasonKind.Cycle, Check(gantt, Link("z", "g")));
        Assert.Equal(GanttReasonKind.Cycle, Check(gantt, Link("z", "x")));
        Assert.Null(Check(gantt, Link("z", "g"), new GanttDependencyKey("y", "z")));
    }

    [Fact]
    public void UnconnectableTargetsFromAPredecessor()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(6), Nov(6)), Task("d", Nov(6), Nov(6)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        var fromC = DependencyRules.Unconnectable(gantt.Snapshot, "c", true, null);
        var fromA = DependencyRules.Unconnectable(gantt.Snapshot, "a", true, null);

        Assert.Equal(GanttReasonKind.SelfOrFamily, fromC["c"]);
        Assert.Equal(GanttReasonKind.Duplicate, fromC["b"]);
        Assert.Equal(GanttReasonKind.Cycle, fromC["a"]);
        Assert.False(fromC.ContainsKey("d"));
        Assert.Equal(["a", "b"], fromA.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void UnconnectableTargetsForANewPredecessor()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(6), Nov(6)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        var toA = DependencyRules.Unconnectable(gantt.Snapshot, "a", false, null);

        Assert.Equal(GanttReasonKind.Duplicate, toA["b"]);
        Assert.Equal(GanttReasonKind.Cycle, toA["c"]);
    }

    [Fact]
    public void TheMovingDependencyIsNotCounted()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)));
        gantt.Connect(Link("a", "b"));

        var targets = DependencyRules.Unconnectable(gantt.Snapshot, "a", true, new GanttDependencyKey("a", "b"));

        Assert.False(targets.ContainsKey("b"));
    }
}
