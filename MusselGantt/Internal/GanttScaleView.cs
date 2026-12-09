namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttScaleView : ComponentBase
{
    private const double FlagWidth = 160;

    private (TimeAxis Axis, bool Hourly, int First, int Last, GanttLanguage? Language, WorkCalendar? Work, DateTime? Status, DayOfWeek WeekStart, int Height, double Text, bool Pin, IReadOnlyList<GanttMarker>? Markers) rendered;

    [Parameter]
    public TimeAxis Axis { get; set; }

    [Parameter]
    public bool Hourly { get; set; }

    [Parameter]
    public int FirstDay { get; set; }

    [Parameter]
    public int LastDay { get; set; }

    [Parameter]
    [EditorRequired]
    public GanttLanguage Language { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public WorkCalendar Work { get; set; } = default!;

    [Parameter]
    public DateTime? StatusDate { get; set; }

    [Parameter]
    public DayOfWeek WeekStart { get; set; }

    [Parameter]
    public int RowHeight { get; set; }

    [Parameter]
    public double TextSize { get; set; } = TimeScale.BaseTextSize;

    [Parameter]
    public bool PinLabels { get; set; }

    [Parameter]
    public IReadOnlyList<GanttMarker>? Markers { get; set; }

    protected override bool ShouldRender() => Key() != rendered;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        rendered = Key();
        var height = RowHeight;
        var axis = Axis;
        var place = new TimePlace(axis, Hourly);
        var work = Work;
        var band = TimeScale.Band(axis.DayWidth, TextSize, Hourly);
        var first = axis.DateAt(FirstDay);
        var last = axis.DateAt(LastDay);
        var left = axis.X(first);
        var right = axis.XEnd(last);
        var upper = TimeScale.Upper(band);
        var lower = TimeScale.Lower(band);
        var initials = new string[7];
        for (var i = 0; i < 7; i++)
        {
            initials[i] = DateTexts.WeekdayInitial((DayOfWeek)i, Language.Culture);
        }

        builder.OpenElement(0, "svg");
        builder.AddAttribute(1, "class", "mussel-gantt-scale");
        builder.AddAttribute(2, "width", Svg.Number(axis.Width));
        builder.AddAttribute(3, "height", Svg.Number(height * 2));
        var lines = new StringBuilder();
        builder.OpenElement(4, "g");
        builder.AddAttribute(5, "class", "mussel-gantt-upper");
        foreach (var (start, end) in TimeScale.TimeCells(upper, first, last, WeekStart))
        {
            var x = axis.X(start);
            var label = upper switch
            {
                TimeUnit.Hour => TimeScale.HourHeading(start, Language),
                TimeUnit.Day => TimeScale.DayLabel(Dates.Day(start), Language),
                _ => TimeScale.Label(upper, Dates.Day(start), Language, WeekStart)
            };
            if (LabelLeft(x, end, left, right, label) is { } at)
            {
                builder.OpenElement(6, "text");
                builder.AddAttribute(7, "x", Svg.Number(at + 4));
                builder.AddAttribute(8, "y", Svg.Number(height / 2.0));
                builder.AddContent(9, label);
                builder.CloseElement();
            }

            if (x >= left)
            {
                lines.Append('M').Append(Svg.Number(x)).Append(" 0V").Append(Svg.Number(height * 2));
            }
        }

        builder.CloseElement();
        builder.OpenElement(10, "g");
        builder.AddAttribute(11, "class", "mussel-gantt-lower");
        foreach (var (start, end) in TimeScale.TimeCells(lower, first, last, WeekStart))
        {
            var x = axis.X(start);
            if (lower == TimeUnit.Day)
            {
                AddDay(builder, Dates.Day(start), x, work, initials);
            }
            else
            {
                var cell = (end is { } next ? axis.X(next) : axis.Width) - x;
                var label = lower is TimeUnit.Hour or TimeUnit.QuarterHour ? TimeScale.TimeLabel(lower, start, Language) : TimeScale.Fit(lower, Dates.Day(start), cell, TextSize, Language, WeekStart);
                if (LabelLeft(x, end, left, right, label) is { } at)
                {
                    builder.OpenElement(20, "text");
                    builder.AddAttribute(21, "x", Svg.Number(at + 3));
                    builder.AddAttribute(22, "y", Svg.Number(height * 1.5));
                    builder.AddContent(23, label);
                    builder.CloseElement();
                }
            }

            if (x >= left)
            {
                lines.Append('M').Append(Svg.Number(x)).Append(' ').Append(Svg.Number(height)).Append('V').Append(Svg.Number(height * 2));
            }
        }

        builder.CloseElement();
        lines.Append('M').Append(Svg.Number(left)).Append(' ').Append(Svg.Number(height)).Append('H').Append(Svg.Number(right));
        builder.OpenElement(30, "path");
        builder.AddAttribute(31, "class", "mussel-gantt-scale-lines");
        builder.AddAttribute(32, "d", lines.ToString());
        builder.CloseElement();
        if (Markers is { Count: > 0 } markers)
        {
            foreach (var marker in markers)
            {
                if ((marker.Text.Length > 0) && Geometry.MarkerShown(marker, first, last))
                {
                    AddFlag(builder, place, marker, left, right);
                }
            }
        }

        if ((StatusDate is { } status) && (Dates.EndDay(status) >= first) && (Dates.EndDay(status) <= last))
        {
            var x = place.End(status);
            var text = Hourly
                ? TextFormats.Fill(Language.DateTimeFormat, Dates.EndDay(status).ToString(Language.MonthDayPattern, Language.Culture), TextFormats.ClockText(status, true))
                : Dates.EndDay(status).ToString(Language.MonthDayPattern, Language.Culture);
            builder.OpenElement(140, "g");
            builder.AddAttribute(141, "class", "mussel-gantt-status-flag");
            builder.OpenElement(142, "rect");
            builder.AddAttribute(143, "x", Svg.Number(x));
            builder.AddAttribute(144, "y", Svg.Number(height * 0.15));
            builder.AddAttribute(145, "width", Svg.Number((text.Length * 7 * TextSize / TimeScale.BaseTextSize) + 8));
            builder.AddAttribute(146, "height", Svg.Number(height * 0.7));
            builder.CloseElement();
            builder.OpenElement(147, "text");
            builder.AddAttribute(148, "x", Svg.Number(x + 4));
            builder.AddAttribute(149, "y", Svg.Number(height / 2.0));
            builder.AddContent(150, text);
            builder.CloseElement();
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private (TimeAxis Axis, bool Hourly, int First, int Last, GanttLanguage? Language, WorkCalendar? Work, DateTime? Status, DayOfWeek WeekStart, int Height, double Text, bool Pin, IReadOnlyList<GanttMarker>? Markers) Key() =>
        (Axis, Hourly, FirstDay, LastDay, Language, Work, StatusDate, WeekStart, RowHeight, TextSize, PinLabels, Markers);

    private void AddFlag(RenderTreeBuilder builder, TimePlace place, GanttMarker marker, double left, double right)
    {
        var height = RowHeight;
        double x;
        double width;
        if (marker.Finish is { } finish)
        {
            var start = place.Start(marker.Start);
            var end = place.Finish(marker.Start, finish);
            x = PinLabels ? Math.Max(start, left) : start;
            width = (PinLabels ? Math.Min(end, right) : end) - x;
        }
        else
        {
            x = place.Point(marker.Start);
            width = Math.Min(TimeScale.TextWidth(marker.Text, TextSize) + 8, FlagWidth * TextSize / TimeScale.BaseTextSize);
        }

        var top = Svg.Number(height * 0.15);
        var flagHeight = Svg.Number(height * 0.7);
        builder.OpenElement(120, "g");
        builder.AddAttribute(121, "class", marker.Finish is null ? "mussel-gantt-marker-flag" : "mussel-gantt-period-flag");
        builder.AddAttribute(122, "style", Geometry.MarkerStyle(marker));
        builder.OpenElement(123, "title");
        builder.AddContent(124, marker.Text);
        builder.CloseElement();
        builder.OpenElement(125, "rect");
        builder.AddAttribute(126, "x", Svg.Number(x));
        builder.AddAttribute(127, "y", top);
        builder.AddAttribute(128, "width", Svg.Number(width));
        builder.AddAttribute(129, "height", flagHeight);
        builder.CloseElement();
        builder.OpenElement(130, "svg");
        builder.AddAttribute(131, "x", Svg.Number(x));
        builder.AddAttribute(132, "y", top);
        builder.AddAttribute(133, "width", Svg.Number(width));
        builder.AddAttribute(134, "height", flagHeight);
        builder.OpenElement(135, "text");
        builder.AddAttribute(136, "x", "4");
        builder.AddAttribute(137, "y", Svg.Number(height * 0.35));
        builder.AddContent(138, marker.Text);
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
    }

    private double? LabelLeft(double x, DateTime? end, double left, double right, string label)
    {
        if (!PinLabels || (x >= left))
        {
            return x;
        }

        var room = (end is { } next ? Axis.X(next) : right) - left;
        return room >= TimeScale.TextWidth(label, TextSize) + 8 ? left : null;
    }

    private void AddDay(RenderTreeBuilder builder, DateOnly date, double x, WorkCalendar work, string[] initials)
    {
        var height = RowHeight;
        var classes = date.DayOfWeek switch
        {
            DayOfWeek.Saturday => "mussel-gantt-day mussel-gantt-saturday",
            DayOfWeek.Sunday => "mussel-gantt-day mussel-gantt-sunday",
            _ => work.IsWorking(date) ? "mussel-gantt-day" : "mussel-gantt-day mussel-gantt-off"
        };
        var center = Svg.Number(x + (Axis.DayWidth / 2));
        builder.OpenElement(100, "text");
        builder.AddAttribute(101, "class", classes);
        builder.AddAttribute(102, "x", center);
        if (work.FindDay(date)?.Name is { Length: > 0 } name)
        {
            builder.OpenElement(103, "title");
            builder.AddContent(104, name);
            builder.CloseElement();
        }

        builder.OpenElement(105, "tspan");
        builder.AddAttribute(106, "x", center);
        builder.AddAttribute(107, "y", Svg.Number(height * 1.36));
        builder.AddContent(108, date.Day.ToString(CultureInfo.InvariantCulture));
        builder.CloseElement();
        builder.OpenElement(109, "tspan");
        builder.AddAttribute(110, "class", "mussel-gantt-weekday");
        builder.AddAttribute(111, "x", center);
        builder.AddAttribute(112, "y", Svg.Number(height * 1.8));
        builder.AddContent(113, initials[(int)date.DayOfWeek]);
        builder.CloseElement();
        builder.CloseElement();
    }
}
