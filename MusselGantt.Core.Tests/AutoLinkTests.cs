namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class AutoLinkTests
{
    [Fact]
    public void AnInsertedTaskTakesThePlaceOfTheLinkAndKeepsTheLagBelow()
    {
        var gantt = Chain([Link("a", "b", lag: 2), Link("b", "c")]);

        Insert(gantt, "b", "x");

        Assert.Equal([Link("x", "b", lag: 2), Link("b", "c"), Link("a", "x")], gantt.Snapshot.Dependencies);
        gantt.Undo();
        Assert.Equal([Link("a", "b", lag: 2), Link("b", "c")], gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void InsertedTasksAreLinkedInOrderAndTheirChildrenAreNot()
    {
        var gantt = Chain([Link("a", "b")]);

        Edit(gantt, [], ["x", "y"], editor =>
        {
            editor.AddTask(Task("x", Nov(2), Nov(2)), "b");
            editor.AddTask(Task("x1", Nov(2), Nov(2), "x"), null);
            editor.AddTask(Task("x2", Nov(2), Nov(2), "x"), null);
            editor.AddTask(Task("y", Nov(2), Nov(2)), "b");
        });

        Assert.Equal([Link("y", "b"), Link("a", "x"), Link("x", "y")], gantt.Snapshot.Dependencies);
    }

    [Theory]
    [InlineData(GanttDependencyType.StartToStart)]
    [InlineData(GanttDependencyType.FinishToFinish)]
    [InlineData(GanttDependencyType.StartToFinish)]
    public void OnlyFinishToStartNeighborsAreRelinked(GanttDependencyType type)
    {
        var gantt = Chain([Link("a", "b", type), Link("b", "c"), Link("a", "c")]);
        var before = gantt.Snapshot.Dependencies;

        Insert(gantt, "b", "x");
        Insert(gantt, "a", "y");
        Insert(gantt, null, "z");

        Assert.Equal(before, gantt.Snapshot.Dependencies);
        Delete(gantt, "b");
        Assert.Equal([Link("a", "c")], gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void ADeletedRunIsBridgedOnlyWhenBothOfItsEndsAreLinked()
    {
        var gantt = Chain([Link("a", "b", lag: 1), Link("c", "d", lag: 3, unit: GanttLagUnit.CalendarDays), Link("d", "e")]);

        Delete(gantt, "b", "c");

        Assert.Equal([Link("a", "d", lag: 3, unit: GanttLagUnit.CalendarDays), Link("d", "e")], gantt.Snapshot.Dependencies);
        Delete(gantt, "a");
        Delete(gantt, "e");
        Assert.Empty(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void AMovedTaskLeavesOneChainAndEntersTheOtherWithItsOtherLinks()
    {
        var gantt = Chain([Link("a", "b", lag: 1), Link("b", "c", lag: 2), Link("c", "d"), Link("d", "e", lag: 3), Link("b", "e")]);

        Edit(gantt, ["b"], ["b"], static editor => editor.MoveTask("b", null, "e"));

        Assert.Equal([Link("a", "c", lag: 2), Link("c", "d"), Link("b", "e"), Link("d", "b")], gantt.Snapshot.Dependencies);
        Assert.Equal(["a", "c", "d", "b", "e"], gantt.Snapshot.TopLevel.Select(static x => x.Id));
    }

    [Fact]
    public void ARunGatheredFromTwoPlacesKeepsTheLinksThatStillHold()
    {
        var gantt = Chain([Link("a", "b", lag: 1), Link("b", "c", lag: 2), Link("c", "d", lag: 3), Link("d", "e", lag: 4)]);

        Edit(gantt, ["b", "d"], ["b", "d"], static editor => editor.MoveTasks(["b", "d"], null, "c"));

        Assert.Equal(
            [Link("a", "b", lag: 1), Link("b", "d"), Link("d", "c", lag: 2), Link("c", "e", lag: 4)],
            gantt.Snapshot.Dependencies.OrderBy(x => gantt.Snapshot.RowOf(x.PredecessorId)));
    }

    [Fact]
    public void ALinkThatIsAlreadyThereStays()
    {
        var gantt = Chain([Link("a", "b"), Link("b", "c"), Link("a", "c", GanttDependencyType.StartToStart, 5)]);

        Edit(gantt, ["b"], ["b"], static editor => editor.MoveTask("b", null, null));

        Assert.Equal([Link("a", "c", GanttDependencyType.StartToStart, 5)], gantt.Snapshot.Dependencies);

        gantt = Chain([Link("a", "b"), Link("c", "b", GanttDependencyType.FinishToFinish, 1)]);
        Edit(gantt, ["c"], ["c"], static editor => editor.MoveTask("c", null, "b"));

        Assert.Equal([Link("c", "b", GanttDependencyType.FinishToFinish, 1), Link("a", "c")], gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void LinksThatWouldMakeACycleLeaveTheOthersAsTheyWere()
    {
        var gantt = Chain([Link("a", "b"), Link("b", "c"), Link("c", "d")]);
        Edit(gantt, ["d"], ["d"], static editor => editor.MoveTask("d", null, "b"));

        Assert.Equal([Link("a", "b"), Link("b", "c"), Link("c", "d")], gantt.Snapshot.Dependencies);
        Assert.Equal(["a", "d", "b", "c", "e"], gantt.Snapshot.TopLevel.Select(static x => x.Id));
        SnapshotAssert.IndexMatches(gantt.Snapshot, "after the move");

        gantt = Chain([Link("a", "b"), Link("c", "d"), Link("d", "a")]);
        Edit(gantt, ["b", "c"], ["b", "c"], static editor => editor.MoveTasks(["b", "c"], null, null));

        Assert.Equal([Link("a", "b"), Link("c", "d"), Link("d", "a")], gantt.Snapshot.Dependencies);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    [InlineData("c")]
    [InlineData("d")]
    [InlineData("e")]
    public void LinksOfATaskThatIsNotAllowedAreLeft(string locked)
    {
        var gantt = Chain([Link("a", "b"), Link("b", "c"), Link("d", "e")]);
        var closes = locked is "d" or "e";
        var opens = locked is "a" or "c";

        gantt.Write(null, GanttChangeOrigin.User, editor =>
        {
            var links = new AutoLinks(editor, x => x != locked, ["b"]);
            editor.MoveTask("b", null, "e");
            links.Settle(["b"]);
        });

        Assert.Equal(closes, gantt.Snapshot.FindDependency("a", "c") is not null);
        Assert.Equal(!closes, gantt.Snapshot.FindDependency("a", "b") is not null);
        Assert.Equal(opens, gantt.Snapshot.FindDependency("d", "b") is not null);
        Assert.Equal(!opens, gantt.Snapshot.FindDependency("d", "e") is not null);
    }

    [Fact]
    public void RelinkedTasksAreScheduledAndReported()
    {
        var gantt = Create(
            Task("p", Nov(2), Nov(2)),
            Task("a", Nov(3), Nov(3)),
            Task("b", Nov(2), Nov(2)) with { Mode = GanttTaskMode.AsSoonAsPossible },
            Task("c", Nov(2), Nov(2)) with { Mode = GanttTaskMode.AsSoonAsPossible });
        gantt.Connect(Link("p", "b"));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        Assert.Equal((S(Nov(4)), S(Nov(5))), (gantt.Snapshot.Find("b")!.Start, gantt.Snapshot.Find("c")!.Start));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        Edit(gantt, ["b"], ["b"], static editor => editor.MoveTask("b", null, "a"));

        Assert.Equal((S(Nov(3)), S(Nov(4))), (gantt.Snapshot.Find("b")!.Start, gantt.Snapshot.Find("c")!.Start));

        Edit(gantt, ["b"], ["b"], static editor => editor.MoveTask("b", null, "c"));

        Assert.Equal((S(Nov(4)), S(Nov(5))), (gantt.Snapshot.Find("b")!.Start, gantt.Snapshot.Find("c")!.Start));
        Assert.Equal([new GanttDependencyKey("a", "c")], events[0].AddedDependencies);
        Assert.Equal([new GanttDependencyKey("a", "b"), new GanttDependencyKey("b", "c")], events[0].DeletedDependencies);
        Assert.Equal([new GanttDependencyKey("a", "b"), new GanttDependencyKey("b", "c")], events[1].AddedDependencies);
        Assert.Equal([new GanttDependencyKey("a", "c")], events[1].DeletedDependencies);
    }

    [Fact]
    public void ALinkRemovedByTheSameWriteIsNotBridged()
    {
        var gantt = Chain([Link("a", "b"), Link("b", "c")]);

        gantt.Write(null, GanttChangeOrigin.User, static editor =>
        {
            editor.RemoveDependency(new GanttDependencyKey("a", "b"));
            RandomEdits.Linked(editor, ["b"], [], () => editor.DeleteTasks(["b"]));
        });

        Assert.Empty(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void DeletingInsertedTasksPutsTheLinksBack()
    {
        var linked = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 40; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                if (gantt.Snapshot.Tasks.IsEmpty)
                {
                    break;
                }

                random.Chain(gantt, 6);
                var before = gantt.Snapshot;
                var target = random.Pick(before.Tasks);
                string[] ids = [.. Enumerable.Range(0, 1 + random.Next(3)).Select(static x => $"new{x}")];
                var nested = random.Next(3) == 0;
                var context = $"seed {seed}, step {step}: {ids.Length} before {target.Id}";
                Assert.True(
                    RandomEdits.Try(() => Edit(gantt, [], ids, editor =>
                    {
                        foreach (var id in ids)
                        {
                            editor.AddTask(Task(id, Nov(2), Nov(3), target.ParentId), target.Id);
                            if (nested)
                            {
                                editor.AddTask(Task($"{id}.1", Nov(2), Nov(3), id), null);
                            }
                        }
                    })),
                    context);
                var inserted = gantt.Snapshot;
                SnapshotAssert.IndexMatches(inserted, context);
                linked += inserted.Dependencies.SequenceEqual(before.Dependencies) ? 0 : 1;
                Assert.True((inserted.Dependencies.Length == before.Dependencies.Length) || (inserted.Dependencies.Length == before.Dependencies.Length + ids.Length), context);

                Delete(gantt, ids);

                SnapshotAssert.IndexMatches(gantt.Snapshot, context);
                SnapshotAssert.SameLines(before.Dependencies.Select(static x => x.ToString()), gantt.Snapshot.Dependencies.Select(static x => x.ToString()), context);
                SnapshotAssert.SameLines(before.Tasks.Select(static x => $"{x.Id} {x.ParentId}"), gantt.Snapshot.Tasks.Select(static x => $"{x.Id} {x.ParentId}"), context);
            }
        }

        Assert.InRange(linked, 600, Int32.MaxValue);
    }

    [Fact]
    public void LinksMatchThePlainRule()
    {
        var changed = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 40; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                if (gantt.Snapshot.Tasks.IsEmpty)
                {
                    break;
                }

                random.Chain(gantt, 6);
                var before = gantt.Snapshot;
                string[] picked = [.. Enumerable.Range(0, 1 + random.Next(4)).Select(_ => random.Pick(before.Tasks).Id).Distinct()];
                string[] roots = [.. picked.Where(x => !before.GetAncestors(x).Any(y => picked.Contains(y.Id))).OrderBy(before.RowOf)];
                var target = random.Pick(before.Tasks);
                var locked = random.Next(3) == 0 ? random.Pick(before.Tasks).Id : null;
                var delete = random.Next(4) == 0;
                Action<SnapshotEditor> edit = delete ? editor => editor.DeleteTasks(roots) : editor => editor.MoveTasks(roots, target.ParentId, target.Id);
                var plain = new SnapshotEditor(before, null);
                if (!RandomEdits.Try(() => edit(plain)) || !RandomEdits.Try(plain.Complete))
                {
                    continue;
                }

                var context = $"seed {seed}, step {step}: {String.Join(", ", roots)} {(delete ? "deleted" : $"before {target.Id}")}, {locked} is locked";
                var moved = plain.Build(before.Version + 1);
                var expected = PlainLinks(before, moved, roots, delete ? [] : roots, locked);
                gantt.Write(null, GanttChangeOrigin.User, editor =>
                {
                    var links = new AutoLinks(editor, x => x != locked, roots);
                    edit(editor);
                    links.Settle(delete ? [] : roots);
                });

                SnapshotAssert.IndexMatches(gantt.Snapshot, context);
                SnapshotAssert.SameLines(expected.Select(static x => x.ToString()).Order(StringComparer.Ordinal), gantt.Snapshot.Dependencies.Select(static x => x.ToString()).Order(StringComparer.Ordinal), context);
                SnapshotAssert.SameLines(moved.Tasks.Select(static x => $"{x.Id} {x.ParentId}"), gantt.Snapshot.Tasks.Select(static x => $"{x.Id} {x.ParentId}"), context);
                changed += moved.Dependencies.SequenceEqual(gantt.Snapshot.Dependencies) ? 0 : 1;
            }
        }

        Assert.InRange(changed, 300, Int32.MaxValue);
    }

    private static Gantt Chain(IEnumerable<GanttDependency> links)
    {
        var gantt = Create([.. "abcde".Select(static x => Task(x.ToString(), Nov(2), Nov(2)))]);
        foreach (var link in links)
        {
            gantt.Connect(link);
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static void Edit(Gantt gantt, string[] leaving, string[] arrived, Action<SnapshotEditor> edit) =>
        gantt.Write(null, GanttChangeOrigin.User, editor => RandomEdits.Linked(editor, leaving, arrived, () => edit(editor)));

    private static void Insert(Gantt gantt, string? beforeId, string id) => Edit(gantt, [], [id], editor => editor.AddTask(Task(id, Nov(2), Nov(2)), beforeId));

    private static void Delete(Gantt gantt, params string[] ids) => Edit(gantt, ids, [], editor => editor.DeleteTasks(ids));

    private static List<GanttDependency> PlainLinks(GanttSnapshot before, GanttSnapshot after, string[] leaving, string[] arrived, string? locked)
    {
        var links = after.Dependencies.ToList();
        var gaps = Runs(before, leaving)
            .Select(x => (Upper: Find(before.Dependencies, x.Above, x.Ids[0]), Lower: Find(before.Dependencies, x.Ids[^1], x.Below)))
            .Where(static x => (x.Upper?.Type == GanttDependencyType.FinishToStart) && (x.Lower?.Type == GanttDependencyType.FinishToStart))
            .ToList();
        foreach (var (upper, lower) in gaps)
        {
            Change([upper!, lower!], [lower! with { PredecessorId = upper!.PredecessorId }]);
        }

        foreach (var (above, ids, below) in Runs(after, arrived))
        {
            if (Find(links, above, below) is not { Type: GanttDependencyType.FinishToStart } joined)
            {
                continue;
            }

            string[] chain = [above, .. ids, below];
            var added = chain.Zip(chain[1..])
                .Where((x, i) => (i == 0) || (i == chain.Length - 2) || (Find(links, x.Second, x.First) is null))
                .Select(x => gaps.SelectMany(static g => new[] { g.Upper!, g.Lower! }).FirstOrDefault(g => (g.PredecessorId == x.First) && (g.SuccessorId == x.Second)) ??
                    (x.Second == below ? joined with { PredecessorId = x.First } : Link(x.First, x.Second)));
            Change([joined], [.. added]);
        }

        return links;

        void Change(GanttDependency[] removed, GanttDependency[] added)
        {
            removed = [.. removed.Where(links.Contains)];
            added = [.. added.Where(x => Find(links, x.PredecessorId, x.SuccessorId) is null)];
            List<GanttDependency> next = [.. links.Except(removed), .. added];
            if (!removed.Concat(added).Any(x => (x.PredecessorId == locked) || (x.SuccessorId == locked)) && added.All(x => Find(links, x.SuccessorId, x.PredecessorId) is null) && RandomEdits.Try(() => Unscheduled(after.Tasks.Select(static x => x with { Assignments = [] }), next)))
            {
                links.Clear();
                links.AddRange(next);
            }
        }
    }

    private static GanttDependency? Find(IEnumerable<GanttDependency> links, string from, string to) => links.FirstOrDefault(x => (x.PredecessorId == from) && (x.SuccessorId == to));

    private static List<(string Above, string[] Ids, string Below)> Runs(GanttSnapshot snapshot, string[] ids)
    {
        var result = new List<(string Above, string[] Ids, string Below)>();
        foreach (var first in ids)
        {
            var parentId = snapshot.Find(first)!.ParentId;
            var siblings = (parentId is null ? snapshot.TopLevel : snapshot.GetChildren(parentId)).Select(static x => x.Id).ToArray();
            var start = Array.IndexOf(siblings, first);
            var end = start;
            while ((end < siblings.Length) && ids.Contains(siblings[end]))
            {
                end++;
            }

            if ((start > 0) && !ids.Contains(siblings[start - 1]) && (end < siblings.Length))
            {
                result.Add((siblings[start - 1], siblings[start..end], siblings[end]));
            }
        }

        return result;
    }
}
