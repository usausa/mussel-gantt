namespace MusselGantt;

using System.Text.Json.Serialization;

using MusselGantt.Internal;

internal static class TestData
{
    public static DateOnly Day(int month, int day) => new(2026, month, day);

    public static DateOnly Nov(int day) => new(2026, 11, day);

    public static GanttTask Task(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        new() { Id = id, Name = id, Start = start, Finish = finish, ParentId = parentId };

    public static GanttTask Milestone(string id, DateOnly date, string? parentId = null) =>
        new() { Id = id, Name = id, Kind = GanttTaskKind.Milestone, Start = date, Finish = date, ParentId = parentId };

    public static GanttDependency Link(string from, string to, GanttDependencyType type = GanttDependencyType.FinishToStart, int lag = 0, GanttLagUnit unit = GanttLagUnit.WorkingDays) =>
        new() { PredecessorId = from, SuccessorId = to, Type = type, Lag = new GanttLag(lag, unit) };

    public static Gantt Create(params GanttTask[] tasks)
    {
        var gantt = new Gantt();
        foreach (var task in tasks)
        {
            gantt.Add(task);
        }

        gantt.ClearHistory();
        return gantt;
    }

    public static Gantt Unscheduled(IEnumerable<GanttTask> tasks, IEnumerable<GanttDependency> dependencies)
    {
        var editor = new SnapshotEditor(GanttSnapshot.Empty, null) { Patching = true };
        foreach (var task in tasks)
        {
            editor.AddTask(task, null);
        }

        foreach (var dependency in dependencies)
        {
            editor.AddDependency(dependency);
        }

        editor.Complete();
        return new Gantt(editor.Build(1));
    }

    public static (DateOnly Start, DateOnly Finish) DatesOf(Gantt gantt, string id)
    {
        var task = gantt.Find(id)!;
        return (task.Start, task.Finish);
    }
}

internal sealed class UiCultureScope : IDisposable
{
    private readonly CultureInfo previous = CultureInfo.CurrentUICulture;

    public UiCultureScope(string name)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
    }

    public void Dispose() => CultureInfo.CurrentUICulture = previous;
}

public sealed record TestPayload(string Code, int Count);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TestPayload))]
internal sealed partial class TestJsonContext : JsonSerializerContext;
