namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

internal static class GanttJsonFormat
{
    public const string FormatName = "mussel-gantt";

    public const int CurrentVersion = 3;

    private const string DateFormat = "yyyy-MM-dd";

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

    private static DateOnly? ReadDate(string? text) =>
        (text is not null) && DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static GanttJsonDocument ToDocument(GanttSnapshot snapshot, JsonTypeInfo? dataType) => new()
    {
        Format = FormatName,
        Version = CurrentVersion,
        Tasks = [.. snapshot.Tasks.Select(x => ToJson(x, snapshot.HasChildren(x.Id), dataType))],
        Dependencies = [.. snapshot.Dependencies.Select(ToJson)],
        Resources = [.. snapshot.Resources.Select(static x => new GanttJsonResource { Id = x.Id, Name = String.IsNullOrEmpty(x.Name) ? null : x.Name, Color = x.Color })],
        Calendar = ToJson(snapshot.Calendar),
        StatusDate = snapshot.StatusDate is { } statusDate ? FormatDate(statusDate) : null
    };

    private static GanttJsonTask ToJson(GanttTask task, bool group, JsonTypeInfo? dataType) => new()
    {
        Id = task.Id,
        Name = String.IsNullOrEmpty(task.Name) ? null : task.Name,
        Kind = task.Kind == GanttTaskKind.Milestone ? "milestone" : null,
        Start = group ? null : FormatDate(task.Start),
        Finish = group ? null : FormatDate(task.Finish),
        Deadline = task.Deadline is { } deadline ? FormatDate(deadline) : null,
        Progress = group || (task.Progress == 0) ? null : task.Progress,
        Mode = task.Mode switch
        {
            GanttTaskMode.Manual => "manual",
            GanttTaskMode.AsSoonAsPossible => "asSoonAsPossible",
            _ => null
        },
        Constraint = task.Constraint is { } constraint ? new GanttJsonConstraint { Type = ConstraintNames.First(x => x.Type == constraint.Type).Name, Date = FormatDate(constraint.Date) } : null,
        Parent = task.ParentId,
        Notes = String.IsNullOrEmpty(task.Notes) ? null : task.Notes,
        Color = task.Color,
        Resources = task.ResourceIds.IsEmpty ? null : [.. task.ResourceIds],
        Data = WriteData(task, dataType)
    };

    private static GanttJsonDependency ToJson(GanttDependency dependency) => new()
    {
        Predecessor = dependency.PredecessorId,
        Successor = dependency.SuccessorId,
        Type = dependency.Type == GanttDependencyType.FinishToStart ? null : TextFormats.TypeName(dependency.Type),
        Lag = dependency.Lag.Value == 0 ? null : dependency.Lag.Value,
        Unit = dependency.Lag.Unit == GanttLagUnit.CalendarDays ? "ed" : null
    };

    private static GanttJsonCalendar? ToJson(GanttCalendar calendar)
    {
        var defaultDays = calendar.NonWorkingDays.ToHashSet().SetEquals(GanttCalendar.Default.NonWorkingDays);
        if (defaultDays && calendar.Days.IsEmpty)
        {
            return null;
        }

        return new GanttJsonCalendar
        {
            NonWorkingDays = defaultDays ? null : [.. calendar.NonWorkingDays.Distinct().Order().Select(static x => DayNames.First(y => y.Day == x).Name)],
            Days = calendar.Days.IsEmpty ? null : [.. calendar.Days.OrderBy(static x => x.Date).Select(ToJson)]
        };
    }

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
        Color = day.Color
    };

    private static JsonElement? WriteData(GanttTask task, JsonTypeInfo? dataType) => task.Data switch
    {
        null => null,
        JsonElement json => json,
        var data when (dataType is not null) && dataType.Type.IsInstanceOfType(data) => JsonSerializer.SerializeToElement(data, dataType),
        _ => throw new GanttException($"The data of the task '{task.Id}' has no data type.")
    };

    private sealed class Reader(JsonTypeInfo? dataType)
    {
        private readonly ImmutableArray<GanttIssue>.Builder issues = ImmutableArray.CreateBuilder<GanttIssue>();

        public (GanttSnapshot Snapshot, ImmutableArray<GanttIssue> Issues) Read(GanttJsonDocument document, long version)
        {
            var editor = new SnapshotEditor(GanttSnapshot.Empty, dataType) { Patching = true };
            var resources = ReadResources(document.Resources, editor);
            editor.SetCalendar(ReadCalendar(document.Calendar));
            var tasks = ReadTasks(document.Tasks, resources);
            foreach (var task in tasks)
            {
                editor.AddTask(task, null);
            }

            ReadDependencies(document.Dependencies, editor);
            editor.SetStatusDate(ReadDate(document.StatusDate));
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
            _ => null
        };

        private void ReportGeneral(GanttIssueSeverity severity, GanttIssueKind kind, params string[] arguments) =>
            issues.Add(new GanttIssue(severity, kind, null) { Arguments = [.. arguments] });

        private void ReportTask(GanttIssueSeverity severity, GanttIssueKind kind, string taskId, params string[] arguments) =>
            issues.Add(new GanttIssue(severity, kind, null) { TaskId = taskId, Arguments = [taskId, .. arguments] });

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

                editor.AddResource(new GanttResource { Id = id, Name = json.Name ?? string.Empty, Color = Color(json.Color) }, null);
            }

            return seen;
        }

        private GanttCalendar ReadCalendar(GanttJsonCalendar? json)
        {
            if (json is null)
            {
                return GanttCalendar.Default;
            }

            var nonWorking = GanttCalendar.Default.NonWorkingDays;
            var invalid = false;
            if (json.NonWorkingDays is { } names)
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

                if (days.Count >= 7)
                {
                    invalid = true;
                }
                else
                {
                    nonWorking = [.. days.Order()];
                }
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
                entries.Add(new GanttCalendarDay { Date = date, Kind = kind, Name = day.Name, Color = Color(day.Color) });
            }

            if (invalid)
            {
                ReportGeneral(GanttIssueSeverity.Error, GanttIssueKind.InvalidCalendar);
            }

            return new GanttCalendar { NonWorkingDays = nonWorking, Days = [.. entries] };
        }

        private List<GanttTask> ReadTasks(IReadOnlyList<GanttJsonTask?>? items, HashSet<string> resources)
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
                    tasks[id] = ReadTask(id, json[id], parents[id], children.TryGetValue(id, out var list) && list.Any(x => !dropped.Contains(x)), resources);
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

                    if ((ReadDate(json[id].Start) is null) || (ReadDate(json[id].Finish) is null))
                    {
                        ReportTask(GanttIssueSeverity.Error, GanttIssueKind.MissingDates, id);
                        dropped.Add(id);
                        changed = true;
                    }
                }
            }

            return dropped;
        }

        private GanttTask ReadTask(string id, GanttJsonTask json, string? parent, bool group, HashSet<string> resources)
        {
            var kind = String.Equals(json.Kind, "milestone", StringComparison.OrdinalIgnoreCase) ? GanttTaskKind.Milestone : GanttTaskKind.Task;
            if (group && (kind == GanttTaskKind.Milestone))
            {
                ReportTask(GanttIssueSeverity.Error, GanttIssueKind.MilestoneWithChildren, id);
                kind = GanttTaskKind.Task;
            }

            var start = group ? DateOnly.MinValue : ReadDate(json.Start) ?? DateOnly.MinValue;
            var finish = group ? DateOnly.MinValue : ReadDate(json.Finish) ?? DateOnly.MinValue;
            if (!group && ((finish < start) || ((kind == GanttTaskKind.Milestone) && (finish != start))))
            {
                ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidFinish, id);
                finish = start;
            }

            var deadline = ReadDate(json.Deadline);
            if ((json.Deadline is not null) && (deadline is null))
            {
                ReportTask(GanttIssueSeverity.Warning, GanttIssueKind.InvalidDeadline, id);
            }

            var constraint = ReadConstraint(json.Constraint);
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

            var assigned = new List<string>();
            foreach (var resourceId in json.Resources ?? [])
            {
                if (resourceId is null)
                {
                    continue;
                }

                if (!resources.Contains(resourceId) || assigned.Contains(resourceId, StringComparer.Ordinal))
                {
                    ReportTask(GanttIssueSeverity.Error, GanttIssueKind.InvalidAssignment, id, resourceId);
                    continue;
                }

                assigned.Add(resourceId);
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
                    _ => GanttTaskMode.Auto
                },
                Constraint = constraint,
                ParentId = parent,
                Notes = json.Notes,
                Color = Color(json.Color),
                ResourceIds = [.. assigned],
                Data = ReadData(id, json.Data)
            };
        }

        private static GanttConstraint? ReadConstraint(GanttJsonConstraint? json)
        {
            if ((json is null) || (ReadDate(json.Date) is not { } date))
            {
                return null;
            }

            foreach (var (type, name) in ConstraintNames)
            {
                if (String.Equals(json.Type, name, StringComparison.OrdinalIgnoreCase))
                {
                    return new GanttConstraint(type, date);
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

                var lag = Math.Truncate(((json.Lag is { } value) && Double.IsFinite(value)) ? value : 0);
                var outOfRange = lag is < -Dates.MaxLag or > Dates.MaxLag;
                var dependency = new GanttDependency { PredecessorId = predecessor, SuccessorId = successor, Type = knownType, Lag = new GanttLag((int)Math.Clamp(lag, -Dates.MaxLag, Dates.MaxLag), knownUnit) };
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
