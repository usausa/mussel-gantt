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

    internal const double StandardDayWidth = 24;

    private const int AssumedRows = 40;

    private const double AssumedWidth = 1600;

    private const double MaxTimelineWidth = 1 << 22;

    private const double EdgeShare = 0.25;

    private const int EdgeDays = 183;

    private const int ReasonLimit = 10;

    private const int DefaultPaletteSize = 8;

    private const int BaselineLimit = 3;

    private static readonly TimeSpan InitialLead = TimeSpan.FromHours(2);

    private readonly string viewId = GanttIds.Create()[..8];

    private readonly HashSet<string> givenParameters = new(StringComparer.Ordinal);

    private IJSObjectReference? module;

    private IJSObjectReference? controller;

    private DotNetObjectReference<GanttScriptBridge>? self;

    private Gantt? subscribed;

    private IReadOnlyList<GanttColumn>? columnsParameter;

    private IReadOnlyList<GanttColumn> columns = GanttColumn.Defaults;

    private IReadOnlyCollection<string>? collapsedParameter;

    private ImmutableHashSet<string> collapsed = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    private IReadOnlyCollection<string>? collapsedResourcesParameter;

    private ImmutableHashSet<string> collapsedResources = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    private GanttViewMode? viewModeParameter;

    private GanttViewMode viewMode;

    private double? tableWidthParameter;

    private double tableWidth = DefaultTableWidth;

    private double dayWidthParameter = Double.NaN;

    private double dayWidth = 24;

    private (GanttPrecision Precision, double Min, double? Max)? dayWidthLimits;

    private bool dayWidthClamped;

    private GanttScrollPosition? positionParameter;

    private GanttScrollPosition? reportedPosition;

    private GanttScrollPosition? shownPosition;

    private DateOnly? extendedStart;

    private DateOnly? extendedEnd;

    private GanttScrollPosition? startPosition;

    private int scrollCount;

    private string? scrollTarget;

    private (TimeAxis Axis, int Rows, string? Tall) placeKey;

    private int placeStamp;

    private GanttSnapshot snapshot = GanttSnapshot.Empty;

    private RowLayout layout = new(GanttSnapshot.Empty, new RowOptions([]));

    private readonly RowBlocks blocks = new();

    private int rowStamp;

    private (RowLayout Layout, string? Text)? tallRows;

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

    private string calendarLabel = string.Empty;

    private string yesText = string.Empty;

    private string noText = string.Empty;

    private string baselineFormat = string.Empty;

    private string namedBaselineFormat = string.Empty;

    private string missedFormat = string.Empty;

    private Dictionary<int, string> dateTexts = [];

    private Dictionary<(GanttDurationUnit Unit, double Value), string> durationTexts = [];

    private GanttColors colors = new(GanttSnapshot.Empty, default);

    private readonly KeptContents<string, TaskInputs, TableRowData> tableRows = new(StringComparer.Ordinal);

    private readonly KeptContents<string, TaskInputs, BarRowData> barRows = new(StringComparer.Ordinal);

    private readonly Dictionary<string, string> taskClasses = new(StringComparer.Ordinal);

    private object? taskClassesKey;

    private readonly Dictionary<GanttDependencyKey, string?> dependencyClasses = [];

    private (GanttSnapshot Snapshot, Func<GanttDependency, string?>? ClassOf) dependencyClassesKey;

    private object? lineOptionsKey;

    private object lineStamp = new();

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

    private DateTime now;

    private DateTime? progressAsOf;

    private bool? readOnlyParameter;

    private GanttDependencyTypes? allowedTypesParameter;

    private bool? taskPathParameter;

    private bool showTaskPath;

    private bool? criticalPathParameter;

    private bool showCriticalPath;

    private bool? baselineShownParameter;

    private bool showBaseline;

    private IReadOnlyList<GanttBaseline>? baselinesParameter;

    private GanttBaseline[] baselines = [];

    private bool? changePreviewParameter;

    private bool showChangePreview;

    private GanttBaselineComparison? comparison;

    private ITimer? clock;

    private TimeProvider? timerProvider;

    private TimeZoneInfo? zone;

    private bool timerHourly;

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
    public GanttWbsFormat? WbsFormat { get; set; }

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
    public GanttViewMode ViewMode { get; set; }

    [Parameter]
    public EventCallback<GanttViewMode> ViewModeChanged { get; set; }

    [Parameter]
    public IReadOnlyCollection<string>? CollapsedResourceIds { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyCollection<string>> CollapsedResourceIdsChanged { get; set; }

    [Parameter]
    public GanttPrecision Precision { get; set; }

    [Parameter]
    public GanttDurationUnit? DurationUnit { get; set; }

    [Parameter]
    public GanttSnap Snap { get; set; }

    [Parameter]
    public bool HideNonWorkingDays { get; set; }

    [Parameter]
    public double DayWidth { get; set; } = StandardDayWidth;

    [Parameter]
    public EventCallback<double> DayWidthChanged { get; set; }

    [Parameter]
    public double MinDayWidth { get; set; } = 0.5;

    [Parameter]
    public double? MaxDayWidth { get; set; }

    [Parameter]
    public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Monday;

    [Parameter]
    public int FiscalYearStartMonth { get; set; } = 1;

    [Parameter]
    public GanttFiscalYearNaming FiscalYearNaming { get; set; }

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
    public bool ShowDependencyLabels { get; set; }

    [Parameter]
    public GanttDependencyTypes AllowedDependencyTypes { get; set; } = GanttDependencyTypes.All;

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
    public IReadOnlyList<GanttBaseline>? Baselines { get; set; }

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
    public Func<GanttDependency, string?>? DependencyClass { get; set; }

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

    internal bool Hourly => Precision == GanttPrecision.Hour;

    internal bool ByResource => viewMode == GanttViewMode.Resources;

    internal TimePlace Place => new(Axis, Hourly);

    internal GanttDurationUnit ShownDurationUnit => DurationUnit ?? (Hourly ? GanttDurationUnit.WorkingHours : GanttDurationUnit.WorkingDays);

    internal GanttSnap ShownSnap => Snap.Unit switch
    {
        GanttSnapUnit.Auto => default,
        GanttSnapUnit.Minutes or GanttSnapUnit.Hours when !Hourly => new GanttSnap(1, GanttSnapUnit.Days),
        _ => Snap with { Count = Math.Max(1, Snap.Count) }
    };

    internal int FirstRow => Math.Clamp(firstRow, 0, Math.Max(0, layout.Count - 1));

    internal int LastRow { get => Math.Clamp(field, FirstRow, Math.Max(0, layout.Count - 1)); private set; } = AssumedRows;

    internal int FirstBlock => FirstRow / RowBlocks.Size;

    internal int LastBlock => LastRow / RowBlocks.Size;

    internal int RenderFirst => FirstBlock * RowBlocks.Size;

    internal int RenderLast => Math.Min(Math.Max(0, layout.Count - 1), ((LastBlock + 1) * RowBlocks.Size) - 1);

    internal int FirstDay => Math.Clamp(Axis.DayOf(firstDate ?? Axis.Origin), 0, Axis.ShownCount - 1);

    internal int LastDay => Math.Clamp(Axis.DayOf(lastDate ?? Axis.Origin), FirstDay, Axis.ShownCount - 1);

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private MusselGanttOptions? RegisteredOptions => Services.GetService(typeof(MusselGanttOptions)) as MusselGanttOptions;

    private TaskNumbering TaskNumbers => new(Numbering, WbsFormat);

    private ScaleRules ScaleRules => new(FirstDayOfWeek, Math.Clamp(FiscalYearStartMonth, 1, 12), FiscalYearNaming);

    private bool ShowsTable => Layout != GanttLayout.Timeline;

    private bool ShowsTimeline => Layout != GanttLayout.Table;

    private double HeadHeight => RowHeight * 2;

    private double BodyHeight => (layout.TotalUnits * RowHeight) + (ShowsTable ? BarSpace : 0);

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

    private string? TallRows
    {
        get
        {
            if ((tallRows is not { } cached) || !ReferenceEquals(cached.Layout, layout))
            {
                cached = (layout, layout.Uniform ? null : String.Join(',', layout.TallRows().Select(static x => $"{x.Index.ToString(CultureInfo.InvariantCulture)}:{x.Units.ToString(CultureInfo.InvariantCulture)}")));
                tallRows = cached;
            }

            return cached.Text;
        }
    }

    private string LayoutStamp => (field is { } stamp) && ReferenceEquals(layoutStampColumns, viewColumns) && layoutStampWidth.Equals(tableWidth) && (layoutStampLayout == Layout)
        ? stamp
        : field = NewLayoutStamp();

    private int PaletteSize => Palette is { Count: > 0 } palette ? palette.Count : DefaultPaletteSize;

    private double ShownMaxDayWidth => MaxDayWidth ?? (Hourly ? TimeScale.HourMaxDayWidth : 64);

    public IReadOnlyList<GanttLegendItem> GetLegend()
    {
        Prepare();
        var items = new List<GanttLegendItem>();
        if (ColorMode == GanttColorMode.Resource)
        {
            foreach (var resource in snapshot.Resources)
            {
                if (LegendColor(colors.Resources[resource.Id]) is { } value)
                {
                    items.Add(new GanttLegendItem(resource.Id, resource.Name, value));
                }
            }

            return items;
        }

        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            var task = snapshot.Tasks[row];
            var source = (task.Color is not null) || ((ColorMode == GanttColorMode.Group) && (snapshot.SizeAt(row) > 1) && (snapshot.LevelAt(row) == AutoColorLevel));
            if (source && (LegendColor(colors.At(row)) is { } value))
            {
                items.Add(new GanttLegendItem(task.Id, task.Name, value));
            }
        }

        return items;
    }

    public override Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            givenParameters.Add(parameter.Name);
        }

        return base.SetParametersAsync(parameters);
    }

    public async ValueTask DisposeAsync()
    {
        IsDisposed = true;
        Subscribe(null);
        clock?.Dispose();
        clock = null;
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

        if (FrozenColumns != frozenParameter)
        {
            frozenParameter = FrozenColumns;
            frozenColumns = Math.Max(0, FrozenColumns);
        }

        if (!ReferenceEquals(CollapsedIds, collapsedParameter))
        {
            collapsedParameter = CollapsedIds;
            collapsed = CollapsedIds is null ? ImmutableHashSet.Create<string>(StringComparer.Ordinal) : ImmutableHashSet.CreateRange(StringComparer.Ordinal, CollapsedIds);
        }

        if (!ReferenceEquals(CollapsedResourceIds, collapsedResourcesParameter))
        {
            collapsedResourcesParameter = CollapsedResourceIds;
            collapsedResources = CollapsedResourceIds is null ? ImmutableHashSet.Create<string>(StringComparer.Ordinal) : ImmutableHashSet.CreateRange(StringComparer.Ordinal, CollapsedResourceIds);
        }

        if (ViewMode != viewModeParameter)
        {
            var refresh = viewModeParameter is not null;
            viewModeParameter = ViewMode;
            if (viewMode != ViewMode)
            {
                HoldAnchor();
                viewMode = ViewMode;
            }

            if (refresh)
            {
                Commands.Refresh();
            }
        }

        if (!Nullable.Equals(TableWidth, tableWidthParameter))
        {
            tableWidthParameter = TableWidth;
            tableWidth = Math.Max(MinTableWidth, TableWidth ?? DefaultTableWidth);
        }

        var shownWidth = dayWidth;
        if (!DayWidth.Equals(dayWidthParameter))
        {
            dayWidthParameter = DayWidth;
            dayWidth = ClampDayWidth(DayWidth);
            dayWidthClamped |= !dayWidth.Equals(DayWidth);
        }

        if (dayWidthLimits != (Precision, MinDayWidth, MaxDayWidth))
        {
            var clamped = ClampDayWidth(dayWidth);
            dayWidthClamped |= !clamped.Equals(dayWidth);
            if ((dayWidthLimits is not null) && !clamped.Equals(shownWidth) && (shownPosition is { } shown))
            {
                startPosition = shown;
                firstDate = null;
                lastDate = null;
            }

            dayWidthLimits = (Precision, MinDayWidth, MaxDayWidth);
            dayWidth = clamped;
        }

        if (ScrollPosition != positionParameter)
        {
            positionParameter = ScrollPosition;
            if ((ScrollPosition is { } requested) && (requested != reportedPosition))
            {
                startPosition = requested;
                reportedPosition = null;
                firstDate = null;
                lastDate = null;
            }
        }

        if (ReadOnly != readOnlyParameter)
        {
            var refresh = readOnlyParameter is not null;
            readOnlyParameter = ReadOnly;
            if (refresh)
            {
                Commands.Refresh();
            }
        }

        if (AllowedDependencyTypes != allowedTypesParameter)
        {
            var refresh = allowedTypesParameter is not null;
            allowedTypesParameter = AllowedDependencyTypes;
            if (refresh)
            {
                Commands.Refresh();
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

        if ((ShowBaseline != baselineShownParameter) || !ReferenceEquals(Baselines, baselinesParameter))
        {
            var refresh = baselineShownParameter is not null;
            if (ShowBaseline != baselineShownParameter)
            {
                baselineShownParameter = ShowBaseline;
                showBaseline = ShowBaseline;
            }

            baselinesParameter = Baselines;
            GanttBaseline[] given = Baselines is null ? [] : [.. Baselines.Take(BaselineLimit)];
            if (!given.AsSpan().SequenceEqual(baselines))
            {
                baselines = given;
            }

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
        UpdateSort(load);
        UpdateGroups(load);
        StartClock();
    }

    private bool IsBound<T>(EventCallback<T> changed, string name) => changed.HasDelegate && givenParameters.Contains(name);

    private double ClampDayWidth(double value)
    {
        var low = Math.Max(0.1, Math.Min(MinDayWidth, ShownMaxDayWidth));
        var high = Math.Max(low, ShownMaxDayWidth);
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
            calendarLabel = options.ColumnName(GanttColumnKind.Calendar, uiCulture);
            yesText = options.Text(uiCulture, static x => x.YesText);
            noText = options.Text(uiCulture, static x => x.NoText);
            baselineFormat = options.Text(uiCulture, static x => x.BaselineFormat);
            namedBaselineFormat = options.Text(uiCulture, static x => x.NamedBaselineFormat);
            missedFormat = options.Text(uiCulture, static x => x.MissedDeadlineFormat);
        }

        var differing = current.DifferingFrom(layout.Snapshot);
        var rows = Rows with { Total = ShowTotalRow, Empty = !ReadOnly && Gantt.CanChangeTasks && !ByResource };
        var sameRows = true;
        if (!layout.IsFor(current, rows))
        {
            var next = layout.After(current, rows, differing);
            sameRows = next.SameRows(layout);
            if (!sameRows)
            {
                rowStamp++;
            }

            layout = next;
        }

        PlaceAnchor();
        snapshot = current;
        if (!ReferenceEquals(current.Work, shownCalendar))
        {
            shownCalendar = current.Work;
            calendarStamp++;
        }

        progressAsOf = ProgressDate == GanttProgressDate.Today ? current.Work.DayEnd(PreviousDay(today)) : current.StatusDate;
        if ((columnsKey is not { } shown) || !ReferenceEquals(shown.Columns, columns) || (shown.Frozen != frozenColumns))
        {
            columnsKey = (columns, frozenColumns);
            viewColumns = new ViewColumns(columns, frozenColumns);
        }

        var coloring = new ColorOptions(ColorMode, AutoColorLevel, PaletteSize);
        var keepsOthers = colors.IsFor(current, coloring);
        if (!keepsOthers)
        {
            colors = colors.After(current, coloring, differing);
            keepsOthers = colors.KeepsOthers;
        }

        Axis = CreateAxis(current);
        if (placeKey != (Axis, rowStamp, TallRows))
        {
            placeKey = (Axis, rowStamp, TallRows);
            placeStamp++;
        }

        band = TimeScale.Band(Axis.DayWidth, textSize, Hourly, Axis.WeekDays);
        if ((firstDate is null) || (lastDate is null))
        {
            var position = startPosition ?? new GanttScrollPosition(InitialDate(current), 0);
            var screenDays = (int)Math.Ceiling(AssumedWidth / Axis.DayWidth);
            var startDay = Axis.DayOf(Dates.Day(position.Date));
            firstDate = Axis.DateAt(startDay - screenDays);
            lastDate = Axis.DateAt(startDay + (2 * screenDays));
            var top = layout.IndexAtUnit((int)Math.Floor(position.Top / RowHeight));
            firstRow = Math.Max(0, top - (AssumedRows / 2));
            LastRow = top + AssumedRows;
            shownPosition = position;
            scrollCount++;
            scrollTarget = String.Create(CultureInfo.InvariantCulture, $"{scrollCount} {TimePlace.Days(position.Date)} {position.Top}");
        }

        blocks.MoveTo(layout, RenderFirst, layout.Count == 0 ? -1 : RenderLast, sameRows, differing, keepsOthers);
        var classesKey = (current, TaskClass, progressAsOf, showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null);
        if (!Equals(classesKey, taskClassesKey))
        {
            taskClassesKey = classesKey;
            taskClasses.Clear();
        }

        var dependencyKey = (current, DependencyClass);
        if (dependencyKey != dependencyClassesKey)
        {
            dependencyClassesKey = dependencyKey;
            dependencyClasses.Clear();
        }

        var rowOptions = ((current.Resources, current.CalendarIndex), (TaskNumbers, Hourly, ShownDurationUnit), (options, language, uiCulture.Name), (TaskPermissions, ReadOnly), (TaskClass, ShowLateTasks, progressAsOf), viewColumns.HasSlack || showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths, viewColumns.HasSlack, showCriticalPath) : ((int, bool, bool, bool)?)null, viewColumns.HasBaseline ? FirstBaseline : null, (filtered, Grouped), shownPreview);
        if (tableRows.Begin(colors, rowOptions))
        {
            totalRow = null;
        }

        var barOptions = ((current.Resources, current.CalendarIndex), (Axis.Origin, Axis.DayWidth, Axis.Shown, Hourly, ShownDurationUnit), BarLabels, SingleDayBars, RowHeight, (TooltipText, TaskClass, barHeight), (options, language, uiCulture.Name), TaskNumbers, (TaskPermissions, ReadOnly), (ShowLateTasks, ShowProgressLine, progressAsOf), showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null, showBaseline ? baselines : null, showTaskPath, shownPreview);
        if (barRows.Begin(colors, barOptions))
        {
            totalBar = null;
        }

        FollowRollups(differing, keepsOthers);
        var lineOptions = ((Axis.Origin, Axis.DayWidth, Axis.Shown, Hourly), RowHeight, SingleDayBars, barHeight, showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null, DependencyClass, ShowDependencyLabels ? (language, textSize) : ((GanttLanguage, double)?)null);
        if (!Equals(lineOptions, lineOptionsKey))
        {
            lineOptionsKey = lineOptions;
            lineStamp = new object();
        }

        exportRendered = exportFrames.Count > 0;
    }

    private RowOptions Rows => new(ByResource ? collapsedResources : Grouped ? collapsedGroups : collapsed) { Filtered = filtered, ByResource = ByResource, Hourly = Hourly, Sort = sort, Groups = groups };

    private RowLayout ShownLayout(GanttSnapshot current) =>
        layout.IsFor(current, Rows with { Total = layout.Options.Total, Empty = layout.Options.Empty }) ? layout : new RowLayout(current, Rows);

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

    private string? AddedParent(GanttSnapshot current) => Grouped ? null : LastShownTask(current)?.ParentId;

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

    private TaskInputs InputsOf(GanttTask task, int row) =>
        new(snapshot.NodeAt(row), null, colors.At(row), PermissionsOf(task), TaskClass is null ? null : ClassesOf(task, row), null, CriticalStateOf(snapshot.Index.Rows.SlotAt(row)));

    private string ClassesOf(GanttTask task, int row)
    {
        if (!taskClasses.TryGetValue(task.Id, out var classes))
        {
            var schedule = progressAsOf is { } asOf ? snapshot.ScheduleAt(row, asOf).State : (GanttScheduleState?)null;
            classes = TaskClasses.Join(TaskClass?.Invoke(task), task.Progress, schedule, showCriticalPath && Critical.StateOf(snapshot.Index.Rows.SlotAt(row)).IsCritical);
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

    private GanttSnapshot? FirstBaseline => baselines is [var first, ..] ? first.Snapshot : null;

    private GanttBaselineComparison? ComparisonOf()
    {
        if (FirstBaseline is not { } baseline)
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

    private static string CalendarText(GanttSnapshot current, GanttTask task) =>
        (task.CalendarId is { } id) && !current.HasChildren(task.Id) && (current.FindCalendar(id) is { } calendar) ? CalendarName(calendar) : string.Empty;

    private static string CalendarName(GanttCalendar calendar) => String.IsNullOrEmpty(calendar.Name) ? calendar.Id : calendar.Name;

    private string IgnoreText(GanttSnapshot current, GanttTask task) =>
        current.HasChildren(task.Id) ? string.Empty : task.IgnoreResourceCalendars ? yesText : noText;

    private string? MissedText(GanttTask task)
    {
        var work = snapshot.WorkOf(task);
        if ((task.Deadline is not { } deadline) || (work.Compare(task.Finish, deadline) <= 0))
        {
            return null;
        }

        return TextFormats.Fill(missedFormat, DateTimeText(deadline, true), DurationText(work.Days(deadline, task.Finish), work.WorkingTime(deadline, task.Finish)));
    }

    private string DurationText(double days)
    {
        if (!durationTexts.TryGetValue((GanttDurationUnit.WorkingDays, days), out var text))
        {
            text = TextFormats.Duration(days, language);
            durationTexts[(GanttDurationUnit.WorkingDays, days)] = text;
        }

        return text;
    }

    private string DurationText(double days, TimeSpan time)
    {
        var unit = ShownDurationUnit;
        var value = DurationValue(days, time);
        if (!durationTexts.TryGetValue((unit, value), out var text))
        {
            text = TextFormats.Duration(value, unit, language);
            durationTexts[(unit, value)] = text;
        }

        return text;
    }

    private double DurationValue(double days, TimeSpan time) => ShownDurationUnit switch
    {
        GanttDurationUnit.WorkingHours => Math.Round(time.TotalHours, 2),
        GanttDurationUnit.WorkingMinutes => Math.Round(time.TotalMinutes, 2),
        _ => days
    };

    private string DateTimeText(DateTime time, bool end) => Hourly ? TextFormats.DateTimeWithDay(time, end, language) : DateText(end ? Dates.EndDay(time) : Dates.Day(time));

    private string EditDateTime(DateTime time, bool end) => Hourly ? TextFormats.EditDateTime(time, end, language) : EditDate(end ? Dates.EndDay(time) : Dates.Day(time));

    private string NewLayoutStamp()
    {
        layoutStampColumns = viewColumns;
        layoutStampWidth = tableWidth;
        layoutStampLayout = Layout;
        return (++layoutStampCount).ToString(CultureInfo.InvariantCulture);
    }

    private DateTime InitialDate(GanttSnapshot current)
    {
        if (Hourly && (current.Start is { } begin))
        {
            return begin.Ticks >= InitialLead.Ticks ? begin - InitialLead : begin;
        }

        var start = StartDayOf(current);
        return (start.DayNumber >= 2 ? start.AddDays(-2) : start).ToDateTime(TimeOnly.MinValue);
    }

    private TimeAxis CreateAxis(GanttSnapshot current)
    {
        DateOnly start;
        DateOnly end;
        if ((TimeRange is { } range) && (range.End >= range.Start))
        {
            start = Dates.Day(range.Start);
            end = Dates.FinishDay(range.Start, range.End);
        }
        else
        {
            start = AddYears(StartDayOf(current), -1);
            end = AddYears(FinishDayOf(current), 1);
            var room = MaxTimelineDays - (end.DayNumber - start.DayNumber + 1);
            start = Earlier(start, extendedStart, ref room);
            end = Later(end, extendedEnd, ref room);
        }

        return new TimeAxis(start, end.DayNumber - start.DayNumber + 1, dayWidth, HideNonWorkingDays ? current.Work : null);
    }

    private int MaxTimelineDays => (int)(MaxTimelineWidth / ClampDayWidth(ShownMaxDayWidth));

    private static DateOnly Earlier(DateOnly date, DateOnly? wanted, ref int room)
    {
        var days = Math.Clamp(date.DayNumber - (wanted ?? date).DayNumber, 0, Math.Max(0, room));
        room -= days;
        return date.AddDays(-days);
    }

    private static DateOnly Later(DateOnly date, DateOnly? wanted, ref int room)
    {
        var days = Math.Clamp((wanted ?? date).DayNumber - date.DayNumber, 0, Math.Max(0, room));
        room -= days;
        return date.AddDays(days);
    }

    private bool ExtendTimeRange(double left, double shownDays)
    {
        if (((TimeRange is { } range) && (range.End >= range.Start)) || !ShowsTimeline)
        {
            return false;
        }

        var near = Math.Min(shownDays * EdgeShare, EdgeDays);
        var start = Axis.Origin;
        var end = start.AddDays(Axis.DayCount - 1);
        var room = MaxTimelineDays - Axis.DayCount;
        var before = left - start.DayNumber < near ? Earlier(start, AddYears(start, -1), ref room) : start;
        var after = end.DayNumber + 1 - (left + shownDays) < near ? Later(end, AddYears(end, 1), ref room) : end;
        if ((before == start) && (after == end))
        {
            return false;
        }

        extendedStart = before == start ? extendedStart : before;
        extendedEnd = after == end ? extendedEnd : after;
        return true;
    }

    private DateOnly StartDayOf(GanttSnapshot current) => current.Start is { } start ? Dates.Day(start) : today;

    private long ProjectValue(bool finish)
    {
        if (!Hourly)
        {
            return (finish ? FinishDayOf(snapshot) : StartDayOf(snapshot)).DayNumber;
        }

        if ((snapshot.Start is { } start) && (snapshot.Finish is { } end))
        {
            return TimePlace.Minutes(finish ? end : start);
        }

        return ((long)today.DayNumber + (finish ? 1 : 0)) * TimeSpan.MinutesPerDay;
    }

    private DateOnly FinishDayOf(GanttSnapshot current) => (current.Start is { } start) && (current.Finish is { } finish) ? Dates.FinishDay(start, finish) : today;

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
            startPosition = null;
            extendedStart = null;
            extendedEnd = null;
        }
    }

    private void OnGanttChanged(object? sender, GanttChangedEventArgs e)
    {
        RecordChange(e);
        _ = InvokeAsync(() => FollowAsync(sender, e));
    }

    private async Task FollowAsync(object? sender, GanttChangedEventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            if ((e.Origin == GanttChangeOrigin.Load) && ReferenceEquals(sender, subscribed))
            {
                ApplyFilter(e.After);
                ApplySort(e.After);
                ApplyGroups(e.After);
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
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }
        }
    }

    private void StartClock()
    {
        var provider = TimeProvider ?? TimeProvider.System;
        if (!ReferenceEquals(provider, timerProvider) || (clock is null) || (timerHourly != Hourly))
        {
            RestartClock(provider);
            return;
        }

        ReadClock();
    }

    private void RestartClock(TimeProvider provider)
    {
        clock?.Dispose();
        timerProvider = provider;
        timerHourly = Hourly;
        clock = provider.CreateTimer(static state => ((MusselGanttView)state!).OnClock(), this, UntilTick(ReadClock(), Hourly), Timeout.InfiniteTimeSpan);
    }

    private static TimeSpan UntilTick(DateTime current, bool hourly)
    {
        var next = hourly ? new DateTime(current.Ticks - (current.Ticks % TimeSpan.TicksPerMinute)).AddMinutes(1) : current.Date.AddDays(1);
        var wait = next - current;
        return wait > TimeSpan.Zero ? wait + TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(1);
    }

    private DateTime ReadClock()
    {
        var current = BrowserZone.Now(TimeProvider, zone);
        today = DateOnly.FromDateTime(current);
        now = new DateTime(current.Ticks - (current.Ticks % TimeSpan.TicksPerMinute));
        return current;
    }

    private void OnClock() =>
        _ = InvokeAsync(() =>
        {
            if (IsDisposed)
            {
                return;
            }

            clock?.Change(UntilTick(ReadClock(), timerHourly), Timeout.InfiniteTimeSpan);
            StateHasChanged();
        });
}
