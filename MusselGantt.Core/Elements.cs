namespace MusselGantt;

using System.Collections.Immutable;

using MusselGantt.Internal;

public sealed record GanttTask
{
    public string Id { get; init; } = GanttIds.Create();

    public string Name { get; init; } = string.Empty;

    public GanttTaskKind Kind { get; init; }

    public required DateOnly Start { get; init; }

    public required DateOnly Finish { get; init; }

    public DateOnly? Deadline { get; init; }

    public int Progress { get; init; }

    public GanttTaskMode Mode { get; init; }

    public GanttConstraint? Constraint { get; init; }

    public string? ParentId { get; init; }

    public string? Notes { get; init; }

    public string? Color { get; init; }

    public ImmutableArray<string> ResourceIds { get; init; } = [];

    public object? Data { get; init; }

    public bool Equals(GanttTask? other) =>
        ReferenceEquals(this, other) ||
        ((other is not null) &&
         String.Equals(Id, other.Id, StringComparison.Ordinal) &&
         String.Equals(Name, other.Name, StringComparison.Ordinal) &&
         (Kind == other.Kind) &&
         (Start == other.Start) &&
         (Finish == other.Finish) &&
         (Deadline == other.Deadline) &&
         (Progress == other.Progress) &&
         (Mode == other.Mode) &&
         (Constraint == other.Constraint) &&
         String.Equals(ParentId, other.ParentId, StringComparison.Ordinal) &&
         String.Equals(Notes, other.Notes, StringComparison.Ordinal) &&
         String.Equals(Color, other.Color, StringComparison.Ordinal) &&
         ResourceIds.AsSpan().SequenceEqual(other.ResourceIds.AsSpan()) &&
         Equals(Data, other.Data));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Id, StringComparer.Ordinal);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Kind);
        hash.Add(Start);
        hash.Add(Finish);
        hash.Add(Deadline);
        hash.Add(Progress);
        hash.Add(Mode);
        hash.Add(Constraint);
        hash.Add(ParentId, StringComparer.Ordinal);
        hash.Add(Notes, StringComparer.Ordinal);
        hash.Add(Color, StringComparer.Ordinal);
        foreach (var id in ResourceIds.AsSpan())
        {
            hash.Add(id, StringComparer.Ordinal);
        }

        hash.Add(Data);
        return hash.ToHashCode();
    }
}

public readonly record struct GanttConstraint(GanttConstraintType Type, DateOnly Date);

public readonly record struct GanttLag(int Value, GanttLagUnit Unit = GanttLagUnit.WorkingDays);

public readonly record struct GanttDependencyKey(string PredecessorId, string SuccessorId);

public sealed record GanttDependency
{
    public required string PredecessorId { get; init; }

    public required string SuccessorId { get; init; }

    public GanttDependencyType Type { get; init; }

    public GanttLag Lag { get; init; }

    public GanttDependencyKey Key => new(PredecessorId, SuccessorId);
}

public sealed record GanttResource
{
    public string Id { get; init; } = GanttIds.Create();

    public string Name { get; init; } = string.Empty;

    public string? Color { get; init; }
}

public sealed record GanttCalendarDay
{
    public required DateOnly Date { get; init; }

    public GanttDayKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Color { get; init; }
}

public sealed record GanttCalendar
{
    public static GanttCalendar Default { get; } = new();

    public ImmutableArray<DayOfWeek> NonWorkingDays { get; init; } = [DayOfWeek.Saturday, DayOfWeek.Sunday];

    public ImmutableArray<GanttCalendarDay> Days { get; init; } = [];

    public bool Equals(GanttCalendar? other) =>
        ReferenceEquals(this, other) ||
        ((other is not null) &&
         NonWorkingDays.AsSpan().SequenceEqual(other.NonWorkingDays.AsSpan()) &&
         Days.AsSpan().SequenceEqual(other.Days.AsSpan()));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var day in NonWorkingDays.AsSpan())
        {
            hash.Add(day);
        }

        foreach (var day in Days.AsSpan())
        {
            hash.Add(day);
        }

        return hash.ToHashCode();
    }
}

public readonly record struct GanttTaskColor(GanttColorKind Kind, string? Color = null, int Index = 0);
