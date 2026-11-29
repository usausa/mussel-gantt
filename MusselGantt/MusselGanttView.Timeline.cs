namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const double LabelGap = 6;

    private BarRowData? totalBar;

    private BarRowData? previousTotalBar;

    private RenderFragment TimelineHead => builder =>
    {
        builder.OpenComponent<GanttScaleView>(0);
        builder.AddComponentParameter(1, nameof(GanttScaleView.Axis), Axis);
        builder.AddComponentParameter(2, nameof(GanttScaleView.FirstDay), FirstDay);
        builder.AddComponentParameter(3, nameof(GanttScaleView.LastDay), LastDay);
        builder.AddComponentParameter(4, nameof(GanttScaleView.Language), language);
        builder.AddComponentParameter(5, nameof(GanttScaleView.Calendar), snapshot.Calendar);
        builder.AddComponentParameter(6, nameof(GanttScaleView.StatusDate), snapshot.StatusDate);
        builder.AddComponentParameter(7, nameof(GanttScaleView.WeekStart), FirstDayOfWeek);
        builder.AddComponentParameter(8, nameof(GanttScaleView.RowHeight), RowHeight);
        builder.CloseComponent();
    };

    private RenderFragment TimelineBody => builder =>
    {
        builder.OpenElement(0, "svg");
        builder.AddAttribute(1, "class", "mussel-gantt-chart");
        builder.AddAttribute(2, "width", Svg.Number(Axis.Width));
        builder.AddAttribute(3, "height", Svg.Number(BodyHeight));
        AddDefs(builder, ArrowId, BadArrowId);
        AddChart(builder, new ChartFrame(FirstDay, LastDay, RenderFirst, layout.Count == 0 ? -1 : RenderLast, BodyHeight, ArrowUrl, BadArrowUrl));
        builder.CloseElement();
    };

    private LinkData?[] links = [];

    private object? linksKey;

    private string ArrowId => $"mussel-gantt-arrow-{viewId}";

    private string BadArrowId => $"mussel-gantt-arrow-bad-{viewId}";

    private string ArrowUrl => field ??= $"url(#{ArrowId})";

    private string BadArrowUrl => field ??= $"url(#{BadArrowId})";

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

    private static void AddDefs(RenderTreeBuilder builder, string arrowId, string badArrowId)
    {
        builder.OpenElement(200, "defs");
        AddMarker(builder, arrowId, "mussel-gantt-arrow");
        AddMarker(builder, badArrowId, "mussel-gantt-arrow mussel-gantt-arrow-bad");
        builder.CloseElement();
    }

    private void AddChart(RenderTreeBuilder builder, ChartFrame frame)
    {
        var first = Axis.DateAt(frame.FirstDay);
        var last = Axis.DateAt(frame.LastDay);
        var left = Axis.X(first);
        var right = Axis.XEnd(last);
        var rows = frame.LastRow >= frame.FirstRow;
        var top = frame.FirstRow * RowHeight;
        var bottom = rows ? (frame.LastRow + 1) * RowHeight : 0;
        builder.OpenComponent<GanttOffDaysView>(4);
        builder.AddComponentParameter(5, nameof(GanttOffDaysView.Axis), Axis);
        builder.AddComponentParameter(6, nameof(GanttOffDaysView.FirstDay), frame.FirstDay);
        builder.AddComponentParameter(7, nameof(GanttOffDaysView.LastDay), frame.LastDay);
        builder.AddComponentParameter(8, nameof(GanttOffDaysView.Calendar), snapshot.Calendar);
        builder.AddComponentParameter(9, nameof(GanttOffDaysView.Height), frame.Height);
        builder.CloseComponent();
        AddBands(builder, frame, left, right);
        AddGridLines(builder, frame, first, last, left, right, top, bottom);
        builder.OpenElement(10, "g");
        builder.AddAttribute(11, "class", "mussel-gantt-links");
        if (ShowDependencies && rows)
        {
            AddLinks(builder, frame, left, right);
        }

        builder.CloseElement();
        builder.OpenElement(12, "g");
        builder.AddAttribute(13, "class", "mussel-gantt-bars");
        if (rows)
        {
            AddBars(builder, frame, left, right);
        }

        builder.CloseElement();
        if (ShowToday && (today >= first) && (today <= last))
        {
            AddVerticalLine(builder, 20, "mussel-gantt-today", Axis.X(today) + (Axis.DayWidth / 2), top, bottom);
        }

        if ((snapshot.StatusDate is { } status) && (status >= first) && (status <= last))
        {
            AddVerticalLine(builder, 30, "mussel-gantt-status", Axis.XEnd(status), top, bottom);
        }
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

    private void AddBands(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            var row = layout[index];
            string? color;
            if (row == RowLayout.TotalRow)
            {
                color = null;
            }
            else if ((row >= 0) && (snapshot.SizeAt(row) > 1))
            {
                color = colors.TryGetValue(snapshot.Tasks[row].Id, out var resolved) ? ColorValue(resolved) : null;
            }
            else
            {
                continue;
            }

            builder.OpenElement(400, "rect");
            builder.AddAttribute(401, "class", "mussel-gantt-band");
            builder.AddAttribute(402, "x", Svg.Number(left));
            builder.AddAttribute(403, "y", Svg.Number(index * RowHeight));
            builder.AddAttribute(404, "width", Svg.Number(right - left));
            builder.AddAttribute(405, "height", RowHeight);
            if (color is not null)
            {
                builder.AddAttribute(406, "style", $"--mussel-gantt-c:{color}");
            }

            builder.CloseElement();
        }
    }

    private void AddGridLines(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last, double left, double right, double top, double bottom)
    {
        if (bottom <= top)
        {
            return;
        }

        if (GridLines is GanttGridLines.Lower or GanttGridLines.Both)
        {
            AddBoundaries(builder, 500, "mussel-gantt-grid-lower", TimeScale.Lower(band), first, last, top, bottom);
        }

        if (GridLines is GanttGridLines.Upper or GanttGridLines.Both)
        {
            AddBoundaries(builder, 510, "mussel-gantt-grid-upper", TimeScale.Upper(band), first, last, top, bottom);
        }

        var rows = new StringBuilder();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            rows.Append('M').Append(Svg.Number(left)).Append(' ').Append(Svg.Number((index + 1) * RowHeight)).Append('H').Append(Svg.Number(right));
        }

        builder.OpenElement(520, "path");
        builder.AddAttribute(521, "class", "mussel-gantt-grid-rows");
        builder.AddAttribute(522, "d", rows.ToString());
        builder.CloseElement();
    }

    private void AddBoundaries(RenderTreeBuilder builder, int sequence, string classes, TimeUnit unit, DateOnly first, DateOnly last, double top, double bottom)
    {
        var path = new StringBuilder();
        foreach (var (start, _) in TimeScale.Cells(unit, first, last, FirstDayOfWeek))
        {
            if (start >= first)
            {
                path.Append('M').Append(Svg.Number(Axis.X(start))).Append(' ').Append(Svg.Number(top)).Append('V').Append(Svg.Number(bottom));
            }
        }

        builder.OpenElement(sequence, "path");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "d", path.ToString());
        builder.CloseElement();
    }

    private void AddLinks(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        var key = (layout, Axis, RowHeight, SingleDayBars);
        if (!Equals(key, linksKey))
        {
            linksKey = key;
            links = new LinkData?[layout.SpanCount];
        }

        foreach (var index in layout.SpansCrossing(frame.FirstRow))
        {
            if (LinkAt(index, left, right) is { } item)
            {
                GanttLinkBlock.Add(builder, item, frame.Arrow, frame.BadArrow);
            }
        }

        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var first = block * BlockSize;
            var (start, end) = layout.SpansStartingIn(first, first + BlockSize - 1);
            var items = new List<LinkItem>(end - start);
            for (var index = start; index < end; index++)
            {
                if (LinkAt(index, left, right) is { } item)
                {
                    items.Add(item);
                }
            }

            builder.OpenComponent<GanttLinkBlock>(1);
            builder.SetKey(block);
            builder.AddComponentParameter(2, nameof(GanttLinkBlock.Links), items);
            builder.AddComponentParameter(3, nameof(GanttLinkBlock.Arrow), frame.Arrow);
            builder.AddComponentParameter(4, nameof(GanttLinkBlock.BadArrow), frame.BadArrow);
            builder.CloseComponent();
        }
    }

    private LinkItem? LinkAt(int index, double left, double right)
    {
        var dependency = layout.SpanAt(index);
        var link = links[index] ??= CreateLink(dependency);
        return (link.High + Geometry.LineOut < left) || (link.Low - Geometry.LineOut > right) ? null : new LinkItem(dependency, link);
    }

    private LinkData CreateLink(GanttDependency dependency)
    {
        var half = RowHeight / 2.0;
        var from = snapshot.RowOf(dependency.PredecessorId);
        var to = snapshot.RowOf(dependency.SuccessorId);
        var exitRight = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish;
        var enterLeft = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.StartToStart;
        var x1 = EndX(from, exitRight);
        var x2 = EndX(to, !enterLeft);
        var y1 = (layout.AnchorOf(from) * RowHeight) + half;
        var y2 = (layout.AnchorOf(to) * RowHeight) + half;
        return new LinkData(Math.Min(x1, x2), Math.Max(x1, x2), Geometry.Route(x1, y1, exitRight, x2, y2, enterLeft, RowHeight), snapshot.IsViolated(dependency.Key));
    }

    private double EndX(int row, bool right)
    {
        var task = snapshot.Tasks[row];
        if (IsMark(task, row))
        {
            var center = Axis.X(task.Start) + (Axis.DayWidth / 2);
            var half = Geometry.MarkHalf(RowHeight);
            return right ? center + half : center - half;
        }

        return right ? Axis.XEnd(task.Finish) : Axis.X(task.Start);
    }

    private bool IsMark(GanttTask task, int row) =>
        (snapshot.SizeAt(row) == 1) && ((task.Kind == GanttTaskKind.Milestone) || (!SingleDayBars && (task.Start == task.Finish)));

    private void AddBars(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var first = block * BlockSize;
            var last = Math.Min(frame.LastRow, first + BlockSize - 1);
            var items = new List<BarBlockItem>(last - first + 1);
            for (var index = first; index <= last; index++)
            {
                var row = layout[index];
                var data = row switch
                {
                    RowLayout.TotalRow => TotalBar(),
                    RowLayout.EmptyRow => null,
                    _ => BarRow(row)
                };
                if ((data is not null) && (data.Right >= left) && (data.Left <= right))
                {
                    items.Add(new BarBlockItem(data, index, row == RowLayout.TotalRow ? TotalKey : data.Id));
                }
            }

            builder.OpenComponent<GanttBarBlock>(700);
            builder.SetKey(block);
            builder.AddComponentParameter(701, nameof(GanttBarBlock.Bars), items);
            builder.AddComponentParameter(702, nameof(GanttBarBlock.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    }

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

        var x1 = Axis.X(start);
        var x2 = Axis.XEnd(finish);
        var progress = snapshot.Progress;
        var data = new BarRowData(string.Empty, BarShape.Bar, x1, x2, x1 + ((x2 - x1) * progress / 100.0))
        {
            Group = true,
            Progress = progress,
            Label = BarLabel(progress, string.Empty, Gantt.EffectiveOptions.TotalRowName(uiCulture)),
            LabelX = x2 + LabelGap,
            Tooltip = Gantt.EffectiveOptions.TotalRowName(uiCulture)
        };
        totalBar = (previousTotalBar is { } previous) && previous.Equals(data) ? previous : data;
        previousTotalBar = totalBar;
        return totalBar;
    }

    private BarRowData BarRow(int row)
    {
        var task = snapshot.Tasks[row];
        if (barRows.TryGetValue(task.Id, out var cached))
        {
            return cached;
        }

        var group = snapshot.SizeAt(row) > 1;
        var duration = snapshot.DurationAt(row);
        var violations = group ? [] : snapshot.GetTaskViolations(task.Id);
        var color = colors.TryGetValue(task.Id, out var resolved) ? ColorValue(resolved) : null;
        var resources = TextFormats.Resources(snapshot, task, language);
        var label = BarLabel(task.Progress, resources, task.Name);
        BarRowData data;
        if (IsMark(task, row))
        {
            var center = Axis.X(task.Start) + (Axis.DayWidth / 2);
            var half = Geometry.MarkHalf(RowHeight);
            var shape = task.Kind == GanttTaskKind.Milestone ? BarShape.Diamond : BarShape.Dot;
            data = new BarRowData(task.Id, shape, center - half, center + half, center - half)
            {
                Filled = task.Progress >= 100,
                LabelX = center + half + LabelGap
            };
        }
        else
        {
            var x1 = Axis.X(task.Start);
            var x2 = Axis.XEnd(task.Finish);
            data = new BarRowData(task.Id, BarShape.Bar, x1, x2, Geometry.DoneRight(snapshot, task, duration, x1, x2, Axis))
            {
                LabelX = x2 + LabelGap
            };
        }

        data = data with
        {
            Group = group,
            Manual = task.Mode == GanttTaskMode.Manual,
            Violated = !violations.IsEmpty,
            Progress = task.Progress,
            Color = color,
            Label = label,
            Tooltip = TooltipText?.Invoke(task) ?? Tooltip(task, duration, resources, violations),
            StartDay = task.Start.DayNumber,
            FinishDay = task.Finish.DayNumber,
            Permissions = PermissionsOf(task)
        };
        return Remember(task.Id, data);
    }

    private BarRowData Remember(string id, BarRowData data)
    {
        if (previousBarRows.TryGetValue(id, out var last) && last.Equals(data))
        {
            data = last;
        }

        barRows[id] = data;
        return data;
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

    private string Tooltip(GanttTask task, int duration, string resources, ImmutableArray<GanttViolation> violations)
    {
        var builder = new StringBuilder(task.Name);
        builder.Append('\n').Append(DateText(task.Start)).Append(" – ").Append(DateText(task.Finish));
        builder.Append('\n').Append(durationLabel).Append(": ").Append(DurationText(duration));
        builder.Append('\n').Append(progressLabel).Append(": ").Append(task.Progress.ToString(CultureInfo.InvariantCulture)).Append('%');
        if (resources.Length > 0)
        {
            builder.Append('\n').Append(resourcesLabel).Append(": ").Append(resources);
        }

        foreach (var violation in violations)
        {
            builder.Append('\n').Append(ViolationText(violation));
        }

        return builder.ToString();
    }

    private readonly record struct ChartFrame(int FirstDay, int LastDay, int FirstRow, int LastRow, double Height, string Arrow, string BadArrow);
}
