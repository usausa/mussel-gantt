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

    public GanttJsonCalendar? Calendar { get; init; }

    public string? StatusDate { get; init; }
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

    public IReadOnlyList<string?>? Resources { get; init; }

    public JsonElement? Data { get; init; }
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
}

internal sealed record GanttJsonCalendar
{
    public IReadOnlyList<string?>? NonWorkingDays { get; init; }

    public IReadOnlyList<GanttJsonDay?>? Days { get; init; }
}

internal sealed record GanttJsonDay
{
    public string? Date { get; init; }

    public string? Kind { get; init; }

    public string? Name { get; init; }

    public string? Color { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(GanttJsonDocument))]
internal sealed partial class GanttJsonContext : JsonSerializerContext;
