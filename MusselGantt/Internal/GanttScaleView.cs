namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttScaleView : ComponentBase
{
    private const double LabelSize = 12;

    private (TimeAxis Axis, int First, int Last, GanttLanguage? Language, GanttCalendar? Calendar, DateOnly? Status, DayOfWeek WeekStart, int Height, bool Pin) rendered;

    [Parameter]
    public TimeAxis Axis { get; set; }

    [Parameter]
    public int FirstDay { get; set; }

    [Parameter]
    public int LastDay { get; set; }

    [Parameter]
    [EditorRequired]
    public GanttLanguage Language { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public GanttCalendar Calendar { get; set; } = default!;

    [Parameter]
    public DateOnly? StatusDate { get; set; }

    [Parameter]
    public DayOfWeek WeekStart { get; set; }

    [Parameter]
    public int RowHeight { get; set; }

    [Parameter]
    public bool PinLabels { get; set; }

    protected override bool ShouldRender() => Key() != rendered;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        rendered = Key();
        var height = RowHeight;
        var axis = Axis;
        var work = WorkCalendar.For(Calendar);
        var band = TimeScale.Band(axis.DayWidth);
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
        foreach (var (start, end) in TimeScale.Cells(upper, first, last, WeekStart))
        {
            var x = axis.X(start);
            var label = TimeScale.Label(upper, start, Language, WeekStart);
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
        foreach (var (start, end) in TimeScale.Cells(lower, first, last, WeekStart))
        {
            var x = axis.X(start);
            if (lower == TimeUnit.Day)
            {
                AddDay(builder, start, x, work, initials);
            }
            else
            {
                var cell = ((end ?? DateOnly.MaxValue).DayNumber - start.DayNumber) * axis.DayWidth;
                var label = TimeScale.Fit(lower, start, cell, LabelSize, Language, WeekStart);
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
        if ((StatusDate is { } status) && (status >= first) && (status <= last))
        {
            var x = axis.XEnd(status);
            var text = status.ToString(Language.MonthDayPattern, Language.Culture);
            builder.OpenElement(33, "g");
            builder.AddAttribute(34, "class", "mussel-gantt-status-flag");
            builder.OpenElement(35, "rect");
            builder.AddAttribute(36, "x", Svg.Number(x));
            builder.AddAttribute(37, "y", Svg.Number(height * 0.15));
            builder.AddAttribute(38, "width", Svg.Number((text.Length * 7) + 8));
            builder.AddAttribute(39, "height", Svg.Number(height * 0.7));
            builder.CloseElement();
            builder.OpenElement(40, "text");
            builder.AddAttribute(41, "x", Svg.Number(x + 4));
            builder.AddAttribute(42, "y", Svg.Number(height / 2.0));
            builder.AddContent(43, text);
            builder.CloseElement();
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private (TimeAxis Axis, int First, int Last, GanttLanguage? Language, GanttCalendar? Calendar, DateOnly? Status, DayOfWeek WeekStart, int Height, bool Pin) Key() =>
        (Axis, FirstDay, LastDay, Language, Calendar, StatusDate, WeekStart, RowHeight, PinLabels);

    private double? LabelLeft(double x, DateOnly? end, double left, double right, string label)
    {
        if (!PinLabels || (x >= left))
        {
            return x;
        }

        var room = (end is { } next ? Axis.X(next) : right) - left;
        return room >= TimeScale.TextWidth(label, LabelSize) + 8 ? left : null;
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
