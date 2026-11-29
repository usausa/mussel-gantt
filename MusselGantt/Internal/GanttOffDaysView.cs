namespace MusselGantt.Internal;

using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class GanttOffDaysView : ComponentBase
{
    private const double MinWidth = 4;

    private (TimeAxis Axis, int First, int Last, GanttCalendar? Calendar, double Height) rendered;

    [Parameter]
    public TimeAxis Axis { get; set; }

    [Parameter]
    public int FirstDay { get; set; }

    [Parameter]
    public int LastDay { get; set; }

    [Parameter]
    [EditorRequired]
    public GanttCalendar Calendar { get; set; } = default!;

    [Parameter]
    public double Height { get; set; }

    protected override bool ShouldRender() => (Axis, FirstDay, LastDay, Calendar, Height) != rendered;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        rendered = (Axis, FirstDay, LastDay, Calendar, Height);
        var axis = Axis;
        if (axis.DayWidth < MinWidth)
        {
            return;
        }

        var work = WorkCalendar.For(Calendar);
        var paths = new Dictionary<string, StringBuilder>(StringComparer.Ordinal);
        var width = Svg.Number(axis.DayWidth);
        var height = Svg.Number(Height);
        var first = axis.DateAt(FirstDay);
        var last = axis.DateAt(LastDay);
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (!work.IsWorking(date))
            {
                var color = work.FindDay(date)?.Color ?? string.Empty;
                if (!paths.TryGetValue(color, out var path))
                {
                    path = new StringBuilder();
                    paths[color] = path;
                }

                path.Append('M').Append(Svg.Number(axis.X(date))).Append(" 0h").Append(width).Append('v').Append(height).Append("h-").Append(width).Append('z');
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
