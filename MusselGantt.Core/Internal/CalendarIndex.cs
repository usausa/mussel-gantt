namespace MusselGantt.Internal;

using System.Collections.Concurrent;
using System.Collections.Immutable;

internal sealed class CalendarIndex
{
    private const int WeeksPerMonth = 4;

    private readonly Dictionary<string, GanttCalendar> calendars;

    private readonly Dictionary<string, WorkCalendar> works;

    private readonly ConcurrentDictionary<string, WorkCalendar> overlaps = new(StringComparer.Ordinal);

    public CalendarIndex(ImmutableArray<GanttCalendar> list, string projectId, CalendarIndex? previous = null)
    {
        List = list;
        ProjectId = projectId;
        calendars = new Dictionary<string, GanttCalendar>(list.Length, StringComparer.Ordinal);
        foreach (var calendar in list)
        {
            calendars[calendar.Id] = calendar;
        }

        works = new Dictionary<string, WorkCalendar>(list.Length, StringComparer.Ordinal);
        foreach (var calendar in list)
        {
            var baseCalendar = calendar.BaseCalendarId is { } baseId ? calendars.GetValueOrDefault(baseId) : null;
            works[calendar.Id] = previous?.Reused(calendar, baseCalendar) ?? WorkCalendar.For(CalendarRules.Flatten(calendar, baseCalendar));
        }

        if (previous is not null)
        {
            foreach (var (key, work) in previous.overlaps)
            {
                if (key.Split('\n').All(x => works.TryGetValue(x, out var now) && previous.works.TryGetValue(x, out var was) && now.SameSchedule(was)))
                {
                    overlaps[key] = work;
                }
            }
        }

        Project = calendars[projectId];
        ProjectWork = works[projectId];
    }

    public static CalendarIndex Default { get; } = new([GanttCalendar.Default], GanttCalendar.Default.Id);

    public ImmutableArray<GanttCalendar> List { get; }

    public string ProjectId { get; }

    public GanttCalendar Project { get; }

    public WorkCalendar ProjectWork { get; }

    public GanttCalendar? Find(string id) => calendars.GetValueOrDefault(id);

    public bool Contains(string? id) => (id is not null) && calendars.ContainsKey(id);

    public WorkCalendar Of(string? id) => (id is not null) && works.TryGetValue(id, out var work) ? work : ProjectWork;

    public GanttLag LagOf(GanttLag lag, WorkCalendar predecessorWork, GanttTask predecessor) => lag.Unit switch
    {
        GanttLagUnit.WorkingWeeks => new GanttLag(lag.Value * ProjectWork.DaysPerWeek),
        GanttLagUnit.WorkingMonths => new GanttLag(lag.Value * WeeksPerMonth * ProjectWork.DaysPerWeek),
        GanttLagUnit.Percent => PercentOf(lag, ScheduleRules.Duration(predecessorWork, predecessor)),
        _ => lag
    };

    public static GanttLag PercentOf(GanttLag lag, double duration) => new(lag.Value * duration / 100);

    public WorkCalendar WorkOf(GanttTask task, bool group, IReadOnlyDictionary<string, GanttResource> resources)
    {
        if (group)
        {
            return ProjectWork;
        }

        var own = Resolve(task.CalendarId);
        if (task.IgnoreResourceCalendars || task.Assignments.IsDefaultOrEmpty)
        {
            return works[own];
        }

        List<string>? others = null;
        foreach (var assignment in task.Assignments)
        {
            if (!resources.TryGetValue(assignment.ResourceId, out var resource))
            {
                continue;
            }

            var id = Resolve(resource.CalendarId);
            if (String.Equals(id, own, StringComparison.Ordinal))
            {
                return works[own];
            }

            others ??= [];
            if (!others.Contains(id, StringComparer.Ordinal))
            {
                others.Add(id);
            }
        }

        if (others is null)
        {
            return works[own];
        }

        others.Sort(StringComparer.Ordinal);
        var key = String.Concat(own, "\n", String.Join('\n', others));
        return overlaps.GetOrAdd(key, _ => Overlap(own, others));
    }

    private WorkCalendar? Reused(GanttCalendar calendar, GanttCalendar? baseCalendar)
    {
        if (!calendars.TryGetValue(calendar.Id, out var was) || !SnapshotContent.Same(was, calendar))
        {
            return null;
        }

        var wasBase = was.BaseCalendarId is { } baseId ? calendars.GetValueOrDefault(baseId) : null;
        if ((wasBase is null) ? (baseCalendar is not null) : ((baseCalendar is null) || !SnapshotContent.Same(wasBase, baseCalendar)))
        {
            return null;
        }

        return works[calendar.Id];
    }

    private string Resolve(string? id) => (id is not null) && calendars.ContainsKey(id) ? id : ProjectId;

    private WorkCalendar Overlap(string own, IEnumerable<string> others)
    {
        var ownWork = works[own];
        var calendar = CalendarRules.Overlap(ownWork, [.. others.Select(x => works[x])]);
        return calendar is null ? ownWork : WorkCalendar.For(calendar);
    }
}
