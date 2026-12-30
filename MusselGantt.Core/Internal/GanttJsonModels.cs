namespace MusselGantt.Internal;

using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record GanttJsonDocument
{
    public string? Format { get; init; }

    public int Version { get; init; }

    public IReadOnlyList<GanttJsonTask?>? Tasks { get; init; }

    public IReadOnlyList<GanttJsonDependency?>? Dependencies { get; init; }

    public IReadOnlyList<GanttJsonResource?>? Resources { get; init; }

    public IReadOnlyList<GanttJsonCalendar?>? Calendars { get; init; }

    public string? ProjectCalendar { get; init; }

    public GanttJsonCalendar? Calendar { get; init; }

    public string? StatusDate { get; init; }

    public string? SchedulingDirection { get; init; }
}

internal sealed record GanttJsonTask
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public string? Kind { get; init; }

    public string? Start { get; init; }

    public string? Finish { get; init; }

    public string? Deadline { get; init; }

    public double? Progress { get; init; }

    public string? Mode { get; init; }

    public GanttJsonConstraint? Constraint { get; init; }

    public string? Parent { get; init; }

    public string? Notes { get; init; }

    public string? Color { get; init; }

    public IReadOnlyList<GanttJsonAssignment?>? Assignments { get; init; }

    public IReadOnlyList<string?>? Resources { get; init; }

    public string? Calendar { get; init; }

    public bool? IgnoreResourceCalendars { get; init; }

    public JsonElement? Data { get; init; }
}

internal sealed record GanttJsonAssignment
{
    public string? Resource { get; init; }

    public double? Units { get; init; }
}

internal sealed record GanttJsonConstraint
{
    public string? Type { get; init; }

    public string? Date { get; init; }
}

internal sealed record GanttJsonDependency
{
    public string? Predecessor { get; init; }

    public string? Successor { get; init; }

    public string? Type { get; init; }

    public double? Lag { get; init; }

    public string? Unit { get; init; }
}

internal sealed record GanttJsonResource
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public string? Color { get; init; }

    public string? Calendar { get; init; }

    public double? MaxUnits { get; init; }

    public string? Parent { get; init; }
}

internal sealed record GanttJsonCalendar
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public string? Base { get; init; }

    public IReadOnlyList<GanttJsonWorkingTime?>? WorkingTimes { get; init; }

    public IReadOnlyList<GanttJsonWeekDay?>? WeekDays { get; init; }

    public IReadOnlyList<string?>? NonWorkingDays { get; init; }

    public IReadOnlyList<GanttJsonDay?>? Days { get; init; }
}

internal sealed record GanttJsonWorkingTime
{
    public string? Start { get; init; }

    public string? End { get; init; }
}

internal sealed record GanttJsonWeekDay
{
    public string? Day { get; init; }

    public IReadOnlyList<GanttJsonWorkingTime?>? WorkingTimes { get; init; }
}

internal sealed record GanttJsonDay
{
    public string? Date { get; init; }

    public string? Kind { get; init; }

    public string? Name { get; init; }

    public string? Color { get; init; }

    public IReadOnlyList<GanttJsonWorkingTime?>? WorkingTimes { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(GanttJsonDocument))]
internal sealed partial class GanttJsonContext : JsonSerializerContext;
