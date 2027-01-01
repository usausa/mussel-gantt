namespace MusselGantt;

using System.Collections.Immutable;
using System.Text;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly object TotalKey = new();

    private static readonly object EmptyKey = new();

    private static readonly object UnassignedKey = new();

    private static readonly object ResourceKey = new();

    private readonly Dictionary<object, TableRowData> rowVariants = [];

    private readonly Dictionary<string, bool> overallocations = new(StringComparer.Ordinal);

    private object? overallocationsKey;

    private static readonly TableRowData EmptyRowData = new(RowKind.Empty, null, 0, false, string.Empty) { Permissions = GanttTaskPermissions.All };

    private TableRowData? previousTotalRow;

    private IReadOnlyList<string> headerTexts = [];

    private object? headerTextsKey;

    private RenderFragment TableHead => builder =>
    {
        var key = (viewColumns, Gantt.EffectiveOptions, uiCulture.Name);
        if (!Equals(key, headerTextsKey))
        {
            headerTextsKey = key;
            headerTexts = [.. viewColumns.Shown.Select(HeaderText)];
        }

        builder.OpenComponent<GanttTableHead>(0);
        builder.AddComponentParameter(1, nameof(GanttTableHead.Columns), viewColumns);
        builder.AddComponentParameter(2, nameof(GanttTableHead.Texts), headerTexts);
        builder.AddComponentParameter(3, nameof(GanttTableHead.SortBy), sort is null ? null : sortBy);
        builder.AddComponentParameter(4, nameof(GanttTableHead.SortMode), sortMode);
        builder.CloseComponent();
    };

    private RenderFragment TableRows => builder =>
    {
        foreach (var block in blocks.Items)
        {
            var place = block.PlaceAt(RowTop(block.First));
            builder.OpenElement(0, "div");
            builder.SetKey(block.Key);
            builder.AddAttribute(1, "class", "mussel-gantt-block");
            builder.AddAttribute(2, "style", place.Style);
            builder.OpenComponent<GanttTableBlock>(3);
            builder.AddComponentParameter(4, nameof(GanttTableBlock.Items), TableItems(block));
            builder.CloseComponent();
            builder.CloseElement();
        }
    };

    private object KeyOf(int index) => layout[index] switch
    {
        RowLayout.TotalRow => TotalKey,
        RowLayout.EmptyRow => EmptyKey,
        RowLayout.UnassignedRow => UnassignedKey,
        RowLayout.ResourceRow => (ResourceKey, snapshot.Resources[layout.ResourceAt(index)].Id),
        RowLayout.GroupRow => (HeadingKey, layout.GroupAt(index)!.Name),
        var row when layout.ByResource => (ResourceIdAt(index), snapshot.Tasks[row].Id),
        var row => snapshot.Tasks[row].Id
    };

    private string ResourceIdAt(int index) => layout.ResourceAt(index) is >= 0 and var resource ? snapshot.Resources[resource].Id : string.Empty;

    private int RowTop(int index) => layout.Top(index) * RowHeight;

    private int RowSpan(int index) => layout.UnitsAt(index) * RowHeight;

    private object StampFor<TKey, TInputs, TContent>(RowBlock block, KeptContents<TKey, TInputs, TContent> contents, bool everyVersion)
        where TKey : notnull
        where TInputs : struct, IEquatable<TInputs>
        where TContent : class =>
        layout.ByResource ? new object() : everyVersion || ((block.First == 0) && layout.Options.Total) || layout.HasGroup(block.First, block.Last) ? contents.Latest : contents.Stamp;

    private bool AsksEveryVersion => (TaskPermissions is not null) || (TaskClass is not null) || showCriticalPath || viewColumns.HasSlack;

    private TableRowItem[] TableItems(RowBlock block)
    {
        var key = new TableKey(block.Rows, StampFor(block, tableRows, AsksEveryVersion), snapshot.Index.Rows, layout.Options, viewColumns);
        if (block.Table.Has(key))
        {
            return block.Table.Value!;
        }

        var items = new TableRowItem[block.Count];
        for (var i = 0; i < items.Length; i++)
        {
            var index = block.First + i;
            var data = TableRow(index);
            items[i] = new TableRowItem(data, HeadOf(index, data), viewColumns, KeyOf(index));
        }

        return block.Table.Set(key, BlockItems.Merge(block.Table.Value, items));
    }

    private RowHead HeadOf(int index, TableRowData data)
    {
        var height = layout.UnitsAt(index) is > 1 and var units ? units * RowHeight : 0;
        if (data.Task is not { } task)
        {
            var expanded = data.Kind switch
            {
                RowKind.Resource => !collapsedResources.Contains(data.ResourceId!),
                RowKind.Heading => !collapsedGroups.Contains(data.Heading!),
                _ => true
            };
            return new RowHead(index, height, expanded, data.Kind == RowKind.Total ? "0" : string.Empty, string.Empty, 0, 0);
        }

        var row = layout[index];
        var (position, size) = layout.GroupAt(index) is { } group ? (index - group.Index, group.Rows.Length) : (snapshot.PositionAt(row), snapshot.SiblingCountAt(row));
        return new RowHead(index, height, !collapsed.Contains(task.Id), NumberText(task), PredecessorsText(task), position, size);
    }

    private string NumberText(GanttTask task) => TextFormats.Number(snapshot, task.Id, TaskNumbers);

    private string PredecessorsText(GanttTask task) => TextFormats.Predecessors(snapshot, task.Id, TaskNumbers, language);

    internal string HeaderText(GanttColumn column) =>
        column.Header ?? (column.Kind == GanttColumnKind.Custom ? column.Id : Gantt.EffectiveOptions.ColumnName(column.Kind, uiCulture));

    private static string FirstLine(string? text)
    {
        if (String.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var end = text.AsSpan().IndexOfAny('\r', '\n');
        return end < 0 ? text : text[..end];
    }

    private TableRowData TableRow(int index)
    {
        var row = layout[index];
        if (row == RowLayout.EmptyRow)
        {
            return EmptyRowData;
        }

        if (row == RowLayout.TotalRow)
        {
            if (totalRow is null)
            {
                var created = CreateTotalRow();
                totalRow = (previousTotalRow is { } previous) && previous.Equals(created) ? previous : created;
                previousTotalRow = totalRow;
            }

            return totalRow;
        }

        if (row == RowLayout.GroupRow)
        {
            return HeadingRow(index);
        }

        if (row < 0)
        {
            return ResourceTableRow(index);
        }

        var data = TaskTableRow(row);
        return layout.ByResource ? Variant(KeyOf(index), data with { Level = layout.LevelAt(index), ResourceId = ResourceIdAt(index) }) : data;
    }

    private TableRowData TaskTableRow(int row)
    {
        var task = snapshot.Tasks[row];
        if (tableRows.TryGet(task.Id, out var data))
        {
            return data;
        }

        var numbered = (filtered is not null) || ((snapshot.SizeAt(row) == 1) && !snapshot.GetTaskViolations(task.Id).IsEmpty);
        var inputs = InputsOf(task, row) with { Rows = numbered ? snapshot.Index.Rows : null };
        return tableRows.TryKeep(task.Id, inputs, out data) ? data : tableRows.Add(task.Id, inputs, CreateTableRow(task, row, inputs));
    }

    private TableRowData Variant(object key, TableRowData created)
    {
        if (rowVariants.TryGetValue(key, out var cached) && cached.Equals(created))
        {
            return cached;
        }

        if (rowVariants.Count > (4 * layout.Count) + RowBlocks.Size)
        {
            rowVariants.Clear();
        }

        rowVariants[key] = created;
        return created;
    }

    private TableRowData ResourceTableRow(int index)
    {
        var resourceIndex = layout.ResourceAt(index);
        if (resourceIndex < 0)
        {
            return Variant(UnassignedKey, new TableRowData(RowKind.Unassigned, null, layout.LevelAt(index), true, Gantt.EffectiveOptions.UnassignedRowName(uiCulture)) { ResourceId = string.Empty });
        }

        var resource = snapshot.Resources[resourceIndex];
        return Variant(KeyOf(index), new TableRowData(RowKind.Resource, null, layout.LevelAt(index), true, resource.Name)
        {
            Toggle = layout.IsParentAt(index),
            ResourceId = resource.Id,
            Overallocated = OverallocatedInView(resource.Id),
            Color = ResourceColor(resource.Id)
        });
    }

    private string? ResourceColor(string resourceId) => ColorValue(colors.Resources[resourceId]);

    private bool OverallocatedInView(string resourceId)
    {
        var key = (snapshot, Axis, FirstDay, LastDay);
        if (!Equals(key, overallocationsKey))
        {
            overallocationsKey = key;
            overallocations.Clear();
        }

        if (!overallocations.TryGetValue(resourceId, out var over))
        {
            over = OverallocatedIn(resourceId, FirstDay, LastDay);
            overallocations[resourceId] = over;
        }

        return over;
    }

    private bool OverallocatedIn(string resourceId, int firstDay, int lastDay)
    {
        var start = Axis.FirstDateAt(firstDay).ToDateTime(TimeOnly.MinValue);
        var end = Dates.DayAfter(Axis.LastDateAt(lastDay));
        return snapshot.GetResourceLoad(resourceId, start, end).Overallocated;
    }

    private TableRowData CreateTableRow(GanttTask task, int row, TaskInputs inputs)
    {
        var group = snapshot.SizeAt(row) > 1;
        var violations = group ? [] : snapshot.GetTaskViolations(task.Id);
        var compared = viewColumns.HasBaseline ? ComparisonOf() : null;
        var baseline = compared?.GetBaseline(task.Id);
        var variance = compared?.GetVariance(task.Id);
        var constraint = group ? null : task.Constraint;
        var milestone = task.Kind == GanttTaskKind.Milestone;
        var startDay = Dates.StartDay(task);
        var finishDay = Dates.FinishDay(task);
        var deadlineDay = task.Deadline is { } due ? Dates.EndDay(due) : (DateOnly?)null;
        var constraintDay = constraint is { } fixedDate ? Dates.ConstraintDay(fixedDate, milestone) : (DateOnly?)null;
        var constraintEnd = constraint is { } typed ? ConstraintRules.AtFinish(typed.Type, milestone) : milestone;
        return new TableRowData(RowKind.Task, task, Grouped ? 1 : snapshot.LevelAt(row), group, task.Name)
        {
            Toggle = group && layout.CanToggle(row),
            Duration = DurationText(snapshot.DurationAt(row), snapshot.WorkAt(row).WorkingTime(task.Start, task.Finish)),
            Start = DateTimeText(task.Start, milestone),
            Finish = DateTimeText(task.Finish, true),
            Resources = TextFormats.Resources(snapshot, task, language),
            Progress = task.Progress,
            Mode = task.Mode,
            Notes = FirstLine(task.Notes),
            NotesText = task.Notes ?? string.Empty,
            Slack = viewColumns.HasSlack && (inputs.Critical.Slack is { } days) ? DurationText(days) : string.Empty,
            BaselineStart = baseline is null ? string.Empty : DateTimeText(baseline.Start, baseline.Kind == GanttTaskKind.Milestone),
            BaselineFinish = baseline is null ? string.Empty : DateTimeText(baseline.Finish, true),
            StartVariance = variance is { } start ? TextFormats.Variance(start.Start, language) : string.Empty,
            FinishVariance = variance is { } finish ? TextFormats.Variance(finish.Finish, language) : string.Empty,
            Deadline = task.Deadline is { } deadline ? DateTimeText(deadline, true) : string.Empty,
            DeadlineEdit = task.Deadline is { } edit ? EditDateTime(edit, true) : string.Empty,
            DeadlineDay = (deadlineDay ?? finishDay).DayNumber,
            DeadlineClock = Hourly ? TextFormats.ClockText(task.Deadline ?? task.Finish, true) : null,
            DeadlineIssue = MissedText(task),
            Constraint = constraint is { } shown ? Gantt.EffectiveOptions.ConstraintTypeName(shown.Type, uiCulture) : string.Empty,
            ConstraintDate = constraint is { } dated ? DateTimeText(dated.Date, constraintEnd) : string.Empty,
            ConstraintDateEdit = constraint is { } edited ? EditDateTime(edited.Date, constraintEnd) : string.Empty,
            ConstraintDay = (constraintDay ?? startDay).DayNumber,
            ConstraintClock = Hourly ? TextFormats.ClockText(constraint?.Date ?? task.Start, constraintEnd) : null,
            Calendar = CalendarText(snapshot, task),
            IgnoreResourceCalendars = IgnoreText(snapshot, task),
            ModeText = Gantt.EffectiveOptions.ModeName(task.Mode, uiCulture),
            StartEdit = EditDateTime(task.Start, milestone),
            FinishEdit = EditDateTime(task.Finish, true),
            StartDay = startDay.DayNumber,
            FinishDay = finishDay.DayNumber,
            StartClock = Hourly ? TextFormats.ClockText(task.Start, milestone) : null,
            FinishClock = Hourly ? TextFormats.ClockText(task.Finish, true) : null,
            Permissions = inputs.Permissions,
            StartIssue = Issues(violations, GanttTaskEnd.Start),
            FinishIssue = Issues(violations, GanttTaskEnd.Finish),
            Late = LateLine(ShowLateTasks && (progressAsOf is { } asOf) ? snapshot.ScheduleAt(row, asOf) : null),
            Tentative = TentativeOf(task, row),
            Color = ColorValue(inputs.Color),
            Classes = ClassesOf(task, row)
        };
    }

    internal string EditDate(DateOnly date) => TextFormats.EditDate(date, language);

    private TableRowData CreateTotalRow()
    {
        var options = Gantt.EffectiveOptions;
        var data = new TableRowData(RowKind.Total, null, 0, true, options.TotalRowName(uiCulture)) { Progress = snapshot.Progress, Classes = TaskClasses.Join(null, snapshot.Progress, null, false) };
        if ((snapshot.Start is { } start) && (snapshot.Finish is { } finish))
        {
            var status = progressAsOf is { } asOf ? snapshot.GetScheduleStatus(asOf) : null;
            data = data with
            {
                Duration = DurationText(snapshot.Work.Days(start, finish), snapshot.Work.WorkingTime(start, finish)),
                Start = DateTimeText(start, false),
                Finish = DateTimeText(finish, true),
                Late = LateLine(status),
                Classes = TaskClasses.Join(null, snapshot.Progress, status?.State, false)
            };
        }

        return data;
    }

    private string? Issues(ImmutableArray<GanttViolation> violations, GanttTaskEnd end)
    {
        StringBuilder? builder = null;
        foreach (var violation in violations)
        {
            if (violation.End != end)
            {
                continue;
            }

            builder = builder is null ? new StringBuilder() : builder.Append('\n');
            builder.Append(ViolationText(violation));
        }

        return builder?.ToString();
    }

    private string ViolationText(GanttViolation violation)
    {
        var options = Gantt.EffectiveOptions;
        var required = violation.Required == DateTime.MaxValue ? string.Empty : DateTimeText(violation.Required, (violation.End != GanttTaskEnd.Start) || (snapshot.Find(violation.TaskId)?.Kind == GanttTaskKind.Milestone));
        if (violation.Dependency is { } dependency)
        {
            return TextFormats.Fill(options.ViolationText(violation.End, uiCulture) ?? "{0} {1}", required, TextFormats.Dependency(snapshot, dependency, TaskNumbers, language));
        }

        var type = violation.Constraint!.Value.Type;
        return TextFormats.Fill(options.ConstraintViolationText(type, uiCulture) ?? "{0} {1}", required, options.ConstraintTypeName(type, uiCulture));
    }
}
