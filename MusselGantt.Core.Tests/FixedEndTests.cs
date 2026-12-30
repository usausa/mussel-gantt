namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class FixedEndTests
{
    private const GanttReasonKind Constraint = GanttReasonKind.FixedByConstraint;

    private const GanttReasonKind Mode = GanttReasonKind.FixedByMode;

    private static readonly (bool Start, bool Finish)[] Zones = [(true, true), (true, false), (false, true)];

    private static readonly int[] Shifts = [-7, -3, -2, -1, 1, 2, 3, 7];

    [Theory]
    [InlineData(GanttConstraintType.MustStartOn, Constraint, Constraint, null)]
    [InlineData(GanttConstraintType.MustFinishOn, Constraint, null, Constraint)]
    [InlineData(GanttConstraintType.StartNoEarlierThan, null, null, null)]
    [InlineData(GanttConstraintType.StartNoLaterThan, null, null, null)]
    [InlineData(GanttConstraintType.FinishNoEarlierThan, null, null, null)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, null, null, null)]
    public void AFixedConstraintFixesItsEnd(GanttConstraintType type, GanttReasonKind? move, GanttReasonKind? start, GanttReasonKind? finish)
    {
        var gantt = Create(Task("s", Nov(2), Nov(4)) with { Constraint = new GanttConstraint(type, On(type, Nov(11))) });

        Assert.Equal([move, start, finish], Ends(gantt, "s"));
    }

    [Theory]
    [InlineData(GanttDependencyType.FinishToStart, Mode, Mode)]
    [InlineData(GanttDependencyType.StartToStart, Mode, Mode)]
    [InlineData(GanttDependencyType.FinishToFinish, null, null)]
    [InlineData(GanttDependencyType.StartToFinish, null, null)]
    public void ADependencyFixesTheStartOfAnAsSoonAsPossibleTaskUnlessItHoldsTheFinish(GanttDependencyType type, GanttReasonKind? move, GanttReasonKind? start)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Asap("s", Nov(5), Nov(6)), Milestone("m", Nov(6)) with { Mode = GanttTaskMode.AsSoonAsPossible }, Task("a", Nov(5), Nov(6)));
        Assert.Equal([null, null, null], Ends(gantt, "s"));

        gantt.Connect(Link("p", "s", type));
        gantt.Connect(Link("p", "m", type));
        gantt.Connect(Link("p", "a", type));

        Assert.Equal([move, start, null], Ends(gantt, "s"));
        Assert.Equal(Mode, Ends(gantt, "m")[0]);
        Assert.Equal([null, null, null], Ends(gantt, "a"));
    }

    [Theory]
    [InlineData(GanttConstraintType.StartNoEarlierThan, false, Mode)]
    [InlineData(GanttConstraintType.FinishNoEarlierThan, false, null)]
    [InlineData(GanttConstraintType.StartNoLaterThan, false, null)]
    [InlineData(GanttConstraintType.StartNoLaterThan, true, Mode)]
    [InlineData(GanttConstraintType.FinishNoLaterThan, true, null)]
    public void AConstraintOfTheStartFixesTheStartOfAnAsSoonAsPossibleTask(GanttConstraintType type, bool linked, GanttReasonKind? expected)
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Asap("s", Nov(5), Nov(6)) with { Constraint = new GanttConstraint(type, On(type, Nov(11))) });
        if (linked)
        {
            gantt.Connect(Link("p", "s"));
        }

        Assert.Equal([expected, expected, null], Ends(gantt, "s"));
    }

    [Fact]
    public void AStartedOrManualTaskIsFree()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Asap("s", Nov(5), Nov(6)), Task("c", Nov(5), Nov(6)) with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(5))) });
        gantt.Connect(Link("p", "s"));
        gantt.SetProgress("s", 10);
        gantt.Replace(gantt.Find("c")! with { Mode = GanttTaskMode.Manual });

        Assert.Equal([null, null, null], Ends(gantt, "s"));
        Assert.Equal([null, null, null], Ends(gantt, "c"));
    }

    [Fact]
    public void AGroupIsFixedByTheTasksInsideThatFollowNothingThatMovesAlong()
    {
        var gantt = Create(
            Task("p", Nov(2), Nov(4)),
            Task("g", Nov(5), Nov(5)),
            Task("a", Nov(5), Nov(6), "g"),
            Asap("s", Nov(9), Nov(10), "g"),
            Asap("t", Nov(11), Nov(12)));
        gantt.Connect(Link("a", "s"));
        gantt.Connect(Link("s", "t"));

        Assert.Null(Ends(gantt, "g")[0]);
        Assert.Equal(Mode, Ends(gantt, "s")[0]);
        Assert.Null(Ends(gantt, "g", "t")[0]);
        Assert.Equal(Mode, Ends(gantt, "p", "t")[0]);

        gantt.Connect(Link("p", "g"));
        Assert.Null(Ends(gantt, "g")[0]);

        gantt.Disconnect("a", "s");
        Assert.Equal(Mode, Ends(gantt, "g")[0]);
        Assert.Null(Ends(gantt, "p", "g")[0]);
    }

    [Fact]
    public void WhatIsFixedCannotBeMovedAnywhere()
    {
        var seen = new HashSet<(GanttReasonKind Kind, bool Group, int Roots)>();
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = Edited(random);
            var snapshot = gantt.Snapshot;
            foreach (var task in snapshot.Tasks)
            {
                var other = random.Pick(snapshot.Tasks);
                var group = snapshot.HasChildren(task.Id);
                string[] roots = (random.Next(3) > 0) || Inside(snapshot, task, other) || Inside(snapshot, other, task) ? [task.Id] : [task.Id, other.Id];
                foreach (var (start, finish) in group || (roots.Length > 1) || (task.Kind == GanttTaskKind.Milestone) ? Zones[..1] : Zones)
                {
                    if (FixedEnds.Find(snapshot, roots, start, finish) is not { } kind)
                    {
                        continue;
                    }

                    foreach (var days in Shifts)
                    {
                        var reason = start && finish
                            ? Refusal(gantt, editor => Shift(editor, roots, days))
                            : Drag(snapshot, task, start, days) is { } dates ? Refusal(gantt, editor => editor.SetDates(task.Id, dates.Start, dates.Finish)) : kind;
                        Assert.True(reason is GanttReasonKind.FixedByConstraint or GanttReasonKind.FixedByMode or GanttReasonKind.FinishFixedByMode, $"seed {seed}: {String.Join(',', roots)} by {days} ({start}, {finish}) is {kind} but {reason}");
                    }

                    seen.Add((kind, group, roots.Length));
                }
            }
        }

        Assert.Equal(12, seen.Count);
    }

    private static Gantt Edited(RandomEdits random)
    {
        var gantt = random.CreateGantt();
        for (var step = 0; step < 90; step++)
        {
            RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
        }

        foreach (var type in new[] { GanttConstraintType.MustStartOn, GanttConstraintType.MustFinishOn, GanttConstraintType.MustStartOn, GanttConstraintType.MustFinishOn })
        {
            var task = random.Pick(gantt.Snapshot.Tasks);
            RandomEdits.Try(() => gantt.Replace(task with { Constraint = new GanttConstraint(type, ConstraintRules.EndOf(type) == GanttTaskEnd.Start ? task.Start : task.Finish) }));
        }

        return gantt;
    }

    private static GanttTask Asap(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        Task(id, start, finish, parentId) with { Mode = GanttTaskMode.AsSoonAsPossible };

    private static GanttReasonKind?[] Ends(Gantt gantt, params string[] roots) =>
        [.. Zones.Select(x => FixedEnds.Find(gantt.Snapshot, roots, x.Start, x.Finish))];

    private static bool Inside(GanttSnapshot snapshot, GanttTask task, GanttTask root) =>
        (task.Id == root.Id) || snapshot.GetDescendants(root.Id).Any(x => x.Id == task.Id);

    private static GanttReasonKind? Refusal(Gantt gantt, Action<SnapshotEditor> edit)
    {
        try
        {
            gantt.Preview(edit);
            return null;
        }
        catch (GanttException ex)
        {
            return ex.Reason?.Kind;
        }
    }

    private static void Shift(SnapshotEditor editor, IEnumerable<string> roots, int days)
    {
        foreach (var root in roots)
        {
            editor.Shift(root, days);
        }
    }

    private static (DateTime Start, DateTime Finish)? Drag(GanttSnapshot snapshot, GanttTask task, bool start, int days)
    {
        var work = snapshot.WorkOf(task);
        var dates = start ? (work.AddDays(task.Start, days, TimeSide.Start), task.Finish) : (task.Start, work.AddDays(task.Finish, days, TimeSide.Finish));
        return dates.Item1 < dates.Item2 ? dates : null;
    }
}
