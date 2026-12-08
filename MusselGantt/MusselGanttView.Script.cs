namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private ScriptState? sentState;

    private GanttCalendar? sentCalendar;

    private object? sentTextsKey;

    private ImmutableArray<GanttResource> sentResources;

    internal void OnWindow(int originDay, int first, int last, int firstDay, int lastDay)
    {
        firstRow = Math.Max(0, first);
        LastRow = Math.Max(firstRow, last);
        firstDate = DayAt(originDay, firstDay);
        lastDate = DayAt(originDay, lastDay);
        StateHasChanged();
    }

    internal void OnTextSize(double size)
    {
        if (size > 0)
        {
            textSize = size;
            StateHasChanged();
        }
    }

    internal void OnBarHeight(double height)
    {
        if (height > 0)
        {
            barHeight = height;
            StateHasChanged();
        }
    }

    internal async Task<double> OnZoomAsync(int originDay, double width, int firstDay, int lastDay)
    {
        dayWidth = ClampDayWidth(width);
        firstDate = DayAt(originDay, firstDay);
        lastDate = DayAt(originDay, lastDay);
        StateHasChanged();
        await NotifyAsync(DayWidthChanged, dayWidth).ConfigureAwait(true);
        return Math.Round(dayWidth, 2);
    }

    internal async Task OnTableWidthAsync(double width)
    {
        tableWidth = Math.Max(MinTableWidth, width);
        StateHasChanged();
        await NotifyAsync(TableWidthChanged, tableWidth).ConfigureAwait(true);
    }

    internal async Task OnColumnWidthAsync(string id, double width)
    {
        var changed = false;
        var list = new List<GanttColumn>(columns.Count);
        foreach (var column in columns)
        {
            if (!changed && String.Equals(column.Id, id, StringComparison.Ordinal))
            {
                list.Add(column with { Width = Math.Max(MinColumnWidth, width) });
                changed = true;
            }
            else
            {
                list.Add(column);
            }
        }

        if (!changed)
        {
            return;
        }

        columns = list;
        StateHasChanged();
        await NotifyAsync(ColumnsChanged, columns).ConfigureAwait(true);
    }

    internal async Task OnToggleAsync(string id)
    {
        if (!snapshot.HasChildren(id))
        {
            return;
        }

        var removed = collapsed.Remove(id);
        collapsed = ReferenceEquals(removed, collapsed) ? collapsed.Add(id) : removed;
        StateHasChanged();
        await NotifyAsync(CollapsedIdsChanged, collapsed).ConfigureAwait(true);
    }

    internal async Task OnScrolledAsync(int originDay, double leftDay, double top)
    {
        var position = new GanttScrollPosition(DayAt(originDay, (int)Math.Floor(leftDay)), Math.Max(0, top));
        if (position == reportedPosition)
        {
            return;
        }

        reportedPosition = position;
        await NotifyAsync(ScrollPositionChanged, position).ConfigureAwait(true);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            if (filterChanged)
            {
                filterChanged = false;
                await PruneSelectionAsync().ConfigureAwait(true);
                await RefreshCommandsAsync().ConfigureAwait(true);
            }

            if (firstRender)
            {
                module = await Runtime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(true);
                if (IsDisposed)
                {
                    return;
                }

                self ??= DotNetObjectReference.Create(new GanttScriptBridge(this));
                var position = pendingScroll ?? new GanttScrollPosition(InitialDate(snapshot), 0);
                pendingScroll = null;
                var options = ScriptJson.ToElement(new ScriptOptions
                {
                    ScrollX = Axis.X(position.Date),
                    ScrollTop = position.Top,
                    MinDayWidth = ClampDayWidth(MinDayWidth),
                    MaxDayWidth = ClampDayWidth(MaxDayWidth),
                    BandLimits = TimeScale.BandLimits,
                    MinColumnWidth = MinColumnWidth,
                    MinTableWidth = MinTableWidth,
                    BarSpace = BarSpace,
                    DefaultDayWidth = ClampDayWidth(StandardDayWidth)
                });
                controller = await module.InvokeAsync<IJSObjectReference>("attach", Root, self, options).ConfigureAwait(true);
                await SyncScriptAsync(controller).ConfigureAwait(true);
                return;
            }

            CompleteExportRender();
            if (controller is not { } current)
            {
                return;
            }

            await SyncScriptAsync(current).ConfigureAwait(true);
            if (pendingScroll is { } requested)
            {
                pendingScroll = null;
                await current.InvokeVoidAsync("scrollTo", Axis.X(requested.Date), requested.Top).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        finally
        {
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
            }
        }
    }

    private static ScriptCalendar CalendarOf(GanttCalendar calendar)
    {
        var days = new List<int>(calendar.Days.Length * 2);
        foreach (var day in calendar.Days)
        {
            if (day.Kind != GanttDayKind.Default)
            {
                days.Add(day.Date.DayNumber);
                days.Add(day.Kind == GanttDayKind.Working ? 2 : 1);
            }
        }

        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var day in calendar.Days)
        {
            var key = day.Date.DayNumber.ToString(CultureInfo.InvariantCulture);
            if (!String.IsNullOrEmpty(day.Name))
            {
                names[key] = day.Name;
            }

            if (!String.IsNullOrEmpty(day.Color))
            {
                colors[key] = day.Color;
            }
        }

        return new ScriptCalendar([.. calendar.NonWorkingDays.Select(static x => (int)x)], days, names, colors);
    }

    private async Task SyncScriptAsync(IJSObjectReference current)
    {
        try
        {
            var state = new ScriptState(ReadOnly, CommitMode == GanttCommitMode.Wait, ElementClicked.HasDelegate || ElementDoubleClicked.HasDelegate, ShowDependencies && ShowsTimeline, ValidationMode == GanttValidationMode.Revert, (int)FirstDayOfWeek, FillHandleEnabled && !ReadOnly, !ReadOnly && Gantt.CanChangeTasks, ShowTotalRow);
            if (state != sentState)
            {
                sentState = state;
                await current.InvokeVoidAsync("setState", ScriptJson.ToElement(state)).ConfigureAwait(true);
            }

            if (!ReferenceEquals(snapshot.Calendar, sentCalendar))
            {
                sentCalendar = snapshot.Calendar;
                await current.InvokeVoidAsync("setCalendar", ScriptJson.ToElement(CalendarOf(snapshot.Calendar))).ConfigureAwait(true);
            }

            if (sentResources.IsDefault || (sentResources != snapshot.Resources))
            {
                sentResources = snapshot.Resources;
                await current.InvokeVoidAsync("setResources", ScriptJson.ToElement([.. snapshot.Resources.Select(static x => x.Name)])).ConfigureAwait(true);
            }

            var options = Gantt.EffectiveOptions;
            var textsKey = (language, uiCulture.Name, options);
            if (!Equals(textsKey, sentTextsKey))
            {
                sentTextsKey = textsKey;
                await current.InvokeVoidAsync("setTexts", ScriptJson.ToElement(TextsOf(options))).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }

        await PushCommandsAsync().ConfigureAwait(true);
        await PushMovableAsync().ConfigureAwait(true);
    }

    private ScriptTexts TextsOf(MusselGanttOptions options)
    {
        var format = language.Culture.DateTimeFormat;
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kind in Enum.GetValues<GanttReasonKind>())
        {
            reasons[ScriptCalls.KindName(kind)] = options.ReasonTemplate(kind, uiCulture);
        }

        return new ScriptTexts
        {
            DatePattern = format.ShortDatePattern,
            EditDatePattern = language.EditDateFormat,
            DateSeparator = format.DateSeparator,
            EraName = format.GetEraName(1),
            DayNames = format.AbbreviatedDayNames,
            MonthNames = [.. format.MonthNames.Take(12)],
            AbbreviatedMonthNames = [.. format.AbbreviatedMonthNames.Take(12)],
            DateWithDay = language.DateWithDayFormat,
            WorkingDayUnit = language.WorkingDayUnit,
            Reasons = reasons,
            DependencyTypes = [.. Enum.GetValues<GanttDependencyType>().Select(x => options.DependencyTypeName(x, uiCulture))],
            Modes = [.. Enum.GetValues<GanttTaskMode>().Select(x => options.ModeName(x, uiCulture))],
            ConstraintTypes = [.. Enum.GetValues<GanttConstraintType>().Select(x => options.ConstraintTypeName(x, uiCulture))],
            YearMonth = language.YearMonthFormat,
            ListSeparator = language.ListSeparator,
            ListSeparators = language.ListSeparators,
            TodayText = options.Text(uiCulture, static x => x.TodayText),
            CellInputLabel = options.Text(uiCulture, static x => x.CellInputLabel),
            DependencyTitle = options.Text(uiCulture, static x => x.DependencyTitle),
            PredecessorLabel = options.Text(uiCulture, static x => x.PredecessorLabel),
            SuccessorLabel = options.Text(uiCulture, static x => x.SuccessorLabel),
            TypeLabel = options.Text(uiCulture, static x => x.TypeLabel),
            LagLabel = options.Text(uiCulture, static x => x.LagLabel),
            DeleteText = options.Text(uiCulture, static x => x.DeleteText),
            OkText = options.Text(uiCulture, static x => x.OkText),
            CancelText = options.Text(uiCulture, static x => x.CancelText),
            ConfirmText = options.Text(uiCulture, static x => x.ConfirmText)
        };
    }

    private static DateOnly DayAt(int originDay, int day) =>
        DateOnly.FromDayNumber((int)Math.Clamp((long)originDay + day, 0, DateOnly.MaxValue.DayNumber));

    private static async Task NotifyAsync<T>(EventCallback<T> callback, T value)
    {
        if (callback.HasDelegate)
        {
            await callback.InvokeAsync(value).ConfigureAwait(true);
        }
    }

    private Task ReleaseAsync()
    {
        var attached = controller;
        var loaded = module;
        controller = null;
        module = null;
        return ScriptCalls.ReleaseAsync(attached, loaded);
    }
}
