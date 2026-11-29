namespace MusselGantt;

internal static class ViewTestData
{
    public static DateOnly Nov(int day) => new(2026, 11, day);

    public static GanttTask Task(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        new() { Id = id, Name = id, Start = start, Finish = finish, ParentId = parentId };

    public static GanttDependency Link(string from, string to, GanttDependencyType type = GanttDependencyType.FinishToStart) =>
        new() { PredecessorId = from, SuccessorId = to, Type = type };

    public static Gantt Create(IEnumerable<GanttTask> tasks, IEnumerable<GanttDependency>? links = null)
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            foreach (var task in tasks)
            {
                gantt.Add(task);
            }

            foreach (var link in links ?? [])
            {
                gantt.Connect(link);
            }
        }

        gantt.ClearHistory();
        return gantt;
    }

    public static Gantt Sample() => Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(6), "g") with { Progress = 40 },
            Task("b", Nov(9), Nov(9), "g"),
            new GanttTask { Id = "m", Name = "m", Kind = GanttTaskKind.Milestone, Start = Nov(10), Finish = Nov(10), ParentId = "g" },
            Task("c", Nov(11), Nov(13))
        ],
        [Link("a", "b"), Link("b", "m")]);

    public static Gantt Many(int count) =>
        Create(Enumerable.Range(0, count).Select(static i => Task($"t{i}", Nov(2), Nov(3))));
}
