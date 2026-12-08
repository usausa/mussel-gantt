namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView : IAsyncDisposable
{
    internal const string ModulePath = "./_content/MusselGantt/MusselGantt.js";

    internal const double DefaultTableWidth = 560;

    internal const double MinTableWidth = 40;

    internal const double MinColumnWidth = 24;

    internal const double BarSpace = 14;

    internal const int BlockSize = 16;

    internal const double StandardDayWidth = 24;

    private const int AssumedRows = 40;

    private const double AssumedWidth = 1600;

    private const int DefaultPaletteSize = 8;

    private readonly string viewId = GanttIds.Create()[..8];

    private IJSObjectReference? module;

    private IJSObjectReference? controller;

    private DotNetObjectReference<GanttScriptBridge>? self;

    private Gantt? subscribed;

    private IReadOnlyList<GanttColumn>? columnsParameter;

    private IReadOnlyList<GanttColumn> columns = GanttColumn.Defaults;

    private IReadOnlyCollection<string>? collapsedParameter;

    private ImmutableHashSet<string> collapsed = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    private double? tableWidthParameter;

    private double tableWidth = DefaultTableWidth;

    private double dayWidthParameter = Double.NaN;

    private double dayWidth = 24;

    private GanttScrollPosition? positionParameter;

    private GanttScrollPosition? reportedPosition;

    private GanttScrollPosition? pendingScroll;

    private GanttSnapshot snapshot = GanttSnapshot.Empty;

    private RowLayout layout = new(GanttSnapshot.Empty, [], false, false);

    private (GanttSnapshot Snapshot, ImmutableHashSet<string> Collapsed, HashSet<string>? Filtered, bool Total, bool Empty)? layoutKey;

    private ViewColumns viewColumns = new(GanttColumn.Defaults, 1);

    private (IReadOnlyList<GanttColumn> Columns, int Frozen)? columnsKey;

    private int band;

    private double textSize = TimeScale.BaseTextSize;

    private double barHeight = Geometry.BarHeight;

    private GanttLanguage language = MusselGanttOptions.Default.LanguageFor(CultureInfo.InvariantCulture);

    private (MusselGanttOptions Options, CultureInfo Culture)? languageKey;

    private CultureInfo uiCulture = CultureInfo.InvariantCulture;

    private (MusselGanttOptions Options, CultureInfo Culture)? labelsKey;

    private string durationLabel = string.Empty;

    private string progressLabel = string.Empty;

    private string resourcesLabel = string.Empty;

    private string slackLabel = string.Empty;

    private string deadlineLabel = string.Empty;

    private string baselineFormat = string.Empty;

    private string missedFormat = string.Empty;

    private Dictionary<int, string> dateTexts = [];

    private Dictionary<int, string> durationTexts = [];

    private ImmutableDictionary<string, GanttTaskColor> colors = [];

    private (GanttSnapshot Snapshot, GanttColorMode Mode, int Level, int Size)? colorsKey;

    private Dictionary<string, TableRowData> tableRows = new(StringComparer.Ordinal);

    private Dictionary<string, TableRowData> previousTableRows = new(StringComparer.Ordinal);

    private object? tableRowsKey;

    private Dictionary<string, BarRowData> barRows = new(StringComparer.Ordinal);

    private Dictionary<string, BarRowData> previousBarRows = new(StringComparer.Ordinal);

    private object? barRowsKey;

    private readonly Dictionary<string, string> taskClasses = new(StringComparer.Ordinal);

    private object? taskClassesKey;

    private TableRowData? totalRow;

    private int firstRow;

    private DateOnly? firstDate;

    private DateOnly? lastDate;

    private int renderCount;

    private ViewColumns? layoutStampColumns;

    private double layoutStampWidth = Double.NaN;

    private GanttLayout layoutStampLayout;

    private int layoutStampCount;

    private DateOnly today;

    private DateOnly? progressAsOf;

    private bool? taskPathParameter;

    private bool showTaskPath;

    private bool? criticalPathParameter;

    private bool showCriticalPath;

    private bool? baselineShownParameter;

    private bool showBaseline;

    private GanttSnapshot? baselineParameter;

    private bool? changePreviewParameter;

    private bool showChangePreview;

    private GanttBaselineComparison? comparison;

    private ITimer? midnight;

    private TimeProvider? timerProvider;

    [Parameter]
    [EditorRequired]
    public Gantt Gantt { get; set; } = default!;

    [Parameter]
    public IReadOnlyList<GanttColumn>? Columns { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyList<GanttColumn>> ColumnsChanged { get; set; }

    [Parameter]
    public int FrozenColumns { get; set; } = 1;

    [Parameter]
    public GanttNumbering Numbering { get; set; }

    [Parameter]
    public int RowHeight { get; set; } = 28;

    [Parameter]
    public bool ShowColumnLines { get; set; } = true;

    [Parameter]
    public bool ShowTotalRow { get; set; }

    [Parameter]
    public GanttLayout Layout { get; set; }

    [Parameter]
    public double? TableWidth { get; set; }

    [Parameter]
    public EventCallback<double> TableWidthChanged { get; set; }

    [Parameter]
    public IReadOnlyCollection<string>? CollapsedIds { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyCollection<string>> CollapsedIdsChanged { get; set; }

    [Parameter]
    public double DayWidth { get; set; } = StandardDayWidth;

    [Parameter]
    public EventCallback<double> DayWidthChanged { get; set; }

    [Parameter]
    public double MinDayWidth { get; set; } = 0.5;

    [Parameter]
    public double MaxDayWidth { get; set; } = 64;

    [Parameter]
    public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Monday;

    [Parameter]
    public GanttGridLines GridLines { get; set; } = GanttGridLines.Lower;

    [Parameter]
    public bool ShowToday { get; set; } = true;

    [Parameter]
    public bool ShowLateTasks { get; set; } = true;

    [Parameter]
    public bool ShowOffscreenIndicators { get; set; } = true;

    [Parameter]
    public bool ShowProgressLine { get; set; }

    [Parameter]
    public GanttProgressDate ProgressDate { get; set; }

    [Parameter]
    public GanttTimeRange? TimeRange { get; set; }

    [Parameter]
    public GanttScrollPosition? ScrollPosition { get; set; }

    [Parameter]
    public EventCallback<GanttScrollPosition> ScrollPositionChanged { get; set; }

    [Parameter]
    public bool SingleDayBars { get; set; }

    [Parameter]
    public GanttBarLabels BarLabels { get; set; } = GanttBarLabels.Progress | GanttBarLabels.Resources;

    [Parameter]
    public bool ShowDependencies { get; set; } = true;

    [Parameter]
    public bool ShowTaskPath { get; set; }

    [Parameter]
    public EventCallback<bool> ShowTaskPathChanged { get; set; }

    [Parameter]
    public bool ShowCriticalPath { get; set; }

    [Parameter]
    public EventCallback<bool> ShowCriticalPathChanged { get; set; }

    [Parameter]
    public int CriticalSlackLimit { get; set; }

    [Parameter]
    public bool MultipleCriticalPaths { get; set; }

    [Parameter]
    public GanttSnapshot? Baseline { get; set; }

    [Parameter]
    public bool ShowBaseline { get; set; } = true;

    [Parameter]
    public EventCallback<bool> ShowBaselineChanged { get; set; }

    [Parameter]
    public EventCallback<GanttSnapshot> BaselineSaved { get; set; }

    [Parameter]
    public bool ShowChangePreview { get; set; }

    [Parameter]
    public EventCallback<bool> ShowChangePreviewChanged { get; set; }

    [Parameter]
    public IReadOnlyList<GanttMarker>? Markers { get; set; }

    [Parameter]
    public Func<GanttTask, string?>? TooltipText { get; set; }

    [Parameter]
    public Func<GanttTask, string?>? TaskClass { get; set; }

    [Parameter]
    public GanttColorMode ColorMode { get; set; }

    [Parameter]
    public int AutoColorLevel { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public CultureInfo? Culture { get; set; }

    [Parameter]
    public TimeProvider? TimeProvider { get; set; }

    [Parameter]
    public bool ReadOnly { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal ElementReference Root { get; private set; }

    internal TimeAxis Axis { get; private set; } = new(DateOnly.FromDayNumber(0), 1, 24);

    internal bool IsDisposed { get; private set; }

    internal int FirstRow => Math.Clamp(firstRow, 0, Math.Max(0, layout.Count - 1));

    internal int LastRow { get => Math.Clamp(field, FirstRow, Math.Max(0, layout.Count - 1)); private set; } = AssumedRows;

    internal int FirstBlock => FirstRow / BlockSize;

    internal int LastBlock => LastRow / BlockSize;

    internal int RenderFirst => FirstBlock * BlockSize;

    internal int RenderLast => Math.Min(Math.Max(0, layout.Count - 1), ((LastBlock + 1) * BlockSize) - 1);

    internal int FirstDay => Math.Clamp(Axis.DayOf(firstDate ?? Axis.Origin), 0, Axis.DayCount - 1);

    internal int LastDay => Math.Clamp(Axis.DayOf(lastDate ?? Axis.Origin), FirstDay, Axis.DayCount - 1);

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private MusselGanttOptions? RegisteredOptions => Services.GetService(typeof(MusselGanttOptions)) as MusselGanttOptions;

    private bool ShowsTable => Layout != GanttLayout.Timeline;

    private bool ShowsTimeline => Layout != GanttLayout.Table;

    private double HeadHeight => RowHeight * 2;

    private double BodyHeight => (layout.Count * RowHeight) + (ShowsTable ? BarSpace : 0);

    private string RootClass
    {
        get
        {
            var builder = new StringBuilder("mussel-gantt");
            if (Layout == GanttLayout.Table)
            {
                builder.Append(" mussel-gantt-table-only");
            }
            else if (Layout == GanttLayout.Timeline)
            {
                builder.Append(" mussel-gantt-timeline-only");
            }

            if (!ShowColumnLines)
            {
                builder.Append(" mussel-gantt-no-column-lines");
            }

            if (AdditionalAttributes?.GetValueOrDefault("class") is { } extra)
            {
                builder.Append(' ').Append(extra);
            }

            return builder.ToString();
        }
    }

    private string RootStyle
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append("--mussel-gantt-row:").Append(RowHeight.ToString(CultureInfo.InvariantCulture)).Append("px;");
            builder.Append("--mussel-gantt-table-width:").Append(Svg.Number(tableWidth)).Append("px;");
            builder.Append("--mussel-gantt-frozen-width:").Append(Svg.Number(viewColumns.FrozenWidth)).Append("px;");
            for (var i = 0; i < viewColumns.Shown.Count; i++)
            {
                builder.Append("--mussel-gantt-col-").Append(i.ToString(CultureInfo.InvariantCulture)).Append(':').Append(Svg.Number(viewColumns.Shown[i].Width)).Append("px;");
            }

            if (Palette is { Count: > 0 } palette)
            {
                for (var i = 0; i < palette.Count; i++)
                {
                    var color = palette[i];
                    var number = (i + 1).ToString(CultureInfo.InvariantCulture);
                    if (ColorValues.IsColor(color))
                    {
                        builder.Append("--mussel-gantt-palette-").Append(number).Append(':').Append(color).Append(';');
                    }
                    else if (i >= DefaultPaletteSize)
                    {
                        builder.Append("--mussel-gantt-palette-").Append(number).Append(":var(--mussel-gantt-palette-").Append(((i % DefaultPaletteSize) + 1).ToString(CultureInfo.InvariantCulture)).Append(");");
                    }
                }
            }

            if (AdditionalAttributes?.GetValueOrDefault("style") is { } extra)
            {
                builder.Append(extra);
            }

            return builder.ToString();
        }
    }

    private string GridStyle
    {
        get
        {
            var timeline = Svg.Number(Axis.Width);
            var template = Layout switch
            {
                GanttLayout.Table => "100%",
                GanttLayout.Timeline => timeline + "px",
                _ => "var(--mussel-gantt-table-width) " + timeline + "px"
            };
            var width = Layout == GanttLayout.Table ? "100%" : "max-content";
            return $"width:{width};grid-template-columns:{template};grid-template-rows:{Svg.Number(HeadHeight)}px {Svg.Number(BodyHeight)}px";
        }
    }

    private string LayoutStamp => (field is { } stamp) && ReferenceEquals(layoutStampColumns, viewColumns) && layoutStampWidth.Equals(tableWidth) && (layoutStampLayout == Layout)
        ? stamp
        : field = NewLayoutStamp();

    private int PaletteSize => Palette is { Count: > 0 } palette ? palette.Count : DefaultPaletteSize;

    public IReadOnlyList<GanttLegendItem> GetLegend()
    {
        Prepare();
        var items = new List<GanttLegendItem>();
        if (ColorMode == GanttColorMode.Resource)
        {
            var resourceColors = snapshot.GetResourceColors(PaletteSize);
            foreach (var resource in snapshot.Resources)
            {
                if (resourceColors.TryGetValue(resource.Id, out var color) && (LegendColor(color) is { } value))
                {
                    items.Add(new GanttLegendItem(resource.Id, resource.Name, value));
                }
            }

            return items;
        }

        foreach (var task in snapshot.Tasks)
        {
            var group = snapshot.HasChildren(task.Id);
            var source = (task.Color is not null) || ((ColorMode == GanttColorMode.Group) && group && (snapshot.GetLevel(task.Id) == AutoColorLevel));
            if (source && colors.TryGetValue(task.Id, out var color) && (LegendColor(color) is { } value))
            {
                items.Add(new GanttLegendItem(task.Id, task.Name, value));
            }
        }

        return items;
    }

    public async ValueTask DisposeAsync()
    {
        IsDisposed = true;
        Subscribe(null);
        midnight?.Dispose();
        midnight = null;
        await ReleaseAsync().ConfigureAwait(true);
        self?.Dispose();
        self = null;
    }

    private string? LegendColor(GanttTaskColor color)
    {
        if ((color.Kind != GanttColorKind.Palette) || (Palette is not { Count: > 0 } palette) || (color.Index >= palette.Count))
        {
            return ColorValue(color);
        }

        return ColorValues.IsColor(palette[color.Index])
            ? palette[color.Index]
            : $"var(--mussel-gantt-palette-{((color.Index % DefaultPaletteSize) + 1).ToString(CultureInfo.InvariantCulture)})";
    }

    internal static string? ColorValue(GanttTaskColor color) => color.Kind switch
    {
        GanttColorKind.Color => color.Color,
        GanttColorKind.Palette => $"var(--mussel-gantt-palette-{(color.Index + 1).ToString(CultureInfo.InvariantCulture)})",
        _ => null
    };

    protected override void OnParametersSet()
    {
        var load = !ReferenceEquals(subscribed, Gantt);
        Subscribe(Gantt);
        if (!ReferenceEquals(Columns, columnsParameter))
        {
            columnsParameter = Columns;
            columns = Columns ?? GanttColumn.Defaults;
        }

        if (!ReferenceEquals(CollapsedIds, collapsedParameter))
        {
            collapsedParameter = CollapsedIds;
            collapsed = CollapsedIds is null ? ImmutableHashSet.Create<string>(StringComparer.Ordinal) : ImmutableHashSet.CreateRange(StringComparer.Ordinal, CollapsedIds);
        }

        if (!Nullable.Equals(TableWidth, tableWidthParameter))
        {
            tableWidthParameter = TableWidth;
            tableWidth = Math.Max(MinTableWidth, TableWidth ?? DefaultTableWidth);
        }

        if (!DayWidth.Equals(dayWidthParameter))
        {
            dayWidthParameter = DayWidth;
            dayWidth = ClampDayWidth(DayWidth);
        }

        if (ScrollPosition != positionParameter)
        {
            positionParameter = ScrollPosition;
            if ((ScrollPosition is { } requested) && (requested != reportedPosition))
            {
                pendingScroll = requested;
                firstDate = null;
                lastDate = null;
            }
        }

        if (ShowTaskPath != taskPathParameter)
        {
            var refresh = taskPathParameter is not null;
            taskPathParameter = ShowTaskPath;
            showTaskPath = ShowTaskPath;
            if (refresh)
            {
                Commands.Refresh();
            }
        }

        if (ShowCriticalPath != criticalPathParameter)
        {
            var refresh = criticalPathParameter is not null;
            criticalPathParameter = ShowCriticalPath;
            showCriticalPath = ShowCriticalPath;
            if (refresh)
            {
                Commands.Refresh();
            }
        }

        if ((ShowBaseline != baselineShownParameter) || !ReferenceEquals(Baseline, baselineParameter))
        {
            var refresh = baselineShownParameter is not null;
            if (ShowBaseline != baselineShownParameter)
            {
                baselineShownParameter = ShowBaseline;
                showBaseline = ShowBaseline;
            }

            baselineParameter = Baseline;
            if (refresh)
            {
                Commands.Refresh();
            }
        }

        if (ShowChangePreview != changePreviewParameter)
        {
            var refresh = changePreviewParameter is not null;
            changePreviewParameter = ShowChangePreview;
            showChangePreview = ShowChangePreview;
            if (refresh)
            {
                Commands.Refresh();
            }
        }

        UpdateFilter(load);
        StartClock();
    }

    private double ClampDayWidth(double value)
    {
        var low = Math.Max(0.1, Math.Min(MinDayWidth, MaxDayWidth));
        var high = Math.Max(low, MaxDayWidth);
        return Double.IsFinite(value) ? Math.Clamp(value, low, high) : 24;
    }

    private void Prepare()
    {
        var shownPreview = ShownPreview;
        var current = shownPreview?.After ?? Gantt.Snapshot;
        var options = Gantt.EffectiveOptions;
        var culture = Culture ?? CultureInfo.CurrentCulture;
        if ((languageKey is not { } key) || !ReferenceEquals(key.Options, options) || !key.Culture.Equals(culture))
        {
            languageKey = (options, culture);
            language = options.LanguageFor(culture);
            dateTexts = [];
            durationTexts = [];
        }

        uiCulture = CultureInfo.CurrentUICulture;
        if ((labelsKey is not { } labels) || !ReferenceEquals(labels.Options, options) || !labels.Culture.Equals(uiCulture))
        {
            labelsKey = (options, uiCulture);
            durationLabel = options.ColumnName(GanttColumnKind.Duration, uiCulture);
            progressLabel = options.ColumnName(GanttColumnKind.Progress, uiCulture);
            resourcesLabel = options.ColumnName(GanttColumnKind.Resources, uiCulture);
            slackLabel = options.ColumnName(GanttColumnKind.Slack, uiCulture);
            deadlineLabel = options.ColumnName(GanttColumnKind.Deadline, uiCulture);
            baselineFormat = options.Text(uiCulture, static x => x.BaselineFormat);
            missedFormat = options.Text(uiCulture, static x => x.MissedDeadlineFormat);
        }

        var empty = !ReadOnly && Gantt.CanChangeTasks;
        if ((layoutKey is not { } built) || !ReferenceEquals(built.Snapshot, current) || !ReferenceEquals(built.Collapsed, collapsed) || !ReferenceEquals(built.Filtered, filtered) || (built.Total != ShowTotalRow) || (built.Empty != empty))
        {
            layoutKey = (current, collapsed, filtered, ShowTotalRow, empty);
            layout = new RowLayout(current, collapsed, ShowTotalRow, empty, filtered);
        }

        PlaceAnchor();
        snapshot = current;
        progressAsOf = ProgressDate == GanttProgressDate.Today ? PreviousDay(today) : current.StatusDate;
        if ((columnsKey is not { } shown) || !ReferenceEquals(shown.Columns, columns) || (shown.Frozen != FrozenColumns))
        {
            columnsKey = (columns, FrozenColumns);
            viewColumns = new ViewColumns(columns, Math.Max(0, FrozenColumns));
        }

        var size = PaletteSize;
        if ((colorsKey is not { } colored) || !ReferenceEquals(colored.Snapshot, current) || (colored.Mode != ColorMode) || (colored.Level != AutoColorLevel) || (colored.Size != size))
        {
            colorsKey = (current, ColorMode, AutoColorLevel, size);
            colors = current.GetColors(ColorMode, AutoColorLevel, size);
        }

        Axis = CreateAxis(current);
        band = TimeScale.Band(Axis.DayWidth, textSize);
        if ((firstDate is null) || (lastDate is null))
        {
            var position = pendingScroll ?? new GanttScrollPosition(InitialDate(current), 0);
            var screenDays = (int)Math.Ceiling(AssumedWidth / Axis.DayWidth);
            var startDay = Axis.DayOf(position.Date);
            firstDate = Axis.DateAt(startDay - screenDays);
            lastDate = Axis.DateAt(startDay + (2 * screenDays));
            var top = (int)Math.Floor(position.Top / RowHeight);
            firstRow = Math.Max(0, top - (AssumedRows / 2));
            LastRow = top + AssumedRows;
            pendingScroll ??= position;
        }

        var classesKey = (current, TaskClass, progressAsOf, showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null);
        if (!Equals(classesKey, taskClassesKey))
        {
            taskClassesKey = classesKey;
            taskClasses.Clear();
        }

        var rowsKey = (current, Numbering, language, uiCulture.Name, colors, (TaskPermissions, ReadOnly), (TaskClass, ShowLateTasks, progressAsOf), viewColumns.HasSlack || showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths, viewColumns.HasSlack, showCriticalPath) : ((int, bool, bool, bool)?)null, viewColumns.HasBaseline ? Baseline : null, filtered, shownPreview);
        if (!Equals(rowsKey, tableRowsKey))
        {
            tableRowsKey = rowsKey;
            (previousTableRows, tableRows) = (tableRows, previousTableRows);
            tableRows.Clear();
            totalRow = null;
        }

        var barsKey = (current, Axis, colors, BarLabels, SingleDayBars, RowHeight, (TooltipText, TaskClass, barHeight), language, uiCulture.Name, Numbering, (TaskPermissions, ReadOnly), (ShowLateTasks, ShowProgressLine, progressAsOf), showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null, showBaseline ? Baseline : null, shownPreview);
        if (!Equals(barsKey, barRowsKey))
        {
            barRowsKey = barsKey;
            (previousBarRows, barRows) = (barRows, previousBarRows);
            barRows.Clear();
            totalBar = null;
        }

        exportRendered = exportFrames.Count > 0;
    }

    private RowLayout ShownLayout(GanttSnapshot current) =>
        (layoutKey is { } built) && ReferenceEquals(built.Snapshot, current) && ReferenceEquals(built.Collapsed, collapsed) && ReferenceEquals(built.Filtered, filtered) ? layout : new RowLayout(current, collapsed, false, false, filtered);

    private GanttTask? LastShownTask(GanttSnapshot current)
    {
        var shown = ShownLayout(current);
        for (var i = shown.Count - 1; i >= 0; i--)
        {
            if (shown[i] >= 0)
            {
                return current.Tasks[shown[i]];
            }
        }

        return null;
    }

    private GanttTask? ShownTaskAbove(GanttSnapshot current, string id)
    {
        var shown = ShownLayout(current);
        for (var i = shown.IndexOf(id) - 1; i >= 0; i--)
        {
            if (shown[i] >= 0)
            {
                return current.Tasks[shown[i]];
            }
        }

        return null;
    }

    private string ClassesOf(GanttTask task, int row)
    {
        if (!taskClasses.TryGetValue(task.Id, out var classes))
        {
            var schedule = progressAsOf is { } asOf ? snapshot.ScheduleAt(row, asOf).State : (GanttScheduleState?)null;
            classes = TaskClasses.Join(TaskClass?.Invoke(task), task.Progress, schedule, ShownCriticalPath()?.Contains(task.Id) ?? false);
            taskClasses[task.Id] = classes;
        }

        return classes;
    }

    private string DateText(DateOnly date)
    {
        if (!dateTexts.TryGetValue(date.DayNumber, out var text))
        {
            text = TextFormats.DateWithDay(date, language);
            dateTexts[date.DayNumber] = text;
        }

        return text;
    }

    private GanttBaselineComparison? ComparisonOf()
    {
        if (Baseline is not { } baseline)
        {
            return null;
        }

        if ((comparison is { } cached) && ReferenceEquals(cached.Current, snapshot) && ReferenceEquals(cached.Baseline, baseline))
        {
            return cached;
        }

        comparison = snapshot.CompareWith(baseline);
        return comparison;
    }

    private GanttBaselineComparison? ShownBaseline() => showBaseline ? ComparisonOf() : null;

    private string? MissedText(GanttTask task)
    {
        if ((task.Deadline is not { } deadline) || (task.Finish <= deadline))
        {
            return null;
        }

        var days = snapshot.CountWorkingDays(deadline.AddDays(1), task.Finish);
        var over = days > 0 ? DurationText(days) : (task.Finish.DayNumber - deadline.DayNumber).ToString(CultureInfo.InvariantCulture) + language.CalendarDayUnit;
        return TextFormats.Fill(missedFormat, DateText(deadline), over);
    }

    private string DurationText(int days)
    {
        if (!durationTexts.TryGetValue(days, out var text))
        {
            text = TextFormats.Duration(days, language);
            durationTexts[days] = text;
        }

        return text;
    }

    private string NewLayoutStamp()
    {
        layoutStampColumns = viewColumns;
        layoutStampWidth = tableWidth;
        layoutStampLayout = Layout;
        return (++layoutStampCount).ToString(CultureInfo.InvariantCulture);
    }

    private DateOnly InitialDate(GanttSnapshot current)
    {
        var start = current.Start ?? today;
        return start.DayNumber >= 2 ? start.AddDays(-2) : start;
    }

    private TimeAxis CreateAxis(GanttSnapshot current)
    {
        DateOnly start;
        DateOnly end;
        if ((TimeRange is { } range) && (range.End >= range.Start))
        {
            start = range.Start;
            end = range.End;
        }
        else
        {
            start = AddYears(current.Start ?? today, -1);
            end = AddYears(current.Finish ?? today, 1);
        }

        return new TimeAxis(start, end.DayNumber - start.DayNumber + 1, dayWidth);
    }

    private static DateOnly PreviousDay(DateOnly date) => date > DateOnly.MinValue ? date.AddDays(-1) : date;

    private static DateOnly AddYears(DateOnly date, int years)
    {
        var year = date.Year + years;
        if (year < 1)
        {
            return DateOnly.MinValue;
        }

        if (year > 9999)
        {
            return DateOnly.MaxValue;
        }

        return date.AddYears(years);
    }

    private void Subscribe(Gantt? gantt)
    {
        if (ReferenceEquals(subscribed, gantt))
        {
            return;
        }

        if (subscribed is not null)
        {
            subscribed.Changed -= OnGanttChanged;
        }

        previewing?.Answer.TrySetResult(false);
        var replaced = subscribed is not null;
        subscribed = gantt;
        if (gantt is null)
        {
            return;
        }

        gantt.UseRegisteredOptions(RegisteredOptions);
        gantt.Changed += OnGanttChanged;
        if (replaced)
        {
            firstDate = null;
            lastDate = null;
            pendingScroll = null;
        }
    }

    private void OnGanttChanged(object? sender, GanttChangedEventArgs e)
    {
        RecordChange(e);
        _ = InvokeAsync(async () =>
        {
            if (IsDisposed)
            {
                return;
            }

            if ((e.Origin == GanttChangeOrigin.Load) && ReferenceEquals(sender, subscribed))
            {
                ApplyFilter(e.After);
            }

            if ((e.RenamedTasks.Length > 0) && ReferenceEquals(sender, subscribed))
            {
                await RenameAsync(e.RenamedTasks).ConfigureAwait(true);
            }

            await RefreshPreviewAsync().ConfigureAwait(true);
            StateHasChanged();
            Prepare();
            await PruneSelectionAsync().ConfigureAwait(true);
            await RefreshCommandsAsync().ConfigureAwait(true);
        });
    }

    private void StartClock()
    {
        var provider = TimeProvider ?? TimeProvider.System;
        today = DateOnly.FromDateTime(provider.GetLocalNow().DateTime);
        if (ReferenceEquals(provider, timerProvider) && (midnight is not null))
        {
            return;
        }

        midnight?.Dispose();
        timerProvider = provider;
        midnight = provider.CreateTimer(static state => ((MusselGanttView)state!).OnMidnight(), this, UntilMidnight(provider), Timeout.InfiniteTimeSpan);
    }

    private static TimeSpan UntilMidnight(TimeProvider provider)
    {
        var now = provider.GetLocalNow();
        var next = now.Date.AddDays(1);
        var wait = next - now.DateTime;
        return wait > TimeSpan.Zero ? wait + TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(1);
    }

    private void OnMidnight() =>
        _ = InvokeAsync(() =>
        {
            if (IsDisposed || (timerProvider is not { } provider))
            {
                return;
            }

            today = DateOnly.FromDateTime(provider.GetLocalNow().DateTime);
            midnight?.Change(UntilMidnight(provider), Timeout.InfiniteTimeSpan);
            StateHasChanged();
        });
}
