namespace MusselGantt;

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using MusselGantt.Internal;

public sealed class GanttSnapshot
{
    internal GanttSnapshot(
        long version,
        ImmutableArray<GanttTask> tasks,
        ImmutableArray<GanttDependency> dependencies,
        ImmutableArray<GanttResource> resources,
        CalendarIndex calendars,
        DateTime? statusDate)
    {
        Version = version;
        Tasks = tasks;
        Dependencies = dependencies;
        Resources = resources;
        CalendarIndex = calendars;
        StatusDate = statusDate;
    }

    public long Version { get; }

    public ImmutableArray<GanttTask> Tasks { get; }

    public ImmutableArray<GanttDependency> Dependencies { get; }

    public ImmutableArray<GanttResource> Resources { get; }

    public GanttCalendar Calendar => CalendarIndex.Project;

    public ImmutableArray<GanttCalendar> Calendars => CalendarIndex.List;

    public DateTime? StatusDate { get; }

    public ImmutableArray<GanttTask> TopLevel => Index.TopLevel;

    public DateTime? Start => Index.Totals.Start;

    public DateTime? Finish => Index.Totals.Finish;

    public int Progress => Index.Totals.Progress;

    public ImmutableArray<GanttViolation> Violations => Index.Violations;

    internal static GanttSnapshot Empty { get; } = new(0, [], [], [], CalendarIndex.Default, null);

    private static IReadOnlyList<GanttDependency> NoDependencies { get; } = [];

    internal CalendarIndex CalendarIndex { get; }

    internal WorkCalendar Work => CalendarIndex.ProjectWork;

    private Lookup Index => field ??= new Lookup(this);

    public GanttTask? Find(string id) => Index.Rows.TryGetValue(id, out var row) ? Tasks[row] : null;

    public bool Contains(string id) => Index.Rows.ContainsKey(id);

    public GanttTask? GetParent(string id) => (Find(id) is { ParentId: { } parentId }) ? Find(parentId) : null;

    public ImmutableArray<GanttTask> GetChildren(string id) => Index.Children.TryGetValue(id, out var children) ? [.. children] : [];

    public bool HasChildren(string id) => Index.Children.ContainsKey(id);

    public ImmutableArray<GanttTask> GetAncestors(string id)
    {
        var builder = ImmutableArray.CreateBuilder<GanttTask>();
        var current = GetParent(id);
        while ((current is not null) && (builder.Count < Tasks.Length))
        {
            builder.Add(current);
            current = GetParent(current.Id);
        }

        return builder.ToImmutable();
    }

    public ImmutableArray<GanttTask> GetDescendants(string id) =>
        Index.Rows.TryGetValue(id, out var row) ? Tasks.Slice(row + 1, Index.Sizes[row] - 1) : [];

    public int GetLevel(string id) => Index.Rows.TryGetValue(id, out var row) ? Index.Levels[row] : -1;

    public int GetRowNumber(string id) => Index.Rows.TryGetValue(id, out var row) ? row + 1 : 0;

    public string? GetWbsNumber(string id) => Index.Rows.TryGetValue(id, out var row) ? Index.Wbs[row] : null;

    public GanttTask? FindByRowNumber(int number) => (number >= 1) && (number <= Tasks.Length) ? Tasks[number - 1] : null;

    public GanttTask? FindByWbsNumber(string number) => Index.WbsRows.TryGetValue(number, out var row) ? Tasks[row] : null;

    public double GetDuration(string id) => Find(id) is { } task ? DurationOf(task) : 0;

    public TimeSpan GetWorkingTime(string id) => (Find(id) is { Kind: GanttTaskKind.Task } task) ? WorkOf(task).WorkingTime(task.Start, task.Finish) : TimeSpan.Zero;

    public GanttTaskStatus GetStatus(string id) => Find(id)?.Progress switch
    {
        null or 0 => GanttTaskStatus.NotStarted,
        100 => GanttTaskStatus.Completed,
        _ => GanttTaskStatus.InProgress
    };

    public GanttDependency? FindDependency(string predecessorId, string successorId) =>
        Index.Dependencies.GetValueOrDefault(new GanttDependencyKey(predecessorId, successorId));

    public ImmutableArray<GanttDependency> GetPredecessors(string id) => Index.Predecessors.TryGetValue(id, out var list) ? [.. list] : [];

    public ImmutableArray<GanttDependency> GetSuccessors(string id) => Index.Successors.TryGetValue(id, out var list) ? [.. list] : [];

    public ImmutableArray<GanttViolation> GetTaskViolations(string taskId) => Index.ViolationsOf(taskId);

    public GanttScheduleStatus GetScheduleStatus(string taskId, DateTime asOf) =>
        Index.Rows.TryGetValue(taskId, out var row) ? ScheduleAt(row, asOf) : ScheduleRules.OnSchedule;

    public GanttScheduleStatus GetScheduleStatus(DateTime asOf) =>
        (Start is { } start) && (Finish is { } finish) ? ScheduleRules.Schedule(Work, start, finish, Work.Days(start, finish), false, Progress, asOf) : ScheduleRules.OnSchedule;

    public GanttTaskPath GetTaskPath(string taskId) => Index.Rows.TryGetValue(taskId, out var row) ? TaskPaths.Find(this, row) : GanttTaskPath.Empty;

    public GanttCriticalPath GetCriticalPath(int slackLimit, bool multipleCriticalPaths) => CriticalPaths.Find(this, slackLimit, multipleCriticalPaths);

    public ImmutableArray<GanttTask> GetLateTasks(DateTime asOf)
    {
        var builder = ImmutableArray.CreateBuilder<GanttTask>();
        for (var row = 0; row < Tasks.Length; row++)
        {
            if (ScheduleAt(row, asOf).State == GanttScheduleState.Late)
            {
                builder.Add(Tasks[row]);
            }
        }

        return builder.ToImmutable();
    }

    public ImmutableArray<GanttTask> GetMissedDeadlines() => [.. Tasks.Where(x => (x.Deadline is { } deadline) && (WorkOf(x).Compare(x.Finish, deadline) > 0))];

    public GanttBaselineComparison CompareWith(GanttSnapshot baseline) => new(this, baseline);

    public GanttResource? FindResource(string id) => Index.Resources.GetValueOrDefault(id);

    public GanttCalendar? FindCalendar(string id) => CalendarIndex.Find(id);

    public ImmutableArray<GanttResource> GetAssignedResources(string taskId) =>
        Find(taskId) is { } task ? [.. task.Assignments.Select(x => FindResource(x.ResourceId)).OfType<GanttResource>()] : [];

    public ImmutableArray<GanttTask> GetAssignedTasks(string resourceId) => Index.TasksByResource.TryGetValue(resourceId, out var list) ? [.. list] : [];

    public ImmutableArray<GanttResource> GetChildResources(string id) => Index.ChildResources.TryGetValue(id, out var list) ? [.. list] : [];

    public GanttResourceLoad GetResourceLoad(string resourceId, DateTime start, DateTime end) => ResourceLoads.Of(this, resourceId, start, end);

    public ImmutableDictionary<string, GanttTaskColor> GetColors(GanttColorMode mode, int autoLevel, int paletteSize) =>
        GanttColors.Resolve(this, mode, autoLevel, paletteSize);

    public ImmutableDictionary<string, GanttTaskColor> GetResourceColors(int paletteSize) => GanttColors.ResourceColors(this, paletteSize);

    public bool IsWorkingDay(DateOnly date) => Work.IsWorking(date);

    public GanttCalendarDay? GetDay(DateOnly date) => Work.FindDay(date);

    public DateOnly AddWorkingDays(DateOnly date, int days) => Work.Add(date, days);

    public int CountWorkingDays(DateOnly from, DateOnly to) => Work.Count(from, to);

    public DateOnly GetNextWorkingDay(DateOnly date) => Work.Add(date, 1);

    public DateOnly GetPreviousWorkingDay(DateOnly date) => Work.Add(date, -1);

    internal bool IsViolated(GanttDependencyKey key) => Index.IsViolated(key);

    internal int RowOf(string id) => Index.Rows.GetValueOrDefault(id, -1);

    internal IReadOnlyList<GanttDependency> PredecessorsOf(string id) => Index.Predecessors.GetValueOrDefault(id) ?? NoDependencies;

    internal IReadOnlyList<GanttDependency> SuccessorsOf(string id) => Index.Successors.GetValueOrDefault(id) ?? NoDependencies;

    internal int ParentAt(int row) => Index.ParentOf(row);

    internal int SizeAt(int row) => Index.Sizes[row];

    internal int PositionAt(int row) => Index.Positions[row];

    internal int SiblingCountAt(int row) => Index.SiblingCount(row);

    internal int LevelAt(int row) => Index.Levels[row];

    internal double DurationAt(int row) => DurationOf(Tasks[row]);

    internal WorkCalendar WorkOf(GanttTask task) => CalendarIndex.WorkOf(task, HasChildren(task.Id), Index.Resources);

    internal WorkCalendar WorkAt(int row) => Index.RowWorks[row] ??= CalendarIndex.WorkOf(Tasks[row], SizeAt(row) > 1, Index.Resources);

    internal IReadOnlyList<(int Row, int Units)> AssignedRowsOf(string resourceId) => Index.RowsByResource.GetValueOrDefault(resourceId) ?? [];

    internal bool HasChildResources(string id) => Index.ChildResources.ContainsKey(id);

    internal IReadOnlyList<GanttResource> ChildResourcesOf(string id) => Index.ChildResources.GetValueOrDefault(id) ?? [];

    internal WorkCalendar LagWorkOf(GanttTask task) => HasChildren(task.Id) ? Work : CalendarIndex.Of(task.CalendarId);

    internal GanttScheduleStatus ScheduleAt(int row, DateTime asOf)
    {
        var task = Tasks[row];
        return ScheduleRules.Schedule(WorkAt(row), task.Start, task.Finish, DurationOf(task), task.Kind == GanttTaskKind.Milestone, task.Progress, asOf);
    }

    internal GanttSnapshot WithVersion(long version) => new(version, Tasks, Dependencies, Resources, CalendarIndex, StatusDate);

    private double DurationOf(GanttTask task) => ScheduleRules.Duration(WorkOf(task), task);

    private sealed record ProjectTotals(DateTime? Start, DateTime? Finish, int Progress);

    private sealed class Lookup
    {
        private readonly GanttSnapshot snapshot;

        private readonly int[] parents;

        private readonly Dictionary<GanttDependencyKey, int> order = [];

        private readonly ConcurrentDictionary<string, ImmutableArray<GanttViolation>> taskViolations = new(StringComparer.Ordinal);

        private readonly ConcurrentDictionary<GanttDependencyKey, bool> dependencyViolations = new();

        public Lookup(GanttSnapshot snapshot)
        {
            this.snapshot = snapshot;
            var tasks = snapshot.Tasks;
            Rows = new Dictionary<string, int>(tasks.Length, StringComparer.Ordinal);
            Levels = new int[tasks.Length];
            Sizes = new int[tasks.Length];
            Positions = new int[tasks.Length];
            parents = new int[tasks.Length];
            var top = ImmutableArray.CreateBuilder<GanttTask>();
            for (var i = 0; i < tasks.Length; i++)
            {
                var task = tasks[i];
                Rows[task.Id] = i;
                if ((task.ParentId is { } parentId) && Rows.TryGetValue(parentId, out var parent))
                {
                    parents[i] = parent;
                    Levels[i] = Levels[parent] + 1;
                    Add(Children, parentId, task);
                    Positions[i] = Children[parentId].Count;
                }
                else
                {
                    parents[i] = -1;
                    top.Add(task);
                    Positions[i] = top.Count;
                }
            }

            for (var i = tasks.Length - 1; i >= 0; i--)
            {
                Sizes[i]++;
                if (parents[i] >= 0)
                {
                    Sizes[parents[i]] += Sizes[i];
                }
            }

            TopLevel = top.ToImmutable();
            foreach (var dependency in snapshot.Dependencies)
            {
                order[dependency.Key] = order.Count;
                Dependencies[dependency.Key] = dependency;
                Add(Predecessors, dependency.SuccessorId, dependency);
                Add(Successors, dependency.PredecessorId, dependency);
            }

            foreach (var resource in snapshot.Resources)
            {
                Resources[resource.Id] = resource;
            }
        }

        public Dictionary<string, int> Rows { get; }

        public int[] Levels { get; }

        public int[] Sizes { get; }

        public int[] Positions { get; }

        public Dictionary<string, List<GanttTask>> Children { get; } = new(StringComparer.Ordinal);

        public ImmutableArray<GanttTask> TopLevel { get; }

        public Dictionary<GanttDependencyKey, GanttDependency> Dependencies { get; } = [];

        public Dictionary<string, List<GanttDependency>> Predecessors { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, List<GanttDependency>> Successors { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, GanttResource> Resources { get; } = new(StringComparer.Ordinal);

        public string[] Wbs => field ??= BuildWbs();

        public Dictionary<string, int> WbsRows => field ??= BuildWbsRows();

        public Dictionary<string, List<GanttTask>> TasksByResource => field ??= BuildTasksByResource();

        public Dictionary<string, List<(int Row, int Units)>> RowsByResource => field ??= BuildRowsByResource();

        public Dictionary<string, List<GanttResource>> ChildResources => field ??= BuildChildResources();

        public WorkCalendar?[] RowWorks => field ??= new WorkCalendar?[snapshot.Tasks.Length];

        public ProjectTotals Totals => field ??= BuildTotals();

        public ImmutableArray<GanttViolation> Violations
        {
            get
            {
                if (field.IsDefault)
                {
                    field = BuildViolations();
                }

                return field;
            }
        }

        private static void Add<TKey, TValue>(Dictionary<TKey, List<TValue>> map, TKey key, TValue value)
            where TKey : notnull
        {
            if (!map.TryGetValue(key, out var list))
            {
                list = [];
                map[key] = list;
            }

            list.Add(value);
        }

        public ImmutableArray<GanttViolation> ViolationsOf(string taskId) =>
            Rows.TryGetValue(taskId, out var row) && IsLeaf(row)
                ? taskViolations.GetOrAdd(taskId, static (_, state) => state.Lookup.BuildTaskViolations(state.Row), (Lookup: this, Row: row))
                : [];

        public bool IsViolated(GanttDependencyKey key) =>
            dependencyViolations.GetOrAdd(key, static (dependencyKey, lookup) => lookup.BuildIsViolated(dependencyKey), this);

        public int SiblingCount(int row) => parents[row] >= 0 ? Children[snapshot.Tasks[parents[row]].Id].Count : TopLevel.Length;

        public int ParentOf(int row) => parents[row];

        private bool IsLeaf(int row) => Sizes[row] == 1;

        private string[] BuildWbs()
        {
            var tasks = snapshot.Tasks;
            var numbers = new string[tasks.Length];
            var counters = new List<int>();
            var builder = new StringBuilder();
            for (var i = 0; i < tasks.Length; i++)
            {
                var level = Levels[i];
                if (counters.Count > level + 1)
                {
                    counters.RemoveRange(level + 1, counters.Count - level - 1);
                }

                while (counters.Count < level + 1)
                {
                    counters.Add(0);
                }

                counters[level]++;
                builder.Clear();
                for (var j = 0; j <= level; j++)
                {
                    if (j > 0)
                    {
                        builder.Append('.');
                    }

                    builder.Append(counters[j].ToString(CultureInfo.InvariantCulture));
                }

                numbers[i] = builder.ToString();
            }

            return numbers;
        }

        private Dictionary<string, int> BuildWbsRows()
        {
            var rows = new Dictionary<string, int>(Wbs.Length, StringComparer.Ordinal);
            for (var i = 0; i < Wbs.Length; i++)
            {
                rows[Wbs[i]] = i;
            }

            return rows;
        }

        private Dictionary<string, List<GanttTask>> BuildTasksByResource()
        {
            var map = new Dictionary<string, List<GanttTask>>(StringComparer.Ordinal);
            foreach (var task in snapshot.Tasks)
            {
                foreach (var assignment in task.Assignments)
                {
                    Add(map, assignment.ResourceId, task);
                }
            }

            return map;
        }

        private Dictionary<string, List<(int Row, int Units)>> BuildRowsByResource()
        {
            var map = new Dictionary<string, List<(int Row, int Units)>>(StringComparer.Ordinal);
            for (var row = 0; row < snapshot.Tasks.Length; row++)
            {
                if (!IsLeaf(row))
                {
                    continue;
                }

                foreach (var assignment in snapshot.Tasks[row].Assignments)
                {
                    Add(map, assignment.ResourceId, (row, assignment.Units));
                }
            }

            return map;
        }

        private Dictionary<string, List<GanttResource>> BuildChildResources()
        {
            var map = new Dictionary<string, List<GanttResource>>(StringComparer.Ordinal);
            foreach (var resource in snapshot.Resources)
            {
                if (resource.ParentId is { } parentId)
                {
                    Add(map, parentId, resource);
                }
            }

            return map;
        }

        private ProjectTotals BuildTotals()
        {
            DateTime? start = null;
            DateTime? finish = null;
            var leaves = new List<(double Duration, int Progress)>();
            for (var i = 0; i < snapshot.Tasks.Length; i++)
            {
                if (!IsLeaf(i))
                {
                    continue;
                }

                var task = snapshot.Tasks[i];
                start = (start is { } earliest) && (earliest <= task.Start) ? earliest : task.Start;
                finish = (finish is { } latest) && (latest >= task.Finish) ? latest : task.Finish;
                leaves.Add((snapshot.DurationOf(task), task.Progress));
            }

            return new ProjectTotals(start, finish, ScheduleRules.Progress(leaves));
        }

        private ImmutableArray<GanttViolation> BuildViolations()
        {
            var builder = ImmutableArray.CreateBuilder<GanttViolation>();
            foreach (var dependency in snapshot.Dependencies)
            {
                if (!Rows.TryGetValue(dependency.SuccessorId, out var successorRow))
                {
                    continue;
                }

                for (var row = successorRow; row < successorRow + Sizes[successorRow]; row++)
                {
                    if (IsLeaf(row) && (Check(dependency, row) is { } violation))
                    {
                        builder.Add(violation);
                    }
                }
            }

            for (var row = 0; row < snapshot.Tasks.Length; row++)
            {
                if (IsLeaf(row) && (ConstraintRules.Check(snapshot.WorkAt(row), snapshot.Tasks[row]) is { } violation))
                {
                    builder.Add(violation);
                }
            }

            return builder.ToImmutable();
        }

        private ImmutableArray<GanttViolation> BuildTaskViolations(int row)
        {
            var found = new List<GanttViolation>();
            for (var node = row; node >= 0; node = parents[node])
            {
                if (!Predecessors.TryGetValue(snapshot.Tasks[node].Id, out var list))
                {
                    continue;
                }

                foreach (var dependency in list)
                {
                    if (Check(dependency, row) is { } violation)
                    {
                        found.Add(violation);
                    }
                }
            }

            if (found.Count > 1)
            {
                found.Sort((x, y) => order[x.Dependency!.Key].CompareTo(order[y.Dependency!.Key]));
            }

            if (ConstraintRules.Check(snapshot.WorkAt(row), snapshot.Tasks[row]) is { } constraint)
            {
                found.Add(constraint);
            }

            return [.. found];
        }

        private bool BuildIsViolated(GanttDependencyKey key)
        {
            if (!Dependencies.TryGetValue(key, out var dependency) || !Rows.TryGetValue(key.SuccessorId, out var successorRow))
            {
                return false;
            }

            for (var row = successorRow; row < successorRow + Sizes[successorRow]; row++)
            {
                if (IsLeaf(row) && (Check(dependency, row) is not null))
                {
                    return true;
                }
            }

            return false;
        }

        private GanttViolation? Check(GanttDependency dependency, int row)
        {
            if (!Rows.TryGetValue(dependency.PredecessorId, out var predecessorRow))
            {
                return null;
            }

            var task = snapshot.Tasks[row];
            try
            {
                var work = snapshot.WorkAt(row);
                var (end, bound) = ScheduleRules.Bound(snapshot.LagWorkOf(task), work, dependency, snapshot.Tasks[predecessorRow], task);
                var actual = end == GanttTaskEnd.Start ? task.Start : task.Finish;
                return work.Compare(actual, bound) < 0 ? new GanttViolation(task.Id, end, bound, dependency, null) : null;
            }
            catch (GanttException)
            {
                return new GanttViolation(task.Id, GanttTaskEnd.Start, DateTime.MaxValue, dependency, null);
            }
        }
    }
}
