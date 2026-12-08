namespace MusselGantt;

using System.Collections.Immutable;
using System.Text;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly object TotalKey = new();

    private static readonly object EmptyKey = new();

    private static readonly TableRowData EmptyRowData = new(RowKind.Empty, null, string.Empty, 0, false, string.Empty) { Permissions = GanttTaskPermissions.All };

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
        builder.CloseComponent();
    };

    private RenderFragment TableRows => builder =>
    {
        if (layout.Count == 0)
        {
            return;
        }

        for (var block = FirstBlock; block <= LastBlock; block++)
        {
            builder.OpenComponent<GanttTableBlock>(0);
            builder.SetKey(block);
            builder.AddComponentParameter(1, nameof(GanttTableBlock.Rows), TableBlock(block));
            builder.AddComponentParameter(2, nameof(GanttTableBlock.Columns), viewColumns);
            builder.AddComponentParameter(3, nameof(GanttTableBlock.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    };

    private object KeyOf(int index) => layout[index] switch
    {
        RowLayout.TotalRow => TotalKey,
        RowLayout.EmptyRow => EmptyKey,
        var row => snapshot.Tasks[row].Id
    };

    private TableBlockRow[] TableBlock(int block)
    {
        var first = block * BlockSize;
        var last = Math.Min(layout.Count - 1, first + BlockSize - 1);
        var rows = new TableBlockRow[last - first + 1];
        for (var index = first; index <= last; index++)
        {
            var data = TableRow(index);
            rows[index - first] = new TableBlockRow(data, index, (data.Task is not { } task) || !collapsed.Contains(task.Id), KeyOf(index));
        }

        return rows;
    }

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

        var task = snapshot.Tasks[row];
        if (tableRows.TryGetValue(task.Id, out var cached))
        {
            return cached;
        }

        var data = CreateTableRow(task, row);
        if (previousTableRows.TryGetValue(task.Id, out var last) && last.Equals(data))
        {
            data = last;
        }

        tableRows[task.Id] = data;
        return data;
    }

    private TableRowData CreateTableRow(GanttTask task, int row)
    {
        var group = snapshot.SizeAt(row) > 1;
        var violations = group ? [] : snapshot.GetTaskViolations(task.Id);
        var compared = viewColumns.HasBaseline ? ComparisonOf() : null;
        var baseline = compared?.GetBaseline(task.Id);
        var variance = compared?.GetVariance(task.Id);
        var constraint = group ? null : task.Constraint;
        return new TableRowData(RowKind.Task, task, TextFormats.Number(snapshot, task.Id, Numbering), snapshot.LevelAt(row), group, task.Name)
        {
            Toggle = group && layout.CanToggle(row),
            Duration = DurationText(snapshot.DurationAt(row)),
            Start = DateText(task.Start),
            Finish = DateText(task.Finish),
            Predecessors = TextFormats.Predecessors(snapshot, task.Id, Numbering, language),
            Resources = TextFormats.Resources(snapshot, task, language),
            Progress = task.Progress,
            Manual = task.Mode == GanttTaskMode.Manual,
            Asap = task.Mode == GanttTaskMode.AsSoonAsPossible,
            Notes = FirstLine(task.Notes),
            NotesText = task.Notes ?? string.Empty,
            Slack = SlackText(task.Id),
            BaselineStart = baseline is null ? string.Empty : DateText(baseline.Start),
            BaselineFinish = baseline is null ? string.Empty : DateText(baseline.Finish),
            StartVariance = variance is { } start ? TextFormats.Variance(start.Start, language) : string.Empty,
            FinishVariance = variance is { } finish ? TextFormats.Variance(finish.Finish, language) : string.Empty,
            Deadline = task.Deadline is { } deadline ? DateText(deadline) : string.Empty,
            DeadlineEdit = task.Deadline is { } edit ? EditDate(edit) : string.Empty,
            DeadlineDay = (task.Deadline ?? task.Finish).DayNumber,
            DeadlineIssue = MissedText(task),
            Constraint = constraint is { } shown ? Gantt.EffectiveOptions.ConstraintTypeName(shown.Type, uiCulture) : string.Empty,
            ConstraintDate = constraint is { } dated ? DateText(dated.Date) : string.Empty,
            ConstraintDateEdit = constraint is { } edited ? EditDate(edited.Date) : string.Empty,
            ConstraintDay = (constraint?.Date ?? task.Start).DayNumber,
            ModeText = Gantt.EffectiveOptions.ModeName(task.Mode, uiCulture),
            StartEdit = EditDate(task.Start),
            FinishEdit = EditDate(task.Finish),
            StartDay = task.Start.DayNumber,
            FinishDay = task.Finish.DayNumber,
            Position = snapshot.PositionAt(row),
            SetSize = snapshot.SiblingCountAt(row),
            Permissions = PermissionsOf(task),
            StartIssue = Issues(violations, GanttTaskEnd.Start),
            FinishIssue = Issues(violations, GanttTaskEnd.Finish),
            Late = LateLine(ShowLateTasks && (progressAsOf is { } asOf) ? snapshot.ScheduleAt(row, asOf) : null),
            Tentative = TentativeOf(task, row),
            Color = colors.TryGetValue(task.Id, out var color) ? ColorValue(color) : null,
            Classes = ClassesOf(task, row)
        };
    }

    internal string EditDate(DateOnly date) => TextFormats.EditDate(date, language);

    private string SlackText(string taskId) =>
        viewColumns.HasSlack && (CriticalPathOf().Path.GetSlack(taskId) is { } days) ? DurationText(days) : string.Empty;

    private TableRowData CreateTotalRow()
    {
        var options = Gantt.EffectiveOptions;
        var data = new TableRowData(RowKind.Total, null, "0", 0, true, options.TotalRowName(uiCulture)) { Progress = snapshot.Progress, Classes = TaskClasses.Join(null, snapshot.Progress, null, false) };
        if ((snapshot.Start is { } start) && (snapshot.Finish is { } finish))
        {
            var status = progressAsOf is { } asOf ? snapshot.GetScheduleStatus(asOf) : null;
            data = data with
            {
                Duration = DurationText(snapshot.CountWorkingDays(start, finish)),
                Start = DateText(start),
                Finish = DateText(finish),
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
        var required = violation.Required == DateOnly.MaxValue ? string.Empty : DateText(violation.Required);
        if (violation.Dependency is { } dependency)
        {
            return TextFormats.Fill(options.ViolationText(violation.End, uiCulture) ?? "{0} {1}", required, TextFormats.Dependency(snapshot, dependency, Numbering, language));
        }

        var type = violation.Constraint!.Value.Type;
        return TextFormats.Fill(options.ConstraintViolationText(type, uiCulture) ?? "{0} {1}", required, options.ConstraintTypeName(type, uiCulture));
    }
}
