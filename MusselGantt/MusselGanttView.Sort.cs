namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private string? sortByParameter;

    private GanttSortMode sortModeParameter;

    private int? frozenParameter;

    private string? sortBy;

    private GanttSortMode sortMode;

    private RowSort? sort;

    private int frozenColumns = 1;

    [Parameter]
    public string? SortBy { get; set; }

    [Parameter]
    public EventCallback<string?> SortByChanged { get; set; }

    [Parameter]
    public GanttSortMode SortMode { get; set; }

    [Parameter]
    public EventCallback<GanttSortMode> SortModeChanged { get; set; }

    [Parameter]
    public EventCallback<int> FrozenColumnsChanged { get; set; }

    private bool Arranged => (layout.FilteredCount > 0) || (sort is not null) || (groups is not null);

    private GanttColumn? SortColumn => sortBy is null ? null : columns.FirstOrDefault(x => String.Equals(x.Id, sortBy, StringComparison.Ordinal));

    private int LeastFrozen => columns is [{ Kind: GanttColumnKind.Number }, ..] ? 1 : 0;

    private void UpdateSort(bool load)
    {
        var late = (sort is null) && CanSort(SortColumn);
        if (!load && !late && String.Equals(SortBy, sortByParameter, StringComparison.Ordinal) && (SortMode == sortModeParameter))
        {
            return;
        }

        var next = String.Equals(SortBy, sortByParameter, StringComparison.Ordinal) ? sortBy : SortBy;
        var nextMode = SortMode == sortModeParameter ? sortMode : SortMode;
        sortByParameter = SortBy;
        sortModeParameter = SortMode;
        if (load || late || !String.Equals(next, sortBy, StringComparison.Ordinal) || (nextMode != sortMode))
        {
            if (!load)
            {
                HoldAnchor();
            }

            (sortBy, sortMode) = (next, nextMode);
            ApplySort(Gantt.Snapshot);
            filterChanged = true;
        }
    }

    private void ApplySort(GanttSnapshot target)
    {
        sort = (SortColumn is { } column) && (SortValues(target, column) is { } values)
            ? RowSort.Of(target, values, sortMode == GanttSortMode.Descending, (Culture ?? CultureInfo.CurrentCulture).CompareInfo)
            : null;
    }

    private Func<int, IComparable?>? SortValues(GanttSnapshot target, GanttColumn column)
    {
        var tasks = target.Tasks;
        var options = Gantt.EffectiveOptions;
        switch (column.Kind)
        {
            case GanttColumnKind.Number:
                return static row => row;
            case GanttColumnKind.Name:
                return row => tasks[row].Name;
            case GanttColumnKind.Duration:
                return row => DurationValue(target.DurationAt(row), target.WorkAt(row).WorkingTime(tasks[row].Start, tasks[row].Finish));
            case GanttColumnKind.Start:
                return row => tasks[row].Start;
            case GanttColumnKind.Finish:
                return row => tasks[row].Finish;
            case GanttColumnKind.Predecessors:
                return row => target.GetPredecessors(tasks[row].Id).Select(x => (IComparable?)target.RowOf(x.PredecessorId)).Min();
            case GanttColumnKind.Resources:
                var shown = options.LanguageFor(Culture ?? CultureInfo.CurrentCulture);
                return row => TextFormats.Resources(target, tasks[row], shown);
            case GanttColumnKind.Progress:
                return row => tasks[row].Progress;
            case GanttColumnKind.Mode:
                return row => (int)tasks[row].Mode;
            case GanttColumnKind.Notes:
                return row => FirstLine(tasks[row].Notes);
            case GanttColumnKind.Slack:
                var critical = new CriticalIndex(new CriticalOptions(CriticalSlackLimit, MultipleCriticalPaths));
                critical.MoveTo(target);
                return row => critical.StateOf(target.Index.Rows.SlotAt(row)).Slack;
            case GanttColumnKind.BaselineStart:
                return row => FirstBaseline?.Find(tasks[row].Id)?.Start;
            case GanttColumnKind.BaselineFinish:
                return row => FirstBaseline?.Find(tasks[row].Id)?.Finish;
            case GanttColumnKind.StartVariance:
                var starts = FirstBaseline is { } first ? target.CompareWith(first) : null;
                return row => starts?.GetVariance(tasks[row].Id)?.Start;
            case GanttColumnKind.FinishVariance:
                var finishes = FirstBaseline is { } last ? target.CompareWith(last) : null;
                return row => finishes?.GetVariance(tasks[row].Id)?.Finish;
            case GanttColumnKind.Deadline:
                return row => tasks[row].Deadline;
            case GanttColumnKind.Constraint:
                return row => (target.SizeAt(row) == 1) && (tasks[row].Constraint is { } constraint) ? (int)constraint.Type : null;
            case GanttColumnKind.ConstraintDate:
                return row => target.SizeAt(row) == 1 ? tasks[row].Constraint?.Date : null;
            case GanttColumnKind.Calendar:
                return row => CalendarText(target, tasks[row]);
            case GanttColumnKind.IgnoreResourceCalendars:
                return row => target.SizeAt(row) == 1 ? tasks[row].IgnoreResourceCalendars : null;
            default:
                return column.SortValue is { } value ? row => value(tasks[row]) : null;
        }
    }

    private static bool CanSort(GanttColumn? column) => (column is not null) && ((column.Kind != GanttColumnKind.Custom) || (column.SortValue is not null));

    private bool IsSortedBy(GanttCommandContext context, GanttSortMode mode) =>
        (sort is not null) && (sortMode == mode) && String.Equals(ColumnFor(context)?.Id, sortBy, StringComparison.Ordinal);

    private Task ReapplySortAsync()
    {
        HoldAnchor();
        ApplySort(Gantt.Snapshot);
        ApplyGroups(Gantt.Snapshot);
        StateHasChanged();
        return ShowFilteredAsync();
    }

    private async Task SortAsync(string? columnId, GanttSortMode mode)
    {
        HoldAnchor();
        var (byChanged, modeChanged) = (!String.Equals(columnId, sortBy, StringComparison.Ordinal), mode != sortMode);
        (sortBy, sortMode) = (columnId, mode);
        ApplySort(Gantt.Snapshot);
        StateHasChanged();
        if (byChanged)
        {
            if (IsBound(SortByChanged, nameof(SortBy)))
            {
                sortByParameter = columnId;
            }

            await NotifyAsync(SortByChanged, columnId).ConfigureAwait(true);
        }

        if (modeChanged)
        {
            if (IsBound(SortModeChanged, nameof(SortMode)))
            {
                sortModeParameter = mode;
            }

            await NotifyAsync(SortModeChanged, mode).ConfigureAwait(true);
        }

        await ShowFilteredAsync().ConfigureAwait(true);
    }

    private int FrozenAt(GanttCommandContext context)
    {
        if (ColumnFor(context) is { } column)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (ReferenceEquals(columns[i], column))
                {
                    return i + 1;
                }
            }
        }

        return -1;
    }

    private async Task FreezeAsync(int count)
    {
        frozenColumns = count;
        if (IsBound(FrozenColumnsChanged, nameof(FrozenColumns)))
        {
            frozenParameter = count;
        }

        StateHasChanged();
        await NotifyAsync(FrozenColumnsChanged, count).ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }
}
