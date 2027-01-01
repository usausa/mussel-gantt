namespace MusselGantt;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const double LabelGap = 6;

    private const double BaseMarkHalf = 3;

    private const double RowCalendarDayWidth = 4;

    private static readonly object EvenRows = new();

    private BarRowData? totalBar;

    private BarRowData? previousTotalBar;

    private RenderFragment TimelineHead => builder =>
    {
        builder.OpenComponent<GanttScaleView>(0);
        builder.AddComponentParameter(1, nameof(GanttScaleView.Axis), Axis);
        builder.AddComponentParameter(11, nameof(GanttScaleView.Hourly), Hourly);
        builder.AddComponentParameter(2, nameof(GanttScaleView.FirstDay), FirstDay);
        builder.AddComponentParameter(3, nameof(GanttScaleView.LastDay), LastDay);
        builder.AddComponentParameter(4, nameof(GanttScaleView.Language), language);
        builder.AddComponentParameter(5, nameof(GanttScaleView.Work), snapshot.Work);
        builder.AddComponentParameter(6, nameof(GanttScaleView.StatusDate), snapshot.StatusDate);
        builder.AddComponentParameter(7, nameof(GanttScaleView.Rules), ScaleRules);
        builder.AddComponentParameter(8, nameof(GanttScaleView.RowHeight), RowHeight);
        builder.AddComponentParameter(9, nameof(GanttScaleView.TextSize), textSize);
        builder.AddComponentParameter(10, nameof(GanttScaleView.Markers), Markers);
        builder.CloseComponent();
    };

    private RenderFragment TimelineBody => builder =>
    {
        builder.OpenElement(0, "svg");
        builder.AddAttribute(1, "class", "mussel-gantt-chart");
        builder.AddAttribute(2, "width", Svg.Number(Axis.Width));
        builder.AddAttribute(3, "height", Svg.Number(BodyHeight));
        AddDefs(builder, Arrows);
        AddChart(builder, new ChartFrame(FirstDay, LastDay, blocks, BodyHeight, Arrows, HatchPrefix, CurrentTaskPath()));
        builder.CloseElement();
    };

    private RenderFragment Indicators => builder =>
    {
        if (layout.Count == 0)
        {
            return;
        }

        foreach (var block in blocks.Items)
        {
            var place = block.PlaceAt(RowTop(block.First));
            builder.OpenElement(0, "div");
            builder.SetKey(block.Key);
            builder.AddAttribute(1, "class", "mussel-gantt-block");
            builder.AddAttribute(2, "data-block", place.Number);
            builder.AddAttribute(3, "style", place.Style);
            builder.OpenComponent<GanttIndicatorBlock>(4);
            builder.AddComponentParameter(5, nameof(GanttIndicatorBlock.Items), IndicatorItems(block));
            builder.CloseComponent();
            builder.CloseElement();
        }

        if (LinkIndicatorsShown)
        {
            builder.OpenComponent<GanttLinkIndicators>(6);
            builder.AddComponentParameter(7, nameof(GanttLinkIndicators.Ends), linkEndsText ??= LinkEnds);
            builder.AddComponentReferenceCapture(8, value => linkIndicators = (GanttLinkIndicators)value);
            builder.CloseComponent();
        }
    };

    private IndicatorItem[] IndicatorItems(RowBlock block)
    {
        var bars = BarsOf(block);
        var key = new IndicatorKey(block.Rows, StampFor(block, barRows, false), bars, Axis.Width, RowHeight);
        if (block.Indicators.Has(key))
        {
            return block.Indicators.Value!;
        }

        var items = new List<IndicatorItem>(bars.Length);
        for (var i = 0; i < bars.Length; i++)
        {
            if ((bars[i] is { } data) && (data.Right > 0) && (data.Left < Axis.Width))
            {
                items.Add(new IndicatorItem(i, data.Left, data.Right, data.Tooltip, KeyOf(block.First + i), data.Tentative, TopIn(block, i)));
            }
        }

        return block.Indicators.Set(key, BlockItems.Merge(block.Indicators.Value, [.. items]));
    }

    private int TopIn(RowBlock block, int offset) => RowTop(block.First + offset) - RowTop(block.First);

    private Func<string?>? linkEndsText;

    private GanttLinkIndicators? linkIndicators;

    private bool LinkIndicatorsShown => ShowDependencies && ShowOffscreenIndicators && ShowsTimeline && !ByResource;

    private ((RowLayout Layout, TimeAxis Axis, bool Hourly, int RowHeight, bool SingleDayBars, double BarHeight, CultureInfo UICulture, string Id) Key, string? Text)? linkEnds;

    private readonly Kept<(object Rows, int First, int Last, double Left, double Right, int RowHeight), string> rowLines = new();

    private readonly Kept<BoundaryKey, string> lowerLines = new();

    private readonly Kept<BoundaryKey, string> upperLines = new();

    private BarRowItem[]? origins;

    private (GanttSnapshot Snapshot, string Id, TaskPathView View)? taskPath;

    private LinkMarkers Arrows => field ??= new LinkMarkers(kind => kind.Length == 0 ? $"mussel-gantt-arrow-{viewId}" : $"mussel-gantt-arrow-{kind}-{viewId}", true, true);

    private string HatchPrefix => field ??= $"mussel-gantt-hatch-{viewId}-";

    private static void AddVerticalLine(RenderTreeBuilder builder, int sequence, string classes, double x, double top, double bottom)
    {
        builder.OpenElement(sequence, "line");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "x1", Svg.Number(x));
        builder.AddAttribute(sequence + 3, "x2", Svg.Number(x));
        builder.AddAttribute(sequence + 4, "y1", Svg.Number(top));
        builder.AddAttribute(sequence + 5, "y2", Svg.Number(bottom));
        builder.CloseElement();
    }

    private static void AddDefs(RenderTreeBuilder builder, LinkMarkers arrows)
    {
        builder.OpenElement(200, "defs");
        foreach (var (id, classes) in arrows.Defs)
        {
            AddMarker(builder, id, classes);
        }

        builder.CloseElement();
    }

    private CriticalIndex Critical
    {
        get
        {
            var value = new CriticalOptions(CriticalSlackLimit, MultipleCriticalPaths);
            if (field?.Options != value)
            {
                field = new CriticalIndex(value);
            }

            field.MoveTo(snapshot);
            return field;
        }
    }

    private CriticalState CriticalStateOf(int slot) =>
        showCriticalPath ? Critical.StateOf(slot) : viewColumns.HasSlack ? Critical.StateOf(slot) with { IsCritical = false } : default;

    private TaskPathView? CurrentTaskPath()
    {
        if (!showTaskPath || (Selection.ActiveTaskId is not { } id) || (snapshot.Find(id) is null))
        {
            return null;
        }

        if ((taskPath is { } cached) && ReferenceEquals(cached.Snapshot, snapshot) && String.Equals(cached.Id, id, StringComparison.Ordinal))
        {
            return cached.View;
        }

        var view = new TaskPathView(snapshot, id, snapshot.GetTaskPath(id));
        taskPath = (snapshot, id, view);
        return view;
    }

    private void AddChart(RenderTreeBuilder builder, ChartFrame frame)
    {
        var first = Axis.FirstDateAt(frame.FirstDay);
        var last = Axis.LastDateAt(frame.LastDay);
        var left = Axis.X(first);
        var right = Axis.XEnd(last);
        var rows = frame.Blocks.Items.Count > 0;
        var top = rows ? RowTop(frame.FirstRow) : 0;
        var bottom = rows ? RowTop(frame.LastRow) + RowSpan(frame.LastRow) : 0;
        builder.OpenComponent<GanttOffDaysView>(1);
        builder.AddComponentParameter(2, nameof(GanttOffDaysView.Axis), Axis);
        builder.AddComponentParameter(3, nameof(GanttOffDaysView.Hourly), Hourly);
        builder.AddComponentParameter(4, nameof(GanttOffDaysView.FirstDay), frame.FirstDay);
        builder.AddComponentParameter(5, nameof(GanttOffDaysView.LastDay), frame.LastDay);
        builder.AddComponentParameter(6, nameof(GanttOffDaysView.Work), snapshot.Work);
        builder.AddComponentParameter(7, nameof(GanttOffDaysView.Height), frame.Height);
        builder.CloseComponent();
        var area = new BarArea(left, right, RowHeight, frame.Hatch, frame.Path);
        if (rows)
        {
            builder.OpenRegion(10);
            AddRowCalendars(builder, frame, first, last);
            builder.CloseRegion();
            AddLayer<GanttBandBlock>(builder, 11, "mussel-gantt-bands", frame, block => BandItems(block, left, right));
            if (layout.ByResource)
            {
                PrepareLoads();
                var cells = TimeScale.TimeCells(TimeScale.Lower(band), first, last, ScaleRules, Axis.Shown).ToList();
                AddLayer<GanttLoadBlock>(builder, 12, "mussel-gantt-loads", frame, block => LoadItems(block, cells, last));
            }

            builder.OpenRegion(13);
            AddGridLines(builder, frame, first, last, left, right, top, bottom);
            builder.CloseRegion();
            builder.OpenRegion(14);
            AddMarkers(builder, first, last, top, bottom);
            builder.CloseRegion();
            if (showBaseline && (baselines.Length > 0))
            {
                AddLayer<GanttBaselineBlock>(builder, 15, baselines.Length > 1 ? "mussel-gantt-baselines mussel-gantt-several" : "mussel-gantt-baselines", frame, block => BaselineItems(block, area), BaselineStyle());
            }
        }

        AddLinks(builder, 16, frame, left, right);
        if (rows && (ShownPreview is not null))
        {
            builder.OpenRegion(17);
            AddOrigins(builder, frame, left, right);
            builder.CloseRegion();
        }

        AddLayer<GanttBarBlock>(builder, 18, "mussel-gantt-bars", frame, block => ShapeItems(block, area));
        if (ShowDependencies && ShowDependencyLabels && rows)
        {
            builder.OpenRegion(19);
            AddLinkLabels(builder, frame);
            builder.CloseRegion();
        }

        builder.OpenRegion(20);
        if (ShowToday && (today >= first) && (today <= last))
        {
            AddVerticalLine(builder, 20, "mussel-gantt-today", Hourly ? Axis.X(now) : Place.Center(today), top, bottom);
        }

        if ((snapshot.StatusDate is { } status) && (Dates.EndDay(status) >= first) && (Dates.EndDay(status) <= last))
        {
            AddVerticalLine(builder, 30, "mussel-gantt-status", Place.End(status), top, bottom);
        }

        if (ShowProgressLine && rows && (progressAsOf is { } asOf))
        {
            AddProgressLine(builder, frame, Place.End(asOf), top, bottom);
        }

        builder.CloseRegion();
    }

    private void AddLayer<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TBlock>(RenderTreeBuilder builder, int sequence, string classes, ChartFrame frame, Func<RowBlock, object> itemsOf, string? style = null)
        where TBlock : IComponent
    {
        builder.OpenRegion(sequence);
        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", classes);
        builder.AddAttribute(2, "style", style);
        foreach (var block in frame.Blocks.Items)
        {
            AddBlock<TBlock>(builder, block, itemsOf(block));
        }

        builder.CloseElement();
        builder.CloseRegion();
    }

    private string? BaselineStyle()
    {
        var builder = new StringBuilder();
        if (baselines.Length > 1)
        {
            builder.Append(CultureInfo.InvariantCulture, $"--mussel-gantt-baseline-count:{baselines.Length};");
        }

        for (var i = 0; i < baselines.Length; i++)
        {
            if ((baselines[i].Color is { } color) && ColorValues.IsColor(color))
            {
                builder.Append("--mussel-gantt-baseline").Append(i == 0 ? string.Empty : $"-{(i + 1).ToString(CultureInfo.InvariantCulture)}").Append(':').Append(color).Append(';');
            }
        }

        return builder.Length > 0 ? builder.ToString() : null;
    }

    private void AddBlock<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TBlock>(RenderTreeBuilder builder, RowBlock block, object items)
        where TBlock : IComponent
    {
        var place = block.PlaceAt(RowTop(block.First));
        builder.OpenElement(2, "g");
        builder.SetKey(block.Key);
        builder.AddAttribute(3, "data-block", place.Number);
        builder.AddAttribute(4, "transform", place.Transform);
        builder.OpenComponent<TBlock>(5);
        builder.AddComponentParameter(6, "Items", items);
        builder.CloseComponent();
        builder.CloseElement();
    }

    private void AddProgressLine(RenderTreeBuilder builder, ChartFrame frame, double x, double top, double bottom)
    {
        var half = RowHeight / 2.0;
        var points = new StringBuilder();
        points.Append(Svg.Number(x)).Append(',').Append(Svg.Number(top));
        foreach (var block in frame.Blocks.Items)
        {
            var bars = BarsOf(block);
            for (var i = 0; i < bars.Length; i++)
            {
                var bend = (bars[i] is { } data) && (data.Schedule != GanttScheduleState.OnSchedule) ? data.Point : x;
                points.Append(' ').Append(Svg.Number(bend)).Append(',').Append(Svg.Number(RowTop(block.First + i) + half));
            }
        }

        points.Append(' ').Append(Svg.Number(x)).Append(',').Append(Svg.Number(bottom));
        builder.OpenElement(40, "polyline");
        builder.AddAttribute(41, "class", "mussel-gantt-progress-line");
        builder.AddAttribute(42, "points", points.ToString());
        builder.CloseElement();
    }

    private static void AddMarker(RenderTreeBuilder builder, string id, string classes)
    {
        builder.OpenElement(210, "marker");
        builder.AddAttribute(211, "id", id);
        builder.AddAttribute(212, "class", classes);
        builder.AddAttribute(213, "viewBox", "0 0 8 8");
        builder.AddAttribute(214, "refX", "8");
        builder.AddAttribute(215, "refY", "4");
        builder.AddAttribute(216, "markerWidth", "8");
        builder.AddAttribute(217, "markerHeight", "8");
        builder.AddAttribute(218, "markerUnits", "userSpaceOnUse");
        builder.AddAttribute(219, "orient", "auto");
        builder.OpenElement(220, "path");
        builder.AddAttribute(221, "d", "M0 0L8 4L0 8z");
        builder.CloseElement();
        builder.CloseElement();
    }

    private void AddRowCalendars(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last)
    {
        if (Axis.DayWidth < RowCalendarDayWidth)
        {
            return;
        }

        var project = snapshot.Work;
        var hours = GanttOffDaysView.ShowsHours(Axis, Hourly);

        var path = new StringBuilder();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            if (RowCalendarAt(layout[index]) is not { } work)
            {
                continue;
            }

            var top = RowTop(index);
            for (var date = first; date <= last; date = date.AddDays(1))
            {
                if (RowCalendarDiffers(project, work, date, hours))
                {
                    if (hours)
                    {
                        AppendDifference(path, date, project.WorkingTimesOf(date), work.WorkingTimesOf(date), top);
                    }
                    else
                    {
                        GanttOffDaysView.AppendGap(path, Axis, date, TimeSpan.Zero, TimeSpan.FromDays(1), top, RowHeight);
                    }
                }

                if (date == DateOnly.MaxValue)
                {
                    break;
                }
            }
        }

        if (path.Length == 0)
        {
            return;
        }

        builder.OpenElement(300, "path");
        builder.AddAttribute(301, "class", "mussel-gantt-row-off");
        builder.AddAttribute(302, "d", path.ToString());
        builder.CloseElement();
    }

    private static bool RowCalendarDiffers(WorkCalendar project, WorkCalendar work, DateOnly date, bool hours) =>
        project.IsWorking(date) && (hours ? !work.Covers(project, date) : !work.IsWorking(date));

    private WorkCalendar? RowCalendarAt(int row)
    {
        if ((row < 0) || (snapshot.SizeAt(row) > 1))
        {
            return null;
        }

        var work = snapshot.WorkAt(row);
        return ReferenceEquals(work, snapshot.Work) ? null : work;
    }

    private void AppendDifference(StringBuilder path, DateOnly date, ImmutableArray<GanttWorkingTime> project, ImmutableArray<GanttWorkingTime> own, double top)
    {
        foreach (var time in project)
        {
            var from = time.Start;
            foreach (var kept in own)
            {
                if ((kept.End <= from) || (kept.Start >= time.End))
                {
                    continue;
                }

                GanttOffDaysView.AppendGap(path, Axis, date, from, kept.Start, top, RowHeight);
                from = kept.End > from ? kept.End : from;
            }

            GanttOffDaysView.AppendGap(path, Axis, date, from, time.End, top, RowHeight);
        }
    }

    private BandItem[] BandItems(RowBlock block, double left, double right)
    {
        var key = new BandKey(block.Rows, StampFor(block, barRows, false), left, right, RowHeight);
        if (block.Bands.Has(key))
        {
            return block.Bands.Value!;
        }

        var items = new List<BandItem>();
        for (var i = 0; i < block.Count; i++)
        {
            var index = block.First + i;
            var row = layout[index];
            string? color;
            if (row is RowLayout.TotalRow or RowLayout.UnassignedRow or RowLayout.GroupRow)
            {
                color = null;
            }
            else if (row == RowLayout.ResourceRow)
            {
                color = ResourceColor(snapshot.Resources[layout.ResourceAt(index)].Id);
            }
            else if ((row >= 0) && (snapshot.SizeAt(row) > 1))
            {
                color = ColorValue(colors.At(row));
            }
            else
            {
                continue;
            }

            items.Add(new BandItem(left, right - left, TopIn(block, i), RowSpan(index), color));
        }

        return block.Bands.Set(key, BlockItems.Merge(block.Bands.Value, [.. items]));
    }

    private void AddGridLines(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last, double left, double right, double top, double bottom)
    {
        if (bottom <= top)
        {
            return;
        }

        if (GridLines is GanttGridLines.Lower or GanttGridLines.Both)
        {
            AddBoundaries(builder, 500, "mussel-gantt-grid-lower", lowerLines, TimeScale.Lower(band), first, last, top, bottom);
        }

        if (GridLines is GanttGridLines.Upper or GanttGridLines.Both)
        {
            AddBoundaries(builder, 510, "mussel-gantt-grid-upper", upperLines, TimeScale.Upper(band), first, last, top, bottom);
        }

        var key = (layout.Uniform ? EvenRows : layout, frame.FirstRow, frame.LastRow, left, right, RowHeight);
        if (!rowLines.Has(key))
        {
            var rows = new StringBuilder();
            for (var index = frame.FirstRow; index <= frame.LastRow; index++)
            {
                rows.Append('M').Append(Svg.Number(left)).Append(' ').Append(Svg.Number(RowTop(index) + RowSpan(index))).Append('H').Append(Svg.Number(right));
            }

            rowLines.Set(key, rows.ToString());
        }

        builder.OpenElement(520, "path");
        builder.AddAttribute(521, "class", "mussel-gantt-grid-rows");
        builder.AddAttribute(522, "d", rowLines.Value);
        builder.CloseElement();
    }

    private void AddMarkers(RenderTreeBuilder builder, DateOnly first, DateOnly last, double top, double bottom)
    {
        if ((Markers is not { Count: > 0 } markers) || (bottom <= top))
        {
            return;
        }

        builder.OpenElement(600, "g");
        builder.AddAttribute(601, "class", "mussel-gantt-markers");
        foreach (var marker in markers)
        {
            if (!Geometry.MarkerShown(marker, first, last))
            {
                continue;
            }

            if (marker.Finish is { } finish)
            {
                var (start, end) = Place.Span(marker.Start, finish);
                builder.OpenElement(602, "rect");
                builder.AddAttribute(603, "class", "mussel-gantt-period");
                builder.AddAttribute(604, "style", Geometry.MarkerStyle(marker));
                builder.AddAttribute(605, "x", Svg.Number(start));
                builder.AddAttribute(606, "y", Svg.Number(top));
                builder.AddAttribute(607, "width", Svg.Number(end - start));
                builder.AddAttribute(608, "height", Svg.Number(bottom - top));
                builder.CloseElement();
                builder.OpenElement(609, "path");
                builder.AddAttribute(610, "class", "mussel-gantt-period-edge");
                builder.AddAttribute(611, "d", $"M{Svg.Number(start)} {Svg.Number(top)}V{Svg.Number(bottom)}M{Svg.Number(end)} {Svg.Number(top)}V{Svg.Number(bottom)}");
                builder.CloseElement();
            }
            else
            {
                var x = Svg.Number(Place.Point(marker.Start));
                builder.OpenElement(612, "line");
                builder.AddAttribute(613, "class", "mussel-gantt-marker-line");
                builder.AddAttribute(614, "style", Geometry.MarkerStyle(marker));
                builder.AddAttribute(615, "x1", x);
                builder.AddAttribute(616, "x2", x);
                builder.AddAttribute(617, "y1", Svg.Number(top));
                builder.AddAttribute(618, "y2", Svg.Number(bottom));
                builder.CloseElement();
            }
        }

        builder.CloseElement();
    }

    private void AddBoundaries(RenderTreeBuilder builder, int sequence, string classes, Kept<BoundaryKey, string> kept, TimeUnit unit, DateOnly first, DateOnly last, double top, double bottom)
    {
        var key = new BoundaryKey(unit, ScaleRules, first, last, Axis.Origin, Axis.DayWidth, Axis.Shown, top, bottom);
        if (!kept.Has(key))
        {
            var path = new StringBuilder();
            foreach (var (start, _) in TimeScale.TimeCells(unit, first, last, ScaleRules, Axis.Shown))
            {
                if (Dates.Day(start) >= first)
                {
                    path.Append('M').Append(Svg.Number(Axis.X(start))).Append(' ').Append(Svg.Number(top)).Append('V').Append(Svg.Number(bottom));
                }
            }

            kept.Set(key, path.ToString());
        }

        builder.OpenElement(sequence, "path");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "d", kept.Value);
        builder.CloseElement();
    }

    private void AddLinks(RenderTreeBuilder builder, int sequence, ChartFrame frame, double left, double right)
    {
        builder.OpenRegion(sequence);
        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", "mussel-gantt-links");
        if (ShowDependencies && (frame.Blocks.Items.Count > 0))
        {
            var above = frame.Blocks.Above;
            var crossing = above.Routes.Set(new LineKey(above.Lines, lineStamp, layout.Options, null), LinesOf(above, [.. layout.LinksCrossing(frame.FirstRow)]));
            builder.OpenComponent<GanttLinkBlock>(7);
            builder.AddComponentParameter(8, nameof(GanttLinkBlock.Items), LinkItems(above, crossing, frame, left, right));
            builder.CloseComponent();
            foreach (var block in frame.Blocks.Items)
            {
                AddBlock<GanttLinkBlock>(builder, block, LinkItems(block, LinesOf(block), frame, left, right));
            }

            if (DependencyClass is not null)
            {
                AddNamedMarkers(builder, frame);
            }
        }

        builder.CloseElement();
        builder.CloseRegion();
    }

    private static void AddNamedMarkers(RenderTreeBuilder builder, ChartFrame frame)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var block in (ReadOnlySpan<RowBlock>)[frame.Blocks.Above, .. frame.Blocks.Items])
        {
            foreach (var item in block.Links.Value!)
            {
                if (item.Data.Names is { } name)
                {
                    names.Add(name);
                }
            }
        }

        builder.OpenElement(9, "defs");
        foreach (var name in names)
        {
            var (_, id, classes) = frame.Arrows.NamedOf(name);
            AddMarker(builder, id, classes);
        }

        builder.CloseElement();
    }

    private void AddLinkLabels(RenderTreeBuilder builder, ChartFrame frame)
    {
        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", "mussel-gantt-link-labels");
        builder.OpenComponent<GanttLinkLabelBlock>(7);
        builder.AddComponentParameter(8, nameof(GanttLinkLabelBlock.Items), LabelItems(frame.Blocks.Above));
        builder.CloseComponent();
        foreach (var block in frame.Blocks.Items)
        {
            AddBlock<GanttLinkLabelBlock>(builder, block, LabelItems(block));
        }

        builder.CloseElement();
    }

    private static LinkLabelItem[] LabelItems(RowBlock block)
    {
        var links = block.Links.Value!;
        var key = new LabelKey(links);
        if (block.LinkLabels.Has(key))
        {
            return block.LinkLabels.Value!;
        }

        var items = new List<LinkLabelItem>();
        foreach (var item in links)
        {
            if (item.Data.Label is { } label)
            {
                items.Add(new LinkLabelItem(item.Dependency.Key, label, item.Look is LinkLook.Dimmed or LinkLook.BadDimmed or LinkLook.CriticalDimmed));
            }
        }

        return block.LinkLabels.Set(key, BlockItems.Merge(block.LinkLabels.Value, [.. items]));
    }

    private LineItem[] LinesOf(RowBlock block)
    {
        var key = new LineKey(block.Lines, lineStamp, layout.Options, showCriticalPath || (DependencyClass is not null) ? colors : null);
        return block.Routes.Has(key)
            ? block.Routes.Value!
            : block.Routes.Set(key, LinesOf(block, layout.LinksStartingIn(block.First, block.Last)));
    }

    private LineItem[] LinesOf(RowBlock block, ReadOnlySpan<GanttLink> links)
    {
        var kept = ReferenceEquals(block.RouteStamp, lineStamp) ? block.Routes.Value ?? [] : [];
        block.RouteStamp = lineStamp;
        var top = RowTop(block.First);
        var items = new LineItem[links.Length];
        var next = 0;
        for (var i = 0; i < items.Length; i++)
        {
            var link = links[i];
            var from = snapshot.RowOf(link.From);
            var to = snapshot.RowOf(link.To);
            var inputs = new LineInputs(snapshot.NodeAt(from), snapshot.NodeAt(to), RowTop(layout.AnchorOf(from)) - top, RowTop(layout.AnchorOf(to)) - top, showCriticalPath && Critical.IsCritical(link));
            var names = NamesOf(link.Dependency);
            var at = next;
            while ((at < kept.Length) && !ReferenceEquals(kept[at].Link, link))
            {
                at++;
            }

            if (at < kept.Length)
            {
                next = at + 1;
                if (kept[at].Inputs.Equals(inputs) && (kept[at].Data.Names == names))
                {
                    items[i] = kept[at];
                    continue;
                }
            }

            items[i] = new LineItem(link, inputs, CreateLink(link, from, to, inputs, names));
        }

        return BlockItems.Merge(block.Routes.Value, items);
    }

    private string? NamesOf(GanttDependency dependency)
    {
        if (DependencyClass is not { } classOf)
        {
            return null;
        }

        if (!dependencyClasses.TryGetValue(dependency.Key, out var names))
        {
            names = TaskClasses.Names(classOf(dependency));
            dependencyClasses[dependency.Key] = names;
        }

        return names;
    }

    private static LinkItem[] LinkItems(RowBlock block, LineItem[] lines, ChartFrame frame, double left, double right)
    {
        var key = new LinkKey(lines, left, right, frame.Arrows, frame.Path);
        if (block.Links.Has(key))
        {
            return block.Links.Value!;
        }

        var items = new List<LinkItem>(lines.Length);
        foreach (var (link, _, data) in lines)
        {
            if ((data.High + Geometry.LineOut < left) || (data.Low - Geometry.LineOut > right))
            {
                continue;
            }

            var look = frame.Path?.LookOf(link.Dependency.Key, data.Bad, data.Critical) ?? TaskPathView.PlainLook(data.Bad, data.Critical);
            items.Add(new LinkItem(link.Dependency, data, look, frame.Arrows.UrlOf(look, data.Names)));
        }

        return block.Links.Set(key, BlockItems.Merge(block.Links.Value, [.. items]));
    }

    private string? LinkEnds()
    {
        if (Selection.ActiveTaskId is not { } id)
        {
            return null;
        }

        var key = (layout, Axis, Hourly, RowHeight, SingleDayBars, barHeight, uiCulture, id);
        if ((linkEnds is not { } kept) || (kept.Key != key))
        {
            kept = (key, CreateLinkEnds(id));
            linkEnds = kept;
        }

        return kept.Text;
    }

    private string? CreateLinkEnds(string id)
    {
        if ((snapshot.RowOf(id) is not (>= 0 and var row)) || (layout.AnchorOf(row) is not (>= 0 and var index)))
        {
            return null;
        }

        var others = new List<ScriptLinkEnd>();
        var seen = new HashSet<int> { index };
        var end = row + snapshot.SizeAt(row);
        for (var member = row; member < end; member++)
        {
            if (layout.AnchorOf(member) != index)
            {
                continue;
            }

            foreach (var link in snapshot.IncomingAt(member))
            {
                AddEnd(link, link.From);
            }

            foreach (var link in snapshot.OutgoingAt(member))
            {
                AddEnd(link, link.To);
            }
        }

        return others.Count == 0 ? null : ScriptJson.ToText(new ScriptLinkEnds(EndAt(index, null), others));

        void AddEnd(GanttLink link, int slot)
        {
            var other = layout.AnchorOf(snapshot.RowOf(slot));
            if ((other >= 0) && seen.Add(other))
            {
                others.Add(EndAt(other, PathOf(link)));
            }
        }
    }

    private string PathOf(GanttLink link)
    {
        var from = snapshot.RowOf(link.From);
        var to = snapshot.RowOf(link.To);
        return RouteOf(link, from, to, RowTop(layout.AnchorOf(from)), RowTop(layout.AnchorOf(to)));
    }

    private ScriptLinkEnd EndAt(int index, string? path)
    {
        var row = layout[index];
        var (left, name) = row == RowLayout.GroupRow
            ? (HeadingBar(index).Left, HeadingText(layout.GroupAt(index)!))
            : (EndX(snapshot, row, false), snapshot.Tasks[row].Name);
        return new ScriptLinkEnd(index, Math.Round(left, 2), name, path);
    }

    private LinkData CreateLink(GanttLink link, int from, int to, LineInputs inputs, string? names)
    {
        var (exitRight, enterLeft) = SidesOf(link.Dependency.Type);
        var x1 = EndX(snapshot, from, exitRight);
        var x2 = EndX(snapshot, to, !enterLeft);
        return new LinkData(Math.Min(x1, x2), Math.Max(x1, x2), RouteOf(link, from, to, inputs.FromTop, inputs.ToTop), snapshot.IsViolated(link), inputs.Critical, names, LabelOf(link.Dependency, x1, x2, inputs));
    }

    private LinkLabel? LabelOf(GanttDependency dependency, double x1, double x2, LineInputs inputs)
    {
        if (!ShowDependencyLabels || (TextFormats.Relation(dependency, language) is not { Length: > 0 } text))
        {
            return null;
        }

        var half = RowHeight / 2.0;
        var (exitRight, enterLeft) = SidesOf(dependency.Type);
        var (x, y) = Geometry.LabelAt(x1, inputs.FromTop + half, exitRight, x2, inputs.ToTop + half, enterLeft, RowHeight);
        var size = textSize * Geometry.LabelRatio;
        return new LinkLabel(text, x, y, TimeScale.TextWidth(text, size) + (2 * Geometry.LabelPadding), size + (2 * Geometry.LabelPadding));
    }

    private string RouteOf(GanttLink link, int from, int to, int fromTop, int toTop)
    {
        var half = RowHeight / 2.0;
        var (exitRight, enterLeft) = SidesOf(link.Dependency.Type);
        return Geometry.Route(EndX(snapshot, from, exitRight), fromTop + half, exitRight, EndX(snapshot, to, !enterLeft), toTop + half, enterLeft, RowHeight);
    }

    private static (bool ExitRight, bool EnterLeft) SidesOf(GanttDependencyType type) =>
        (type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish, type is GanttDependencyType.FinishToStart or GanttDependencyType.StartToStart);

    private double EndX(GanttSnapshot source, int row, bool right)
    {
        var task = source.Tasks[row];
        if (IsMark(source, task, row))
        {
            var center = Place.Point(task);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            return right ? center + half : center - half;
        }

        var (left, finish) = Place.Span(task.Start, task.Finish);
        return right ? finish : left;
    }

    private static (double Left, double Right) Reach(BarRowData data)
    {
        var left = Math.Min(data.Left, (data.DeadlineX - Geometry.DeadlineHalf) ?? data.Left);
        var right = Math.Max(Math.Max(data.Right, data.SlackEnd ?? data.Right), (data.DeadlineX + Geometry.DeadlineHalf) ?? data.Right);
        if (data.ConstraintX is { } constraint)
        {
            left = Math.Min(left, constraint - Geometry.ConstraintTick);
            right = Math.Max(right, constraint + Geometry.ConstraintTick);
        }

        return (left, right);
    }

    private bool IsMark(GanttSnapshot source, GanttTask task, int row) =>
        (source.SizeAt(row) == 1) && ((task.Kind == GanttTaskKind.Milestone) || (!SingleDayBars && Place.SameSlot(task.Start, task.Finish)));

    private BarRowData?[] BarsOf(RowBlock block)
    {
        var stamp = StampFor(block, barRows, AsksEveryVersion || (TooltipText is not null) || showTaskPath);
        var key = new BarKey(block.Rows, stamp, block.ShowsNumbers ? snapshot.Index.Rows : null, layout.Groups);
        if (block.Bars.Has(key))
        {
            return block.Bars.Value!;
        }

        var bars = new BarRowData?[block.Count];
        var numbered = false;
        for (var i = 0; i < bars.Length; i++)
        {
            bars[i] = RowBar(block.First + i);
            numbered |= bars[i] is { Violated: true };
        }

        block.ShowsNumbers = numbered;
        return block.Bars.Set(key with { Table = numbered ? snapshot.Index.Rows : null }, BlockItems.Merge(block.Bars.Value, bars));
    }

    private BarRowItem[] ShapeItems(RowBlock block, BarArea area)
    {
        var bars = BarsOf(block);
        var overlays = RollupsOf(block);
        var key = new ShapeKey(block.Rows, StampFor(block, barRows, false), bars, area, overlays);
        if (block.Shapes.Has(key))
        {
            return block.Shapes.Value!;
        }

        var items = new List<BarRowItem>(bars.Length);
        for (var i = 0; i < bars.Length; i++)
        {
            var index = block.First + i;
            var top = TopIn(block, i);
            if (bars[i] is { } bar)
            {
                AddBar(overlays?[i] is { } rollup ? bar with { Rollup = rollup.ShapesIn(area.Left, area.Right, RowHeight, barHeight) } : bar, i, top, 0, layout[index], KeyOf(index));
                continue;
            }

            foreach (var (row, lane) in layout.LanesAt(index))
            {
                var stacked = BarRow(row);
                AddBar(stacked, i, top + (lane * RowHeight), lane, row, (ResourceIdAt(index), stacked.Id));
            }
        }

        return block.Shapes.Set(key, BlockItems.Merge(block.Shapes.Value, [.. items]));

        void AddBar(BarRowData data, int offset, int top, int lane, int row, object id)
        {
            var (from, to) = Reach(data);
            if ((to >= area.Left) && (from <= area.Right))
            {
                var dimmed = (area.Path is { } path) && (data.Id.Length > 0) && !path.Keeps(data.Id);
                items.Add(new BarRowItem(data, offset, top, lane, row < 0 ? -1 : snapshot.Index.Rows.SlotAt(row), layout.ResourceAt(block.First + offset), dimmed, RowHeight, area.Hatch, id));
            }
        }
    }

    private void AddOrigins(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        var items = new List<BarRowItem>();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            if (layout[index] is >= 0 and var row)
            {
                AddOrigin(BarRow(row).Origin, index, RowTop(index), KeyOf(index));
                continue;
            }

            foreach (var (stacked, lane) in layout.LanesAt(index))
            {
                var data = BarRow(stacked);
                AddOrigin(data.Origin, index, RowTop(index) + (lane * RowHeight), (ResourceIdAt(index), data.Id));
            }
        }

        origins = BlockItems.Merge(origins, [.. items]);
        builder.OpenElement(0, "g");
        builder.AddAttribute(1, "class", "mussel-gantt-origins");
        builder.OpenComponent<GanttBarBlock>(2);
        builder.AddComponentParameter(3, nameof(GanttBarBlock.Items), origins);
        builder.CloseComponent();
        builder.CloseElement();

        void AddOrigin(BarRowData? origin, int index, int top, object id)
        {
            if ((origin is not null) && (origin.Right >= left) && (origin.Left <= right))
            {
                items.Add(new BarRowItem(origin, index, top, 0, -1, -1, false, RowHeight, frame.Hatch, id));
            }
        }
    }

    private BaselineItem[] BaselineItems(RowBlock block, BarArea area)
    {
        var bars = BarsOf(block);
        var key = new ShapeKey(block.Rows, StampFor(block, barRows, false), bars, area);
        if (block.Baselines.Has(key))
        {
            return block.Baselines.Value!;
        }

        var items = new List<BaselineItem>();
        for (var i = 0; i < bars.Length; i++)
        {
            var index = block.First + i;
            var top = TopIn(block, i);
            if (layout[index] >= 0)
            {
                AddBaseline(items, area, bars[i]!, KeyOf(index), top);
                continue;
            }

            foreach (var (stacked, lane) in layout.LanesAt(index))
            {
                AddBaseline(items, area, BarRow(stacked), (ResourceIdAt(index), snapshot.Tasks[stacked].Id), top + (lane * RowHeight));
            }
        }

        return block.Baselines.Set(key, BlockItems.Merge(block.Baselines.Value, [.. items]));
    }

    private static void AddBaseline(List<BaselineItem> items, BarArea area, BarRowData data, object key, int top)
    {
        if (data.Baselines?.In(area.Left, area.Right) is not { } shapes)
        {
            return;
        }

        var dimmed = (area.Path is not null) && !area.Path.Keeps(data.Id);
        items.Add(new BaselineItem(data.Id, shapes, data.Shape != BarShape.Bar, dimmed, data.Classes, key, top));
    }

    private BarRowData? RowBar(int index) => layout[index] switch
    {
        >= 0 and var row => BarRow(row),
        RowLayout.TotalRow => TotalBar(),
        RowLayout.GroupRow => HeadingBar(index),
        _ => null
    };

    private BarRowData? TotalBar()
    {
        if ((snapshot.Start is not { } start) || (snapshot.Finish is not { } finish))
        {
            return null;
        }

        if (totalBar is not null)
        {
            return totalBar;
        }

        var shape = TotalShape(snapshot, start, finish);
        var name = Gantt.EffectiveOptions.TotalRowName(uiCulture);
        var raw = progressAsOf is { } asOf ? snapshot.GetScheduleStatus(asOf) : null;
        var status = ScheduleOf(raw);
        var data = shape with
        {
            Label = BarLabel(shape.Progress, string.Empty, name),
            LabelX = shape.Right + LabelGap,
            Tooltip = LateLine(status) is { } late ? name + "\n" + late : name,
            StartDay = Place.StartValue(start),
            FinishDay = Place.FinishValue(start, finish),
            Classes = TaskClasses.Join(null, shape.Progress, raw?.State, false)
        };
        data = Scheduled(data, status);
        totalBar = (previousTotalBar is { } previous) && previous.Equals(data) ? previous : data;
        previousTotalBar = totalBar;
        return totalBar;
    }

    private BarRowData TotalShape(GanttSnapshot source, DateTime start, DateTime finish)
    {
        var place = Place;
        var (left, right) = place.Span(start, finish);
        var progress = source.Progress;
        return new BarRowData(string.Empty, BarShape.Bar, left, right, Geometry.DoneRight(source.Work, start, progress, source.Work.Days(start, finish), left, right, place))
        {
            Group = true,
            Progress = progress
        };
    }

    private BarRowData BarRow(int row)
    {
        var task = snapshot.Tasks[row];
        if (barRows.TryGet(task.Id, out var data))
        {
            return data;
        }

        var violations = snapshot.SizeAt(row) > 1 ? [] : snapshot.GetTaskViolations(task.Id);
        var tooltip = TooltipText?.Invoke(task);
        var inputs = InputsOf(task, row) with { Rows = violations.IsEmpty ? null : snapshot.Index.Rows, Tooltip = tooltip, Reasons = showTaskPath && (tooltip is null) ? ReasonsLine(task) : null };
        return barRows.TryKeep(task.Id, inputs, out data) ? data : barRows.Add(task.Id, inputs, CreateBarRow(task, row, inputs, violations));
    }

    private BarRowData CreateBarRow(GanttTask task, int row, TaskInputs inputs, ImmutableArray<GanttViolation> violations)
    {
        var group = snapshot.SizeAt(row) > 1;
        var duration = snapshot.DurationAt(row);
        var status = ScheduleOf(progressAsOf is { } asOf ? snapshot.ScheduleAt(row, asOf) : null);
        var resources = TextFormats.Resources(snapshot, task, language);
        var label = BarLabel(task.Progress, resources, task.Name);
        var place = Place;
        BarRowData data;
        if (IsMark(snapshot, task, row))
        {
            var center = place.Point(task);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            var shape = task.Kind == GanttTaskKind.Milestone ? BarShape.Diamond : BarShape.Dot;
            data = new BarRowData(task.Id, shape, center - half, center + half, center - half)
            {
                Filled = task.Progress >= 100,
                LabelX = center + half + LabelGap,
                Times = (place.Hourly || (shape == BarShape.Diamond)) ? null : DayTimes(snapshot.WorkAt(row), task)
            };
        }
        else
        {
            var (x1, x2) = place.Span(task.Start, task.Finish);
            data = new BarRowData(task.Id, BarShape.Bar, x1, x2, Geometry.DoneRight(snapshot.WorkAt(row), task, duration, x1, x2, place))
            {
                LabelX = x2 + LabelGap,
                Times = place.Hourly ? null : DayTimes(snapshot.WorkAt(row), task)
            };
        }

        var slack = showCriticalPath ? inputs.Critical.Slack : null;
        if (showBaseline && (baselines.Length > 0))
        {
            data = data with { Baselines = BaseShapesOf(task.Id) };
        }

        if (task.Deadline is { } deadline)
        {
            data = data with { DeadlineX = place.End(deadline), DeadlineMissed = snapshot.WorkAt(row).Compare(task.Finish, deadline) > 0 };
        }

        if (!group && (task.Constraint is { } constraint))
        {
            data = data with
            {
                ConstraintX = ConstraintRules.EndOf(constraint.Type) == GanttTaskEnd.Start ? place.Start(constraint.Date, task.Kind == GanttTaskKind.Milestone) : place.End(constraint.Date),
                ConstraintSide = constraint.Type switch
                {
                    GanttConstraintType.StartNoEarlierThan or GanttConstraintType.FinishNoEarlierThan => ConstraintSide.Lower,
                    GanttConstraintType.StartNoLaterThan or GanttConstraintType.FinishNoLaterThan => ConstraintSide.Upper,
                    _ => ConstraintSide.Fixed
                },
                ConstraintBad = violations.Any(static x => x.Constraint is not null)
            };
        }

        data = data with
        {
            Group = group,
            Manual = task.Mode == GanttTaskMode.Manual,
            Violated = !violations.IsEmpty,
            Progress = task.Progress,
            Color = ColorValue(inputs.Color),
            Label = label,
            Tooltip = inputs.Tooltip ?? Tooltip(task, row, duration, resources, violations, status, slack, inputs.Reasons),
            StartDay = place.StartValue(task),
            FinishDay = place.FinishValue(task),
            Calendar = group ? null : CalendarKey(snapshot.WorkAt(row)),
            Permissions = inputs.Permissions,
            Critical = inputs.Critical.IsCritical,
            SlackEnd = !group && (slack > 0) && (Critical.LateFinishOf(snapshot.Index.Rows.SlotAt(row)) is { } late) ? place.End(late) : null,
            Classes = ClassesOf(task, row)
        };
        return Tentative(task, Scheduled(data, status));
    }

    private BaseShapes? BaseShapesOf(string id)
    {
        var (first, second, third) = (At(0), At(1), At(2));
        return (first ?? second ?? third) is null ? null : new BaseShapes(first, second, third);

        BaseShape? At(int index)
        {
            if ((index >= baselines.Length) || (baselines[index].Snapshot.Find(id) is not { } baseline))
            {
                return null;
            }

            if (baseline.Kind == GanttTaskKind.Milestone)
            {
                var center = Place.Point(baseline.Start, true);
                return new BaseShape(center - BaseMarkHalf, center + BaseMarkHalf, true);
            }

            var (left, right) = Place.Span(baseline.Start, baseline.Finish);
            return new BaseShape(left, right, false);
        }
    }

    private BarRowData ShapeOf(GanttSnapshot source, GanttTask task, int row)
    {
        var place = Place;
        BarRowData shape;
        if (IsMark(source, task, row))
        {
            var center = place.Point(task);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            shape = new BarRowData(string.Empty, task.Kind == GanttTaskKind.Milestone ? BarShape.Diamond : BarShape.Dot, center - half, center + half, center - half)
            {
                Filled = task.Progress >= 100
            };
        }
        else
        {
            var (left, right) = place.Span(task.Start, task.Finish);
            shape = new BarRowData(string.Empty, BarShape.Bar, left, right, Geometry.DoneRight(source.WorkAt(row), task, source.DurationAt(row), left, right, place));
        }

        return shape with
        {
            Group = source.SizeAt(row) > 1,
            Manual = task.Mode == GanttTaskMode.Manual,
            Progress = task.Progress
        };
    }

    private static string? DayTimes(WorkCalendar work, GanttTask task)
    {
        var first = Dates.StartDay(task).ToDateTime(TimeOnly.MinValue);
        var last = Dates.DayAfter(Dates.FinishDay(task));
        return (Math.Abs(work.Days(task.Start) - work.Days(first)) < 1e-9) && (Math.Abs(work.Days(task.Finish) - work.Days(last)) < 1e-9)
            ? null
            : String.Create(CultureInfo.InvariantCulture, $"{TimePlace.Minutes(task.Start)} {TimePlace.Minutes(task.Finish)}");
    }

    private GanttScheduleStatus? ScheduleOf(GanttScheduleStatus? status) => ShowLateTasks || ShowProgressLine ? status : null;

    private string? LateLine(GanttScheduleStatus? status) =>
        ShowLateTasks && (status is { State: GanttScheduleState.Late }) ? Gantt.EffectiveOptions.LateText(status, language, uiCulture) : null;

    private BarRowData Scheduled(BarRowData data, GanttScheduleStatus? status)
    {
        if ((status is null) || (progressAsOf is not { } asOf))
        {
            return data;
        }

        var point = data.Shape switch
        {
            BarShape.Bar => data.Done,
            BarShape.Dot => data.Left + ((data.Right - data.Left) * data.Progress / 100.0),
            _ => (data.Left + data.Right) / 2
        };
        double? end = ShowLateTasks && (status.State == GanttScheduleState.Late) ? Math.Clamp(Place.End(asOf), point, data.Right) : null;
        return data with
        {
            Schedule = ShowProgressLine ? status.State : GanttScheduleState.OnSchedule,
            Point = point,
            LateEnd = end
        };
    }

    private string BarLabel(int progress, string resources, string name)
    {
        var builder = new StringBuilder();
        if ((BarLabels & GanttBarLabels.Progress) != 0)
        {
            builder.Append(progress >= 100 ? "✓" : progress.ToString(CultureInfo.InvariantCulture) + "%");
        }

        if (((BarLabels & GanttBarLabels.Resources) != 0) && (resources.Length > 0))
        {
            Separate(builder).Append(resources);
        }

        if (((BarLabels & GanttBarLabels.Name) != 0) && (name.Length > 0))
        {
            Separate(builder).Append(name);
        }

        return builder.ToString();

        static StringBuilder Separate(StringBuilder text) => text.Length > 0 ? text.Append(' ') : text;
    }

    private string Tooltip(GanttTask task, int row, double duration, string resources, ImmutableArray<GanttViolation> violations, GanttScheduleStatus? status, double? slack, string? reasons)
    {
        var builder = new StringBuilder(task.Name);
        builder.Append('\n').Append(DateTimeText(task.Start, task.Kind == GanttTaskKind.Milestone)).Append(" – ").Append(DateTimeText(task.Finish, true));
        builder.Append('\n').Append(durationLabel).Append(": ").Append(DurationText(duration, snapshot.WorkAt(row).WorkingTime(task.Start, task.Finish)));
        builder.Append('\n').Append(progressLabel).Append(": ").Append(task.Progress.ToString(CultureInfo.InvariantCulture)).Append('%');
        if (resources.Length > 0)
        {
            builder.Append('\n').Append(resourcesLabel).Append(": ").Append(resources);
        }

        if ((task.CalendarId is { } calendarId) && !String.Equals(calendarId, snapshot.Calendar.Id, StringComparison.Ordinal) && (CalendarText(snapshot, task) is { Length: > 0 } calendar))
        {
            builder.Append('\n').Append(calendarLabel).Append(": ").Append(calendar);
        }

        foreach (var violation in violations)
        {
            builder.Append('\n').Append(ViolationText(violation));
        }

        if (reasons is not null)
        {
            builder.Append('\n').Append(reasons);
        }

        if (LateLine(status) is { } late)
        {
            builder.Append('\n').Append(late);
        }

        if (slack is { } days)
        {
            builder.Append('\n').Append(slackLabel).Append(": ").Append(DurationText(days));
        }

        foreach (var baseline in showBaseline ? baselines : [])
        {
            if (baseline.Snapshot.Find(task.Id) is { } planned)
            {
                var start = DateTimeText(planned.Start, planned.Kind == GanttTaskKind.Milestone);
                var finish = DateTimeText(planned.Finish, true);
                var variance = TextFormats.Variance(snapshot.WorkAt(row).Days(planned.Finish, task.Finish), language);
                builder.Append('\n').Append(baseline.Name.Length > 0 ? TextFormats.Fill(namedBaselineFormat, baseline.Name, start, finish, variance) : TextFormats.Fill(baselineFormat, start, finish, variance));
            }
        }

        if (task.Deadline is { } deadline)
        {
            builder.Append('\n').Append(deadlineLabel).Append(": ").Append(MissedText(task) ?? DateTimeText(deadline, true));
        }

        if ((task.Constraint is { } constraint) && !snapshot.HasChildren(task.Id))
        {
            builder.Append('\n').Append(Gantt.EffectiveOptions.ConstraintTypeName(constraint.Type, uiCulture)).Append(": ").Append(DateTimeText(constraint.Date, ConstraintRules.AtFinish(constraint.Type, task.Kind == GanttTaskKind.Milestone)));
        }

        return builder.ToString();
    }

    private string? ReasonsLine(GanttTask task)
    {
        var options = Gantt.EffectiveOptions;
        var dependencies = new List<GanttDependency>();
        var items = new List<string>();
        var reasons = snapshot.GetScheduleReasons(task.Id);
        foreach (var reason in reasons.Take(ReasonLimit))
        {
            switch (reason)
            {
                case { Kind: GanttScheduleReasonKind.Successor, Dependency: { } following }:
                    items.Add(TextFormats.Fill(options.Text(uiCulture, static x => x.SuccessorReasonFormat), TextFormats.Successor(snapshot, following, TaskNumbers, language)));
                    break;
                case { Dependency: { } dependency }:
                    dependencies.Add(dependency);
                    break;
                case { Constraint: { } constraint }:
                    items.Add(options.ConstraintTypeName(constraint.Type, uiCulture));
                    break;
                case { ChildId: { } childId }:
                    items.Add(TextFormats.Fill(options.Text(uiCulture, static x => x.ChildReasonFormat), TextFormats.Number(snapshot, childId, TaskNumbers), options.ColumnName(reason.End == GanttTaskEnd.Start ? GanttColumnKind.Start : GanttColumnKind.Finish, uiCulture)));
                    break;
                case { Kind: GanttScheduleReasonKind.Manual }:
                    items.Add(options.ModeName(task.Mode, uiCulture));
                    break;
                case { Kind: GanttScheduleReasonKind.Started }:
                    items.Add(options.Text(uiCulture, static x => x.StartedReasonText));
                    break;
                default:
                    return null;
            }
        }

        if (dependencies.Count > 0)
        {
            items.Insert(0, TextFormats.Predecessors(snapshot, dependencies, TaskNumbers, language));
        }

        if (reasons.Length > ReasonLimit)
        {
            items.Add("…");
        }

        return TextFormats.Fill(options.Text(uiCulture, static x => x.ScheduleReasonsFormat), String.Join(language.ListSeparator, items));
    }

    private readonly record struct ChartFrame(int FirstDay, int LastDay, RowBlocks Blocks, double Height, LinkMarkers Arrows, string Hatch, TaskPathView? Path)
    {
        public int FirstRow => Blocks.Items[0].First;

        public int LastRow => Blocks.Items[^1].Last;
    }
}
