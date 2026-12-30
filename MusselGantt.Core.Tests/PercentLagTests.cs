namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class PercentLagTests
{
    private static readonly int[] Seeds = [88, 219, 278, 412, 442, 539, 646, 1008, 1053, 1173, 2362, 2382, 3820, 3868, 4519, 4605];

    public static TheoryData<int, GanttSchedulingDirection, GanttDependencyType> Combinations
    {
        get
        {
            var data = new TheoryData<int, GanttSchedulingDirection, GanttDependencyType>();
            foreach (var percent in new[] { -250, -100, -50, 10, 50, 100, 250, 1000 })
            {
                foreach (var direction in Enum.GetValues<GanttSchedulingDirection>())
                {
                    foreach (var type in Enum.GetValues<GanttDependencyType>())
                    {
                        data.Add(percent, direction, type);
                    }
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void LateTasksInGroupsSettleAtOnce(int percent, GanttSchedulingDirection direction, GanttDependencyType type)
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(4), "g"),
            Task("b", Nov(2), Nov(6), "g") with { Mode = GanttTaskMode.AsLateAsPossible },
            Task("s", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 2)) with { Mode = GanttTaskMode.Manual });
        gantt.SetSchedulingDirection(direction);

        gantt.Connect(Link("g", "s", type, percent, GanttLagUnit.Percent));

        AssertSettled(gantt.Snapshot, $"{percent} {direction} {type}");
        if ((direction == GanttSchedulingDirection.Backward) && (type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish))
        {
            return;
        }

        Assert.Empty(gantt.Snapshot.Violations);
        Assert.Equal((type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish ? percent - 100 : percent) <= -100, Later(gantt.Snapshot, "b").Violations.IsEmpty);
    }

    [Fact]
    public void GroupsWithPercentagesSettleAtOnce()
    {
        foreach (var seed in Enumerable.Range(1, 60).Concat(Seeds))
        {
            var random = new RandomEdits(seed) { IsPercentHeavy = true };
            var source = random.CreateGantt(16).Snapshot;
            for (var step = 0; step < 60; step++)
            {
                var (name, run) = random.Create(source);
                var editor = new SnapshotEditor(source, null);
                if (!RandomEdits.Try(() => run(editor)) || !RandomEdits.Try(editor.Complete))
                {
                    continue;
                }

                source = editor.Build(source.Version + 1);
                if (RandomEdits.HasIdleTask(source))
                {
                    break;
                }

                AssertSettled(source, $"seed {seed}, step {step}: {name}");
            }
        }
    }

    private static GanttSnapshot Later(GanttSnapshot snapshot, string id)
    {
        var editor = new SnapshotEditor(snapshot, null) { Patching = true };
        var task = snapshot.Find(id)!;
        editor.ReplaceTask(task with { Start = snapshot.Work.AddTime(task.Start, TimeSpan.TicksPerHour, TimeSide.Start), Finish = snapshot.Work.AddTime(task.Finish, TimeSpan.TicksPerHour, TimeSide.Finish) });
        editor.Complete();
        return editor.Build(snapshot.Version + 1);
    }

    private static void AssertSettled(GanttSnapshot snapshot, string context)
    {
        var again = new SnapshotEditor(snapshot, null);
        again.Reschedule();
        again.Complete();
        SnapshotAssert.SameLines(snapshot.Tasks.Select(Describe), again.Build(snapshot.Version + 1).Tasks.Select(Describe), context);
        Assert.Empty(snapshot.Violations.Where(x => (x.Dependency?.Lag.Unit == GanttLagUnit.Percent) && !IsUnavoidable(snapshot, x)).Select(x => $"{context}: {x}"));
    }

    private static bool IsUnavoidable(GanttSnapshot snapshot, GanttViolation violation)
    {
        var link = violation.Dependency!;
        if (snapshot.SchedulingDirection == GanttSchedulingDirection.Forward)
        {
            return IsHeld(snapshot.Find(violation.TaskId)!);
        }

        var group = snapshot.HasChildren(link.PredecessorId);
        return (group && (link.Type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish)) ||
            (group ? snapshot.GetDescendants(link.PredecessorId).Where(x => !snapshot.HasChildren(x.Id)) : [snapshot.Find(link.PredecessorId)!]).Any(IsHeld);
    }

    private static bool IsHeld(GanttTask task) => (task.Mode == GanttTaskMode.Manual) || (task.Progress > 0) || (task.Constraint is not null);

    private static string Describe(GanttTask task) => $"{task.Id} {task.Start:s} {task.Finish:s} {task.Progress}";
}
