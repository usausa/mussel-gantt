namespace MusselGantt.Internal;

using System.Text;

using Microsoft.AspNetCore.Components.Rendering;

internal readonly record struct RollupKey(object Rows, object Stamp, RowOptions Options);

internal readonly record struct RollupLook(GanttTaskColor Color, int Progress, GanttScheduleState? Schedule, bool Critical, string? Custom);

internal readonly record struct RollupSpan(double Left, double Right);

internal sealed record RollupPart(string Classes, string? Color, string Path);

internal sealed class RollupShapes(RollupPart[] parts) : IEquatable<RollupShapes>
{
    private readonly RollupPart[] parts = parts;

    public bool Equals(RollupShapes? other) => (other is not null) && parts.AsSpan().SequenceEqual(other.parts);

    public override bool Equals(object? obj) => Equals(obj as RollupShapes);

    public override int GetHashCode() => parts.Length;

    public void Build(RenderTreeBuilder builder)
    {
        foreach (var part in parts)
        {
            builder.OpenElement(0, "path");
            builder.AddAttribute(1, "class", part.Classes);
            if (part.Color is { } color)
            {
                builder.AddAttribute(2, "style", $"--mussel-gantt-c:{color}");
            }

            builder.AddAttribute(3, "d", part.Path);
            builder.CloseElement();
        }
    }
}

internal sealed class Rollup
{
    private const double ThicknessRatio = 0.3;

    private const double MarkRatio = 0.6;

    private const double Edge = 1;

    private const double MarkEdge = 1.5;

    private const double LeastGap = 1;

    private const double LeastWidth = 4;

    private readonly List<(RollupLook Look, List<RollupSpan> Bars, List<double> Marks)> looks = [];

    private readonly Dictionary<RollupLook, int> places = [];

    private (double Left, double Right, int RowHeight, double BarHeight) area;

    private RollupShapes? shapes;

    public void AddBar(RollupLook look, double left, double right) => looks[PlaceOf(look)].Bars.Add(new RollupSpan(left, right));

    public void AddMark(RollupLook look, double center) => looks[PlaceOf(look)].Marks.Add(center);

    public void Settle()
    {
        foreach (var (_, bars, marks) in looks)
        {
            Join(bars);
            marks.Sort();
        }
    }

    public RollupShapes ShapesIn(double left, double right, int rowHeight, double barHeight)
    {
        var next = (left, right, rowHeight, barHeight);
        if ((shapes is not null) && (area == next))
        {
            return shapes;
        }

        area = next;
        var middle = rowHeight / 2.0;
        var half = Math.Max(1, Math.Round(rowHeight * barHeight * ThicknessRatio / 2)) + ((rowHeight % 2) * 0.5);
        var markHalf = Geometry.MarkHalf(rowHeight, barHeight) * MarkRatio;
        var parts = new List<RollupPart>();
        foreach (var (look, bars, _) in looks)
        {
            if (bars.FindAll(x => (x.Right >= left) && (x.Left <= right)) is { Count: > 0 } shown)
            {
                AddParts(parts, look, BarPath(shown, middle, half + Edge, 0), BarPath(shown, middle, half, Edge));
            }
        }

        foreach (var (look, _, marks) in looks)
        {
            if (marks.FindAll(x => (x + markHalf >= left) && (x - markHalf <= right)) is { Count: > 0 } shown)
            {
                AddParts(parts, look, MarkPath(shown, middle, markHalf + MarkEdge), MarkPath(shown, middle, markHalf));
            }
        }

        shapes = new RollupShapes([.. parts]);
        return shapes;
    }

    private static void AddParts(List<RollupPart> parts, RollupLook look, string edge, string shape)
    {
        parts.Add(new RollupPart(look.Critical ? "mussel-gantt-rollup-edge mussel-gantt-rollup-critical" : "mussel-gantt-rollup-edge", null, edge));
        parts.Add(new RollupPart($"mussel-gantt-rollup {TaskClasses.Join(look.Custom, look.Progress, look.Schedule, look.Critical)}", MusselGanttView.ColorValue(look.Color), shape));
    }

    private static void Join(List<RollupSpan> spans)
    {
        spans.Sort(static (x, y) => x.Left.CompareTo(y.Left));
        var count = 0;
        for (var i = 0; i < spans.Count; i++)
        {
            var span = spans[i];
            if ((count > 0) && IsJoined(spans[count - 1], span))
            {
                spans[count - 1] = spans[count - 1] with { Right = Math.Max(spans[count - 1].Right, span.Right) };
            }
            else
            {
                spans[count++] = span;
            }
        }

        spans.RemoveRange(count, spans.Count - count);
    }

    private static bool IsJoined(RollupSpan last, RollupSpan next) =>
        (next.Left < last.Right) || ((next.Left - last.Right < LeastGap) && (Math.Min(last.Right - last.Left, next.Right - next.Left) < LeastWidth));

    private static string BarPath(List<RollupSpan> spans, double middle, double half, double inset)
    {
        var builder = new StringBuilder();
        var top = Svg.Number(middle - half);
        var bottom = Svg.Number(middle + half);
        foreach (var (left, right) in spans)
        {
            var side = Math.Min(inset, (right - left) / LeastWidth);
            var start = Svg.Number(left + side);
            builder.Append('M').Append(start).Append(' ').Append(top).Append('H').Append(Svg.Number(right - side)).Append('V').Append(bottom).Append('H').Append(start).Append('z');
        }

        return builder.ToString();
    }

    private static string MarkPath(List<double> centers, double middle, double half)
    {
        var builder = new StringBuilder();
        var size = Svg.Number(half);
        var level = Svg.Number(middle);
        var last = Double.NaN;
        foreach (var center in centers)
        {
            if (center - last < LeastGap)
            {
                continue;
            }

            last = center;
            builder.Append('M').Append(Svg.Number(center - half)).Append(' ').Append(level)
                .Append('l').Append(size).Append(" -").Append(size)
                .Append('l').Append(size).Append(' ').Append(size)
                .Append("l-").Append(size).Append(' ').Append(size).Append('z');
        }

        return builder.ToString();
    }

    private int PlaceOf(RollupLook look)
    {
        if (!places.TryGetValue(look, out var place))
        {
            place = looks.Count;
            places[look] = place;
            looks.Add((look, [], []));
        }

        return place;
    }
}
