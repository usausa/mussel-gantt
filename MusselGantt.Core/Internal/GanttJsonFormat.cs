namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

internal static class GanttJsonFormat
{
    public const string FormatName = "mussel-gantt";

    public const int CurrentVersion = 5;

    private const string DateFormat = "yyyy-MM-dd";

    private static readonly string[] TimeFormats = ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"];

    private static readonly (DayOfWeek Day, string Name)[] DayNames =
    [
        (DayOfWeek.Sunday, "sunday"),
        (DayOfWeek.Monday, "monday"),
        (DayOfWeek.Tuesday, "tuesday"),
        (DayOfWeek.Wednesday, "wednesday"),
        (DayOfWeek.Thursday, "thursday"),
        (DayOfWeek.Friday, "friday"),
        (DayOfWeek.Saturday, "saturday")
    ];

    private static readonly (GanttConstraintType Type, string Name)[] ConstraintNames =
    [
        (GanttConstraintType.StartNoEarlierThan, "startNoEarlierThan"),
        (GanttConstraintType.StartNoLaterThan, "startNoLaterThan"),
        (GanttConstraintType.FinishNoEarlierThan, "finishNoEarlierThan"),
        (GanttConstraintType.FinishNoLaterThan, "finishNoLaterThan"),
        (GanttConstraintType.MustStartOn, "mustStartOn"),
        (GanttConstraintType.MustFinishOn, "mustFinishOn")
    ];

    private static JsonTypeInfo<GanttJsonDocument> DocumentInfo => GanttJsonContext.Default.GanttJsonDocument;

    public static void Write(Stream stream, GanttSnapshot snapshot, JsonTypeInfo? dataType) =>
        JsonSerializer.Serialize(stream, ToDocument(snapshot, dataType), DocumentInfo);

    public static Task WriteAsync(Stream stream, GanttSnapshot snapshot, JsonTypeInfo? dataType, CancellationToken cancellationToken) =>
        JsonSerializer.SerializeAsync(stream, ToDocument(snapshot, dataType), DocumentInfo, cancellationToken);

    public static string ToJson(GanttSnapshot snapshot, JsonTypeInfo? dataType) =>
        JsonSerializer.Serialize(ToDocument(snapshot, dataType), DocumentInfo);

    public static GanttJsonDocument Parse(Stream stream)
    {
        try
        {
            return Check(JsonSerializer.Deserialize(stream, DocumentInfo));
        }
        catch (JsonException ex)
        {
            throw NotGantt(ex);
        }
    }

    public static async Task<GanttJsonDocument> ParseAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            return Check(await JsonSerializer.DeserializeAsync(stream, DocumentInfo, cancellationToken).ConfigureAwait(false));
        }
        catch (JsonException ex)
        {
            throw NotGantt(ex);
        }
    }

    public static GanttJsonDocument Parse(string json)
    {
        try
        {
            return Check(JsonSerializer.Deserialize(json, DocumentInfo));
        }
        catch (JsonException ex)
        {
            throw NotGantt(ex);
        }
    }

    public static (GanttSnapshot Snapshot, ImmutableArray<GanttIssue> Issues) Read(GanttJsonDocument document, JsonTypeInfo? dataType, long version) =>
        new Reader(dataType).Read(document, version);

    private static GanttException NotGantt(JsonException ex) => new("The text is not the JSON of a Gantt chart.", ex);

    private static GanttJsonDocument Check(GanttJsonDocument? document)
    {
        if ((document is null) || !String.Equals(document.Format, FormatName, StringComparison.Ordinal))
        {
            throw new GanttException("The JSON is not a Gantt chart.");
        }

        if (document.Version > CurrentVersion)
        {
            throw new GanttException($"The version {document.Version} of the Gantt chart is newer than {CurrentVersion}.");
        }

        if (document.Version < 1)
        {
            throw new GanttException($"The version {document.Version} of the Gantt chart is not supported.");
        }

        return document;
    }

    private static string FormatDate(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string FormatTime(DateTime time) =>
        time.ToString(
            (time.Ticks % TimeSpan.TicksPerSecond) != 0 ? TimeFormats[2] : (time.Ticks % TimeSpan.TicksPerMinute) != 0 ? TimeFormats[1] : TimeFormats[0],
            CultureInfo.InvariantCulture);

    private static string FormatClock(TimeSpan time) =>
        ((int)time.TotalHours).ToString("00", CultureInfo.InvariantCulture) + ":" + time.Minutes.ToString("00", CultureInfo.InvariantCulture);

    private static DateOnly? ReadDate(string? text) =>
        (text is not null) && DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static JsonTime? ReadTime(string? text)
    {
        if (ReadDate(text) is { } date)
        {
            return new JsonTime(date.ToDateTime(TimeOnly.MinValue), true);
        }

        return (text is not null) && DateTime.TryParseExact(text, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? new JsonTime(time, false)
            : null;
    }

    private static TimeSpan? ReadClock(string? text)
    {
        if ((text is not { Length: 5 }) || (text[2] != ':') || !Int32.TryParse(text.AsSpan(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var hours) ||
            !Int32.TryParse(text.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || (minutes >= 60) || (hours > 24) || ((hours == 24) && (minutes > 0)))
        {
            return null;
        }

        return new TimeSpan(hours, minutes, 0);
    }

    private static GanttJsonDocument ToDocument(GanttSnapshot snapshot, JsonTypeInfo? dataType) => new()
    {
        Format = FormatName,
        Version = CurrentVersion,
        Tasks = [.. snapshot.Tasks.Select(x => ToJson(x, snapshot.HasChildren(x.Id), dataType))],
        Dependencies = [.. snapshot.Dependencies.Select(ToJson)],
        Resources = [.. snapshot.Resources.Select(static x => new GanttJsonResource { Id = x.Id, Name = String.IsNullOrEmpty(x.Name) ? null : x.Name, Color = x.Color, Calendar = x.CalendarId, MaxUnits = x.MaxUnits == 100 ? null : x.MaxUnits, Parent = x.ParentId })],
        Calendars = IsDefault(snapshot.Calendars) ? null : [.. snapshot.Calendars.Select(ToJson)],
        ProjectCalendar = IsDefault(snapshot.Calendars) ? null : snapshot.Calendar.Id,
        StatusDate = snapshot.StatusDate is { } statusDate ? FormatTime(statusDate) : null,
        SchedulingDirection = snapshot.SchedulingDirection == GanttSchedulingDirection.Backward ? "backward" : null
    };

    private static GanttJsonTask ToJson(GanttTask task, bool group, JsonTypeInfo? dataType) => new()
    {
        Id = task.Id,
        Name = String.IsNullOrEmpty(task.Name) ? null : task.Name,
        Kind = task.Kind == GanttTaskKind.Milestone ? "milestone" : null,
        Start = group ? null : FormatTime(task.Start),
        Finish = group ? null : FormatTime(task.Finish),
        Deadline = task.Deadline is { } deadline ? FormatTime(deadline) : null,
        Progress = group || (task.Progress == 0) ? null : task.Progress,
        Mode = task.Mode switch
        {
            GanttTaskMode.Manual => "manual",
            GanttTaskMode.AsSoonAsPossible => "asSoonAsPossible",
            GanttTaskMode.AsLateAsPossible => "asLateAsPossible",
            _ => null
        },
        Constraint = task.Constraint is { } constraint ? new GanttJsonConstraint { Type = ConstraintNames.First(x => x.Type == constraint.Type).Name, Date = FormatTime(constraint.Date) } : null,
        Parent = task.ParentId,
        Notes = String.IsNullOrEmpty(task.Notes) ? null : task.Notes,
        Color = task.Color,
        Assignments = task.Assignments.IsEmpty ? null : [.. task.Assignments.Select(static x => new GanttJsonAssignment { Resource = x.ResourceId, Units = x.Units == 100 ? null : x.Units })],
        Calendar = task.CalendarId,
        IgnoreResourceCalendars = task.IgnoreResourceCalendars ? true : null,
        Data = WriteData(task, dataType)
    };

    private static GanttJsonDependency ToJson(GanttDependency dependency) => new()
    {
        Predecessor = dependency.PredecessorId,
        Successor = dependency.SuccessorId,
        Type = dependency.Type == GanttDependencyType.FinishToStart ? null : TextFormats.TypeName(dependency.Type),
        Lag = dependency.Lag.Value == 0 ? null : dependency.Lag.Value,
        Unit = dependency.Lag.Unit switch
        {
            GanttLagUnit.CalendarDays => "ed",
            GanttLagUnit.WorkingHours => "h",
            GanttLagUnit.WorkingMinutes => "m",
            GanttLagUnit.WorkingWeeks => "w",
            GanttLagUnit.WorkingMonths => "mo",
            GanttLagUnit.Percent => "%",
            _ => null
        }
    };

    private static bool IsDefault(ImmutableArray<GanttCalendar> calendars) => (calendars.Length == 1) && SnapshotContent.Same(calendars[0], GanttCalendar.Default);

    private static GanttJsonCalendar ToJson(GanttCalendar calendar)
    {
        var defaultTimes = calendar.WorkingTimes.AsSpan().SequenceEqual(GanttCalendar.Default.WorkingTimes.AsSpan());
        var defaultWeekDays = SameWeekDays(calendar.WeekDays, GanttCalendar.Default.WeekDays);
        return new GanttJsonCalendar
        {
            Id = calendar.Id,
            Name = String.IsNullOrEmpty(calendar.Name) ? null : calendar.Name,
            Base = calendar.BaseCalendarId,
            WorkingTimes = defaultTimes ? null : ToJson(calendar.WorkingTimes),
            WeekDays = defaultWeekDays
                ? null
                : [.. calendar.WeekDays.OrderBy(static x => x.Day).Select(static x => new GanttJsonWeekDay { Day = DayNames.First(y => y.Day == x.Day).Name, WorkingTimes = ToJson(x.WorkingTimes) })],
            Days = calendar.Days.IsEmpty ? null : [.. calendar.Days.OrderBy(static x => x.Date).Select(ToJson)]
        };
    }

    private static bool SameWeekDays(ImmutableArray<GanttCalendarWeekDay> x, ImmutableArray<GanttCalendarWeekDay> y) =>
        (x.Length == y.Length) && x.OrderBy(static z => z.Day).SequenceEqual(y.OrderBy(static z => z.Day));

    private static List<GanttJsonWorkingTime?> ToJson(ImmutableArray<GanttWorkingTime> times) =>
        [.. times.OrderBy(static x => x.Start).Select(static x => new GanttJsonWorkingTime { Start = FormatClock(x.Start), End = FormatClock(x.End) })];

    private static GanttJsonDay ToJson(GanttCalendarDay day) => new()
    {
        Date = FormatDate(day.Date),
        Kind = day.Kind switch
        {
            GanttDayKind.NonWorking => "nonWorking",
            GanttDayKind.Working => "working",
            _ => null
        },
        Name = String.IsNullOrEmpty(day.Name) ? null : day.Name,
        Color = day.Color,
        WorkingTimes = day.WorkingTimes.IsDefaultOrEmpty ? null : ToJson(day.WorkingTimes)
    };

    private static JsonElement? WriteData(GanttTask task, JsonTypeInfo? dataType) => task.Data switch
    {
        null => null,
        JsonElement json => json,
        var data when (dataType is not null) && dataType.Type.IsInstanceOfType(data) => JsonSerializer.SerializeToElement(data, dataType),
        _ => throw new GanttException($"The data of the task '{task.Id}' has no data type.")
    };

    private readonly record struct JsonTime(DateTime Value, bool DateOnly);

    private sealed class Reader(JsonTypeInfo? dataType)
    {
        private readonly ImmutableArray<GanttIssue>.Builder issues = ImmutableArray.CreateBuilder<GanttIssue>();

        private readonly HashSet<string> invalidCalendars = new(StringComparer.Ordinal);

        public (GanttSnapshot Snapshot, ImmutableArray<GanttIssue> Issues) Read(GanttJsonDocument document, long version)
        {
            var editor = new SnapshotEditor(GanttSnapshot.Empty, dataType) { Patching = true };
            var (calendars, projectId) = ReadCalendars(document);
            editor.SetCalendars(calendars, projectId);
            var resources = ReadResources(document.Resources, editor);
            var tasks = ReadTasks(document.Tasks, resources, editor);
            foreach (var task in tasks)
            {
                editor.AddTask(task, null);
            }

            ReadDependencies(document.Dependencies, editor);
            editor.SetStatusDate(ReadTime(document.StatusDate) is { } statusDate ? Resolve(statusDate, editor.Work, true) : null);
            editor.SetSchedulingDirection(String.Equals(document.SchedulingDirection, "backward", StringComparison.OrdinalIgnoreCase) ? GanttSchedulingDirection.Backward : GanttSchedulingDirection.Forward);
            editor.Complete();
            return (editor.Build(version), issues.ToImmutable());
        }

        private static GanttDependencyType? ReadType(string? name) => name switch
        {
            null => GanttDependencyType.FinishToStart,
            _ when String.Equals(name, "FS", StringComparison.OrdinalIgnoreCase) => GanttDependencyType.FinishToStart,
            _ when String.Equals(name, "SS", StringComparison.OrdinalIgnoreCase) => GanttDependencyType.StartToStart,
            _ when String.Equals(name, "FF", StringComparison.OrdinalIgnoreCase) => GanttDependencyType.FinishToFinish,
            _ when String.Equals(name, "SF", StringComparison.OrdinalIgnoreCase) => GanttDependencyType.StartToFinish,
            _ => null
        };

        private static GanttLagUnit? ReadUnit(string? name) => name switch
        {
            null => GanttLagUnit.WorkingDays,
            _ when String.Equals(name, "d", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.WorkingDays,
            _ when String.Equals(name, "ed", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.CalendarDays,
            _ when String.Equals(name, "h", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.WorkingHours,
            _ when String.Equals(name, "m", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.WorkingMinutes,
            _ when String.Equals(name, "w", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.WorkingWeeks,
            _ when String.Equals(name, "mo", StringComparison.OrdinalIgnoreCase) => GanttLagUnit.WorkingMonths,
            _ when String.Equals(name, "%", StringComparison.Ordinal) => GanttLagUnit.Percent,
            _ => null
        };

        private static DateTime Resolve(JsonTime time, WorkCalendar work, bool finish)
        {
            return time.DateOnly ? work.Place(DateOnly.FromDateTime(time.Value), finish) : time.Value;
        }

        private static ImmutableArray<GanttWorkingTime>? ReadTimes(IReadOnlyList<GanttJsonWorkingTime?>? items)
        {
            var builder = ImmutableArray.CreateBuilder<GanttWorkingTime>();
            foreach (var item in items ?? [])
            {
                if ((item is null) || (ReadClock(item.Start) is not { } start) || (ReadClock(item.End) is not { } end))
                {
                    return null;
                }

                builder.Add(new GanttWorkingTime(start, end));
            }

            var times = builder.ToImmutable();
            return CalendarRules.TimesProblem(times) is null ? times : null;
        }

        private void ReportGeneral(GanttIssueSeverity severity, GanttIssueKind kind, params string[] arguments) =>
            issues.Add(new GanttIssue(severity, kind, null) { Arguments = [.. arguments] });

        private void ReportTask(GanttIssueSeverity severity, GanttIssueKind kind, string taskId, params string[] arguments) =>
            issues.Add(new GanttIssue(severity, kind, null) { TaskId = taskId, Arguments = [taskId, .. arguments] });

        private void ReportCalendar(GanttIssueSeverity severity, string calendarId, string? taskId = null, string? resourceId = null)
        {
            if ((taskId is null) && (resourceId is null) && !invalidCalendars.Add(calendarId))
            {
                return;
            }

            issues.Add(new GanttIssue(severity, GanttIssueKind.InvalidCalendar, null) { TaskId = taskId, ResourceId = resourceId, Arguments = [calendarId] });
        }

        private void ReportDependency(GanttIssueKind kind, string predecessorId, string successorId) =>
            issues.Add(new GanttIssue(GanttIssueSeverity.Error, kind, null) { Dependency = new GanttDependencyKey(predecessorId, successorId), Arguments = [predecessorId, successorId] });

        private string? Color(string? color)
        {
            if ((color is null) || ColorValues.IsColor(color))
            {
                return color;
            }

            ReportGeneral(GanttIssueSeverity.Warning, GanttIssueKind.InvalidColor, color);
            return null;
        }

        private HashSet<string> ReadResources(IReadOnlyList<GanttJsonResource?>? items, SnapshotEditor editor)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var parents = new List<(string Id, string ParentId)>();
            foreach (var json in items ?? [])
            {
                if (json is null)
                {
                    continue;
                }

                var id = String.IsNullOrEmpty(json.Id) ? GanttIds.Create() : json.Id;
                if (!seen.Add(id))
                {
                    ReportGeneral(GanttIssueSeverity.Error, GanttIssueKind.DuplicateId, id);
                    continue;
                }

                if ((json.Calendar is { } calendarId) && (editor.Calendars.Find(calendarId) is null))
                {
                    ReportCalendar(GanttIssueSeverity.Warning, calendarId, resourceId: id);
                }

                editor.AddResource(new GanttResource { Id = id, Name = json.Name ?? string.Empty, Color = Color(json.Color), CalendarId = json.Calendar, MaxUnits = Units(json.MaxUnits, id, null) }, null);
                if (json.Parent is { } parentId)
                {
                    parents.Add((id, parentId));
                }
            }

            var refused = CyclicParents(parents, seen);
            var accepted = new List<GanttResource>(parents.Count);
            foreach (var (id, parentId) in parents)
            {
                if (!seen.Contains(parentId) || refused.Contains(id))
                {
                    issues.Add(new GanttIssue(GanttIssueSeverity.Error, GanttIssueKind.InvalidResourceParent, null) { ResourceId = id, Arguments = [id, parentId] });
                    continue;
                }

                accepted.Add(editor.FindResource(id)! with { ParentId = parentId });
            }

            editor.ReplaceResources(accepted);
            return seen;
        }

        private static HashSet<string> CyclicParents(List<(string Id, string ParentId)> parents, HashSet<string> seen)
        {
            var next = new Dictionary<string, (string ParentId, int Order)>(StringComparer.Ordinal);
            for (var i = 0; i < parents.Count; i++)
            {
                if (seen.Contains(parents[i].ParentId))
                {
                    next[parents[i].Id] = (parents[i].ParentId, i);
                }
            }

            var refused = new HashSet<string>(StringComparer.Ordinal);
            var done = new HashSet<string>(StringComparer.Ordinal);
            var path = new List<string>();
            var onPath = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (start, _) in parents)
            {
                path.Clear();
                onPath.Clear();
                var cursor = start;
                while (!done.Contains(cursor) && !onPath.ContainsKey(cursor))
                {
                    onPath[cursor] = path.Count;
                    path.Add(cursor);
                    if (!next.TryGetValue(cursor, out var edge))
                    {
                        break;
                    }

                    cursor = edge.ParentId;
                }

                if (onPath.TryGetValue(cursor, out var first) && next.ContainsKey(cursor))
                {
                    var last = path.Skip(first).MaxBy(x => next[x].Order)!;
                    refused.Add(last);
                }

                done.UnionWith(path);
            }

            return refused;
        }

        private int Units(double? value, string resourceId, string? taskId)
        {
            if (value is not { } units)
            {
                return 100;
            }

            if (Double.IsInteger(units) && (units >= 0) && (units <= Int32.MaxValue))
            {
                return (int)units;
            }

            issues.Add(new GanttIssue(GanttIssueSeverity.Error, GanttIssueKind.InvalidUnits, null) { TaskId = taskId, ResourceId = resourceId, Arguments = [resourceId] });
            return 100;
        }

        private (ImmutableArray<GanttCalendar> Calendars, string ProjectId) ReadCalendars(GanttJsonDocument document)
        {
            var list = new List<GanttCalendar>();
            if (document.Calendars is { } items)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in items)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    var id = String.IsNullOrEmpty(item.Id) ? GanttIds.Create() : item.Id;
                    if (!seen.Add(id))
                    {
                        ReportCalendar(GanttIssueSeverity.Error, id);
                        continue;
                    }

                    list.Add(ReadCalendar(item, id));
                }
            }
            else if (document.Calendar is { } single)
            {
                list.Add(ReadCalendar(single, GanttCalendar.Default.Id));
            }

            if (list.Count == 0)
            {
                list.Add(GanttCalendar.Default);
            }

            var original = list.ToDictionary(static x => x.Id, StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                if ((list[i].BaseCalendarId is { } baseId) && (!original.TryGetValue(baseId, out var baseCalendar) || (baseCalendar.BaseCalendarId is not null)))
                {
                    ReportCalendar(GanttIssueSeverity.Error, list[i].Id);
                    list[i] = list[i] with { BaseCalendarId = null };
                }
            }

            for (var i = 0; i < list.Count; i++)
            {
                if ((list[i].BaseCalendarId is null) && (CalendarRules.Problem(list[i], true) is not null))
                {
                    ReportCalendar(GanttIssueSeverity.Error, list[i].Id);
                    list[i] = list[i] with { WorkingTimes = GanttCalendar.Default.WorkingTimes, WeekDays = GanttCalendar.Default.WeekDays };
                }
            }

            var fixedBases = list.ToDictionary(static x => x.Id, StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                if ((list[i].BaseCalendarId is { } baseId) && (CalendarRules.Problem(CalendarRules.Flatten(list[i], fixedBases[baseId]), true) is not null))
                {
                    ReportCalendar(GanttIssueSeverity.Error, list[i].Id);
                    list[i] = list[i] with { WeekDays = [] };
                }
            }

            var projectId = document.ProjectCalendar ?? list[0].Id;
            if (!original.ContainsKey(projectId))
            {
                ReportCalendar(GanttIssueSeverity.Warning, projectId);
                projectId = list[0].Id;
            }

            return ([.. list], projectId);
        }

        private GanttCalendar ReadCalendar(GanttJsonCalendar json, string id)
        {
            var invalid = false;
            var workingTimes = GanttCalendar.Default.WorkingTimes;
            if (json.WorkingTimes is not null)
            {
                if (ReadTimes(json.WorkingTimes) is { } times)
                {
                    workingTimes = times;
                }
                else
                {
                    invalid = true;
                }
            }

            var weekDays = GanttCalendar.Default.WeekDays;
            if (json.WeekDays is { } weekItems)
            {
                var read = new Dictionary<DayOfWeek, GanttCalendarWeekDay>();
                foreach (var item in weekItems)
                {
                    var (day, dayName) = DayNames.FirstOrDefault(x => String.Equals(item?.Day, x.Name, StringComparison.OrdinalIgnoreCase));
                    if ((item is null) || (dayName is null) || read.ContainsKey(day) || (ReadTimes(item.WorkingTimes) is not { } times))
                    {
                        invalid = true;
                        continue;
                    }

                    read[day] = new GanttCalendarWeekDay { Day = day, WorkingTimes = times };
                }

                weekDays = [.. read.Values.OrderBy(static x => x.Day)];
            }
            else if (json.NonWorkingDays is { } names)
            {
                var days = new HashSet<DayOfWeek>();
                foreach (var name in names)
                {
                    foreach (var (day, dayName) in DayNames)
                    {
                        if (String.Equals(name, dayName, StringComparison.OrdinalIgnoreCase))
                        {
                            days.Add(day);
                        }
                    }
                }

                weekDays = [.. days.Order().Select(static x => new GanttCalendarWeekDay { Day = x })];
            }

            if (CalendarRules.Problem(new GanttCalendar { Id = id, WorkingTimes = workingTimes, WeekDays = weekDays, Days = [] }, false) is not null)
            {
                invalid = true;
                workingTimes = GanttCalendar.Default.WorkingTimes;
                weekDays = GanttCalendar.Default.WeekDays;
            }

            var entries = new List<GanttCalendarDay>();
            var dates = new HashSet<DateOnly>();
            foreach (var day in json.Days ?? [])
            {
                if ((day is null) || (ReadDate(day.Date) is not { } date))
                {
                    continue;
                }

                if (!dates.Add(date))
                {
                    invalid = true;
                    continue;
                }

                var kind = day.Kind switch
                {
                    _ when String.Equals(day.Kind, "nonWorking", StringComparison.OrdinalIgnoreCase) => GanttDayKind.NonWorking,
                    _ when String.Equals(day.Kind, "working", StringComparison.OrdinalIgnoreCase) => GanttDayKind.Working,
                    _ => GanttDayKind.Default
                };
                var dayTimes = ReadTimes(day.WorkingTimes);
                if ((dayTimes is null) || ((dayTimes.Value.Length > 0) && (kind != GanttDayKind.Working)))
                {
                    invalid = true;
                    dayTimes = [];
                }

                entries.Add(new GanttCalendarDay { Date = date, Kind = kind, Name = day.Name, Color = Color(day.Color), WorkingTimes = dayTimes.Value });
            }

            if (invalid)
            {
                ReportCalendar(GanttIssueSeverity.Error, id);
            }

            return new GanttCalendar { Id = id, Name = json.Name, BaseCalendarId = String.IsNullOrEmpty(json.Base) ? null : json.Base, WorkingTimes = workingTimes, WeekDays = weekDays, Days = [.. entries] };
        }

        private List<GanttTask> ReadTasks(IReadOnlyList<GanttJsonTask?>? items, HashSet<string> resources, SnapshotEditor editor)
        {
            var order = new List<string>();
            var json = new Dictionary<string, GanttJsonTask>(StringComparer.Ordinal);
            foreach (var item in items ?? [])
            {
                if (item is null)
                {
                    continue;
                }

                var id = String.IsNullOrEmpty(item.Id) ? GanttIds.Create() : item.Id;
                if (!json.TryAdd(id, item))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.DuplicateId, id);
                    continue;
                }

                order.Add(id);
            }

            var parents = FixParents(order, json);
            var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var id in order)
            {
                if (parents[id] is { } parent)
                {
                    if (!children.TryGetValue(parent, out var list))
                    {
                        list = [];
                        children[parent] = list;
                    }

                    list.Add(id);
                }
            }

            var dropped = DropUndated(order, json, children);
            var tasks = new Dictionary<string, GanttTask>(StringComparer.Ordinal);
            foreach (var id in order)
            {
                if (!dropped.Contains(id))
                {
                    tasks[id] = ReadTask(id, json[id], parents[id], children.TryGetValue(id, out var list) && list.Any(x => !dropped.Contains(x)), resources, editor);
                }
            }

            var result = new List<GanttTask>(tasks.Count);
            var stack = new Stack<string>();
            foreach (var id in order.Where(x => !dropped.Contains(x) && (parents[x] is null)).Reverse())
            {
                stack.Push(id);
            }

            while (stack.Count > 0)
            {
                var id = stack.Pop();
                result.Add(tasks[id]);
                if (children.TryGetValue(id, out var list))
                {
                    for (var i = list.Count - 1; i >= 0; i--)
                    {
                        if (!dropped.Contains(list[i]))
                        {
                            stack.Push(list[i]);
                        }
                    }
                }
            }

            return result;
        }

        private Dictionary<string, string?> FixParents(List<string> order, Dictionary<string, GanttJsonTask> json)
        {
            var parents = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var id in order)
            {
                var parent = json[id].Parent;
                if ((parent is not null) && (!json.ContainsKey(parent) || String.Equals(parent, id, StringComparison.Ordinal)))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidParent, id, parent);
                    parent = null;
                }

                parents[id] = parent;
            }

            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var id in order)
            {
                var path = new List<string>();
                var current = id;
                while ((current is not null) && !state.ContainsKey(current))
                {
                    state[current] = 1;
                    path.Add(current);
                    current = parents[current];
                }

                if ((current is not null) && (state[current] == 1))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidParent, current, parents[current] ?? string.Empty);
                    parents[current] = null;
                }

                foreach (var visited in path)
                {
                    state[visited] = 2;
                }
            }

            return parents;
        }

        private HashSet<string> DropUndated(List<string> order, Dictionary<string, GanttJsonTask> json, Dictionary<string, List<string>> children)
        {
            var dropped = new HashSet<string>(StringComparer.Ordinal);
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var id in order)
                {
                    if (dropped.Contains(id) || (children.TryGetValue(id, out var list) && list.Any(x => !dropped.Contains(x))))
                    {
                        continue;
                    }

                    if ((ReadTime(json[id].Start) is null) || (ReadTime(json[id].Finish) is null))
                    {
                        ReportTask(GanttIssueSeverity.Error, GanttIssueKind.MissingDates, id);
                        dropped.Add(id);
                        changed = true;
                    }
                }
            }

            return dropped;
        }

        private GanttTask ReadTask(string id, GanttJsonTask json, string? parent, bool group, HashSet<string> resources, SnapshotEditor editor)
        {
            var kind = String.Equals(json.Kind, "milestone", StringComparison.OrdinalIgnoreCase) ? GanttTaskKind.Milestone : GanttTaskKind.Task;
            if (group && (kind == GanttTaskKind.Milestone))
            {
                ReportTask(GanttIssueSeverity.Error, GanttIssueKind.MilestoneWithChildren, id);
                kind = GanttTaskKind.Task;
            }

            var assigned = new List<GanttAssignment>();
            var entries = json.Assignments is { } items
                ? items.Select(static x => (x?.Resource, x?.Units))
                : (json.Resources ?? []).Select(static x => (x, (double?)null));
            foreach (var (resourceId, units) in entries)
            {
                if (resourceId is null)
                {
                    continue;
                }

                if (!resources.Contains(resourceId) || assigned.Exists(x => String.Equals(x.ResourceId, resourceId, StringComparison.Ordinal)))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidAssignment, id, resourceId);
                    continue;
                }

                assigned.Add(new GanttAssignment(resourceId, Units(units, resourceId, id)));
            }

            var calendarId = json.Calendar;
            var ignore = json.IgnoreResourceCalendars == true;
            if ((calendarId is not null) && (editor.Calendars.Find(calendarId) is null))
            {
                ReportCalendar(GanttIssueSeverity.Warning, calendarId, id);
            }

            var work = editor.WorkOf(new GanttTask { Id = id, Start = default, Finish = default, Assignments = [.. assigned], CalendarId = calendarId, IgnoreResourceCalendars = ignore }, group);

            var milestone = kind == GanttTaskKind.Milestone;
            var start = group || (ReadTime(json.Start) is not { } startTime) ? DateTime.MinValue : Resolve(startTime, work, milestone);
            var finish = group || (ReadTime(json.Finish) is not { } finishTime) ? DateTime.MinValue : Resolve(finishTime, work, true);
            if (!group && ((finish < start) || (milestone && (finish != start))))
            {
                ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidFinish, id);
                finish = start;
            }

            DateTime? deadline = ReadTime(json.Deadline) is { } deadlineTime ? Resolve(deadlineTime, work, true) : null;
            if ((json.Deadline is not null) && (deadline is null))
            {
                ReportTask(GanttIssueSeverity.Warning, GanttIssueKind.InvalidDeadline, id);
            }

            var constraint = ReadConstraint(json.Constraint, work, milestone);
            if ((json.Constraint is not null) && (constraint is null))
            {
                ReportTask(GanttIssueSeverity.Warning, GanttIssueKind.InvalidConstraint, id);
            }

            var progress = 0;
            if (!group && (json.Progress is { } value))
            {
                progress = (int)Math.Clamp(Math.Truncate(Double.IsFinite(value) ? value : 0), 0, 100);
                if (!Double.IsInteger(value) || (value is < 0 or > 100))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidProgress, id);
                }
            }

            return new GanttTask
            {
                Id = id,
                Name = json.Name ?? string.Empty,
                Kind = kind,
                Start = start,
                Finish = finish,
                Deadline = deadline,
                Progress = progress,
                Mode = json.Mode switch
                {
                    _ when String.Equals(json.Mode, "manual", StringComparison.OrdinalIgnoreCase) => GanttTaskMode.Manual,
                    _ when String.Equals(json.Mode, "asSoonAsPossible", StringComparison.OrdinalIgnoreCase) => GanttTaskMode.AsSoonAsPossible,
                    _ when String.Equals(json.Mode, "asLateAsPossible", StringComparison.OrdinalIgnoreCase) => GanttTaskMode.AsLateAsPossible,
                    _ => GanttTaskMode.Auto
                },
                Constraint = constraint,
                ParentId = parent,
                Notes = json.Notes,
                Color = Color(json.Color),
                Assignments = [.. assigned],
                CalendarId = calendarId,
                IgnoreResourceCalendars = ignore,
                Data = ReadData(id, json.Data)
            };
        }

        private static GanttConstraint? ReadConstraint(GanttJsonConstraint? json, WorkCalendar work, bool milestone)
        {
            if ((json is null) || (ReadTime(json.Date) is not { } date))
            {
                return null;
            }

            foreach (var (type, name) in ConstraintNames)
            {
                if (String.Equals(json.Type, name, StringComparison.OrdinalIgnoreCase))
                {
                    return new GanttConstraint(type, Resolve(date, work, ConstraintRules.AtFinish(type, milestone)));
                }
            }

            return null;
        }

        private object? ReadData(string id, JsonElement? data)
        {
            if ((data is not { } element) || (element.ValueKind == JsonValueKind.Null))
            {
                return null;
            }

            if (dataType is null)
            {
                return element;
            }

            try
            {
                return element.Deserialize(dataType) ?? element;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
            {
                ReportTask(GanttIssueSeverity.Warning, GanttIssueKind.UnreadableData, id);
                return element;
            }
        }

        private void ReadDependencies(IReadOnlyList<GanttJsonDependency?>? items, SnapshotEditor editor)
        {
            var parsed = new List<(string Predecessor, string Successor, GanttDependency? Dependency, bool GroupSuccessor, bool LagOutOfRange)>();
            foreach (var json in items ?? [])
            {
                if (json is null)
                {
                    continue;
                }

                var predecessor = json.Predecessor ?? string.Empty;
                var successor = json.Successor ?? string.Empty;
                var type = ReadType(json.Type);
                var unit = ReadUnit(json.Unit);
                if ((editor.Find(predecessor) is null) || (editor.Find(successor) is null) || String.Equals(predecessor, successor, StringComparison.Ordinal) ||
                    IsFamily(editor, predecessor, successor) || (type is not { } knownType) || (unit is not { } knownUnit))
                {
                    parsed.Add((predecessor, successor, null, false, false));
                    continue;
                }

                var lag = ((json.Lag is { } value) && Double.IsFinite(value)) ? value : 0;
                var limit = Dates.MaxLagOf(knownUnit);
                var outOfRange = Math.Abs(lag) > limit;
                var dependency = new GanttDependency { PredecessorId = predecessor, SuccessorId = successor, Type = knownType, Lag = new GanttLag(Math.Clamp(lag, -limit, limit), knownUnit) };
                parsed.Add((predecessor, successor, dependency, editor.IsGroup(successor) && (knownType is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish), outOfRange));
            }

            var guard = editor.CreateCycleGuard(parsed.Where(static x => (x.Dependency is not null) && !x.GroupSuccessor).Select(static x => x.Dependency!));
            var accepted = new HashSet<GanttDependencyKey>();
            foreach (var (predecessor, successor, dependency, groupSuccessor, outOfRange) in parsed)
            {
                if (dependency is null)
                {
                    ReportDependency(GanttIssueKind.InvalidDependency, predecessor, successor);
                    continue;
                }

                if (accepted.Contains(dependency.Key) || accepted.Contains(new GanttDependencyKey(successor, predecessor)))
                {
                    ReportDependency(GanttIssueKind.DuplicateDependency, predecessor, successor);
                    continue;
                }

                if (groupSuccessor)
                {
                    ReportDependency(GanttIssueKind.GroupSuccessor, predecessor, successor);
                    continue;
                }

                if (outOfRange)
                {
                    ReportDependency(GanttIssueKind.LagOutOfRange, predecessor, successor);
                }

                if (!guard.TryAccept(dependency))
                {
                    ReportDependency(GanttIssueKind.Cycle, predecessor, successor);
                    continue;
                }

                accepted.Add(dependency.Key);
                editor.AddCheckedDependency(dependency);
            }
        }

        private static bool IsFamily(SnapshotEditor editor, string first, string second) => IsAncestor(editor, first, second) || IsAncestor(editor, second, first);

        private static bool IsAncestor(SnapshotEditor editor, string ancestor, string id)
        {
            var current = editor.Find(id)?.ParentId;
            while (current is not null)
            {
                if (String.Equals(current, ancestor, StringComparison.Ordinal))
                {
                    return true;
                }

                current = editor.Find(current)?.ParentId;
            }

            return false;
        }
    }
}
