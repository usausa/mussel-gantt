namespace MusselGantt;

using System.Text.Json.Serialization;

using MusselGantt.Internal;

internal static class TestData
{
    public static DateOnly Day(int month, int day) => new(2026, month, day);

    public static DateOnly Nov(int day) => new(2026, 11, day);

    public static DateTime S(DateOnly date) => date.ToDateTime(new TimeOnly(8, 0));

    public static DateTime F(DateOnly date) => date.ToDateTime(new TimeOnly(17, 0));

    public static DateTime At(DateOnly date, int hour, int minute = 0) => date.ToDateTime(new TimeOnly(hour, minute));

    public static DateTime On(GanttConstraintType type, DateOnly date) => ConstraintRules.EndOf(type) == GanttTaskEnd.Start ? S(date) : F(date);

    public static ImmutableArray<GanttCalendarWeekDay> Off(params DayOfWeek[] days) => [.. days.Select(static x => new GanttCalendarWeekDay { Day = x })];

    public static GanttTask Task(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        new() { Id = id, Name = id, Start = S(start), Finish = F(finish), ParentId = parentId };

    public static GanttTask Milestone(string id, DateOnly date, string? parentId = null) =>
        new() { Id = id, Name = id, Kind = GanttTaskKind.Milestone, Start = F(date), Finish = F(date), ParentId = parentId };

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

    public static (DateOnly Start, DateOnly Finish) DatesOf(Gantt gantt, string id) => DaysOf(gantt.Snapshot, gantt.Find(id)!);

    public static (DateOnly Start, DateOnly Finish) DaysOf(GanttSnapshot snapshot, GanttTask task)
    {
        var work = snapshot.Work;
        var start = Dates.StartDay(task);
        var finish = Dates.FinishDay(task);
        Assert.True((task.Start == work.DayStart(start)) || (task.Start == work.DayEnd(start)), $"{task.Id} starts at {task.Start:O}.");
        Assert.True((task.Finish == work.DayEnd(finish)) || (task.Finish == task.Start), $"{task.Id} finishes at {task.Finish:O}.");
        return (start, finish);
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
