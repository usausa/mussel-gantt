namespace MusselGantt;

using System.Collections.Immutable;

using MusselGantt.Internal;

public sealed record GanttTask
{
    public string Id { get; init; } = GanttIds.Create();

    public string Name { get; init; } = string.Empty;

    public GanttTaskKind Kind { get; init; }

    public required DateTime Start { get; init; }

    public required DateTime Finish { get; init; }

    public DateTime? Deadline { get; init; }

    public int Progress { get; init; }

    public GanttTaskMode Mode { get; init; }

    public GanttConstraint? Constraint { get; init; }

    public string? ParentId { get; init; }

    public string? Notes { get; init; }

    public string? Color { get; init; }

    public ImmutableArray<GanttAssignment> Assignments { get; init; } = [];

    public string? CalendarId { get; init; }

    public bool IgnoreResourceCalendars { get; init; }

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
         Assignments.AsSpan().SequenceEqual(other.Assignments.AsSpan()) &&
         String.Equals(CalendarId, other.CalendarId, StringComparison.Ordinal) &&
         (IgnoreResourceCalendars == other.IgnoreResourceCalendars) &&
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
        foreach (var assignment in Assignments.AsSpan())
        {
            hash.Add(assignment.ResourceId, StringComparer.Ordinal);
            hash.Add(assignment.Units);
        }

        hash.Add(CalendarId, StringComparer.Ordinal);
        hash.Add(IgnoreResourceCalendars);
        hash.Add(Data);
        return hash.ToHashCode();
    }
}

public readonly record struct GanttConstraint(GanttConstraintType Type, DateTime Date);

public readonly record struct GanttAssignment(string ResourceId, int Units = 100);

public readonly record struct GanttLag(double Value, GanttLagUnit Unit = GanttLagUnit.WorkingDays);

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

    public string? CalendarId { get; init; }

    public int MaxUnits { get; init; } = 100;

    public string? ParentId { get; init; }
}

public readonly record struct GanttResourceLoad(TimeSpan Work, TimeSpan Capacity, bool Overallocated);

public readonly record struct GanttWorkingTime(TimeSpan Start, TimeSpan End);

public sealed record GanttCalendarWeekDay
{
    public required DayOfWeek Day { get; init; }

    public ImmutableArray<GanttWorkingTime> WorkingTimes { get; init; } = [];

    public bool Equals(GanttCalendarWeekDay? other) =>
        ReferenceEquals(this, other) ||
        ((other is not null) &&
         (Day == other.Day) &&
         WorkingTimes.AsSpan().SequenceEqual(other.WorkingTimes.AsSpan()));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Day);
        foreach (var time in WorkingTimes.AsSpan())
        {
            hash.Add(time);
        }

        return hash.ToHashCode();
    }
}

public sealed record GanttCalendarDay
{
    public required DateOnly Date { get; init; }

    public GanttDayKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Color { get; init; }

    public ImmutableArray<GanttWorkingTime> WorkingTimes { get; init; } = [];

    public bool Equals(GanttCalendarDay? other) =>
        ReferenceEquals(this, other) ||
        ((other is not null) &&
         (Date == other.Date) &&
         (Kind == other.Kind) &&
         String.Equals(Name, other.Name, StringComparison.Ordinal) &&
         String.Equals(Color, other.Color, StringComparison.Ordinal) &&
         WorkingTimes.AsSpan().SequenceEqual(other.WorkingTimes.AsSpan()));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Date);
        hash.Add(Kind);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Color, StringComparer.Ordinal);
        foreach (var time in WorkingTimes.AsSpan())
        {
            hash.Add(time);
        }

        return hash.ToHashCode();
    }
}

public sealed record GanttCalendar
{
    private const string StandardId = "standard";

    public static GanttCalendar Default { get; } = new();

    public string Id { get; init; } = StandardId;

    public string? Name { get; init; }

    public string? BaseCalendarId { get; init; }

    public ImmutableArray<GanttWorkingTime> WorkingTimes { get; init; } =
    [
        new(TimeSpan.FromHours(8), TimeSpan.FromHours(12)),
        new(TimeSpan.FromHours(13), TimeSpan.FromHours(17))
    ];

    public ImmutableArray<GanttCalendarWeekDay> WeekDays { get; init; } =
    [
        new() { Day = DayOfWeek.Saturday },
        new() { Day = DayOfWeek.Sunday }
    ];

    public ImmutableArray<GanttCalendarDay> Days { get; init; } = [];

    public bool Equals(GanttCalendar? other) =>
        ReferenceEquals(this, other) ||
        ((other is not null) &&
         String.Equals(Id, other.Id, StringComparison.Ordinal) &&
         String.Equals(Name, other.Name, StringComparison.Ordinal) &&
         String.Equals(BaseCalendarId, other.BaseCalendarId, StringComparison.Ordinal) &&
         WorkingTimes.AsSpan().SequenceEqual(other.WorkingTimes.AsSpan()) &&
         WeekDays.AsSpan().SequenceEqual(other.WeekDays.AsSpan()) &&
         Days.AsSpan().SequenceEqual(other.Days.AsSpan()));

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Id, StringComparer.Ordinal);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(BaseCalendarId, StringComparer.Ordinal);
        foreach (var time in WorkingTimes.AsSpan())
        {
            hash.Add(time);
        }

        foreach (var day in WeekDays.AsSpan())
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
