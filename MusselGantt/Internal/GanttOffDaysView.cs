namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttOffDaysView : ComponentBase
{
    private const double MinWidth = 4;

    private (TimeAxis Axis, bool Hourly, int First, int Last, WorkCalendar? Work, double Height) rendered;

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
    public WorkCalendar Work { get; set; } = default!;

    [Parameter]
    public double Height { get; set; }

    public static bool ShowsHours(TimeAxis axis, bool hourly) => hourly && (axis.DayWidth >= MinWidth * 12);

    public static void AppendHours(StringBuilder path, TimeAxis axis, DateOnly date, ImmutableArray<GanttWorkingTime> times, double top, double height)
    {
        var from = TimeSpan.Zero;
        foreach (var time in times)
        {
            AppendGap(path, axis, date, from, time.Start, top, height);
            from = time.End;
        }

        AppendGap(path, axis, date, from, TimeSpan.FromDays(1), top, height);
    }

    public static void AppendGap(StringBuilder path, TimeAxis axis, DateOnly date, TimeSpan from, TimeSpan to, double top, double height)
    {
        if (to <= from)
        {
            return;
        }

        var day = axis.X(date);
        var left = day + (from.TotalDays * axis.DayWidth);
        var width = Svg.Number((to - from).TotalDays * axis.DayWidth);
        path.Append('M').Append(Svg.Number(left)).Append(' ').Append(Svg.Number(top)).Append('h').Append(width).Append('v').Append(Svg.Number(height)).Append("h-").Append(width).Append('z');
    }

    protected override bool ShouldRender() => (Axis, Hourly, FirstDay, LastDay, Work, Height) != rendered;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        rendered = (Axis, Hourly, FirstDay, LastDay, Work, Height);
        var axis = Axis;
        if (axis.DayWidth < MinWidth)
        {
            return;
        }

        var work = Work;
        var hours = ShowsHours(axis, Hourly);
        var paths = new Dictionary<string, StringBuilder>(StringComparer.Ordinal);
        var width = Svg.Number(axis.DayWidth);
        var height = Svg.Number(Height);
        var first = axis.FirstDateAt(FirstDay);
        var last = axis.LastDateAt(LastDay);
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if ((axis.Shown is null) && !work.IsWorking(date))
            {
                var color = work.FindDay(date)?.Color ?? string.Empty;
                if (!paths.TryGetValue(color, out var path))
                {
                    path = new StringBuilder();
                    paths[color] = path;
                }

                path.Append('M').Append(Svg.Number(axis.X(date))).Append(" 0h").Append(width).Append('v').Append(height).Append("h-").Append(width).Append('z');
            }
            else if (hours && !axis.Hides(date))
            {
                if (!paths.TryGetValue(string.Empty, out var path))
                {
                    path = new StringBuilder();
                    paths[string.Empty] = path;
                }

                AppendHours(path, axis, date, work.WorkingTimesOf(date), 0, Height);
            }

            if (date == DateOnly.MaxValue)
            {
                break;
            }
        }

        foreach (var (color, path) in paths)
        {
            builder.OpenElement(0, "path");
            builder.SetKey(color);
            builder.AddAttribute(1, "class", "mussel-gantt-off-days");
            if (color.Length > 0)
            {
                builder.AddAttribute(2, "style", $"fill:{color}");
            }

            builder.AddAttribute(3, "d", path.ToString());
            builder.CloseElement();
        }
    }
}
