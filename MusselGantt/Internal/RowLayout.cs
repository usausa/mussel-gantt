namespace MusselGantt.Internal;

internal sealed class RowLayout
{
    public const int TotalRow = -1;

    public const int EmptyRow = -2;

    private readonly int[] rows;

    private readonly int[] anchors;

    private readonly int[]? kept;

    private const int LongSpan = 64;

    private (int Low, int High, GanttDependency Dependency)[]? spans;

    private int[] longSpans = [];

    public RowLayout(GanttSnapshot snapshot, IReadOnlyCollection<string> collapsed, bool total, bool empty, IReadOnlySet<string>? filtered = null)
    {
        Snapshot = snapshot;
        var tasks = snapshot.Tasks;
        anchors = new int[tasks.Length];
        if (filtered is not null)
        {
            kept = new int[tasks.Length + 1];
            for (var i = 0; i < tasks.Length; i++)
            {
                kept[i + 1] = kept[i] + (filtered.Contains(tasks[i].Id) ? 0 : 1);
            }
        }

        var list = new List<int>(tasks.Length + 2);
        if (total)
        {
            list.Add(TotalRow);
        }

        var hidden = 0;
        var hiddenEnd = 0;
        var hiddenAnchor = 0;
        for (var i = 0; i < tasks.Length; i++)
        {
            var size = snapshot.SizeAt(i);
            if ((kept is not null) && (kept[i + size] == kept[i]))
            {
                anchors[i] = -1;
                hidden++;
                continue;
            }

            if (i < hiddenEnd)
            {
                anchors[i] = hiddenAnchor;
                continue;
            }

            anchors[i] = list.Count;
            list.Add(i);
            if ((size > 1) && collapsed.Contains(tasks[i].Id))
            {
                hiddenEnd = i + size;
                hiddenAnchor = anchors[i];
            }
        }

        if (empty)
        {
            list.Add(EmptyRow);
        }

        rows = [.. list];
        FilteredCount = hidden;
    }

    public GanttSnapshot Snapshot { get; }

    public int Count => rows.Length;

    public int FilteredCount { get; }

    public int this[int index] => rows[index];

    public int AnchorOf(int taskRow) => anchors[taskRow];

    public bool IsShown(int taskRow) => (anchors[taskRow] >= 0) && (rows[anchors[taskRow]] == taskRow);

    public bool IsFiltered(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && (anchors[row] < 0);

    public bool CanToggle(int taskRow)
    {
        var size = Snapshot.SizeAt(taskRow);
        return kept is null ? size > 1 : kept[taskRow + size] - kept[taskRow + 1] > 0;
    }

    public int IndexOf(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && IsShown(row) ? anchors[row] : -1;

    public int SpanCount => Spans().Length;

    public GanttDependency SpanAt(int index) => Spans()[index].Dependency;

    public IEnumerable<GanttDependency> DependenciesIn(int first, int last)
    {
        var all = Spans();
        foreach (var index in SpansIn(first, last))
        {
            yield return all[index].Dependency;
        }
    }

    public List<int> SpansIn(int first, int last)
    {
        var all = Spans();
        var found = new List<int>();
        foreach (var index in longSpans)
        {
            if ((all[index].Low <= last) && (all[index].High >= first))
            {
                found.Add(index);
            }
        }

        for (var i = LowerBound(all, first - LongSpan); i < all.Length; i++)
        {
            var (spanLow, spanHigh, _) = all[i];
            if (spanLow > last)
            {
                break;
            }

            if ((spanHigh >= first) && (spanHigh - spanLow <= LongSpan))
            {
                found.Add(i);
            }
        }

        return found;
    }

    public (int Start, int End) SpansStartingIn(int first, int last)
    {
        var all = Spans();
        return (LowerBound(all, first), LowerBound(all, last + 1));
    }

    public List<int> SpansCrossing(int row)
    {
        var all = Spans();
        var found = new List<int>();
        foreach (var index in longSpans)
        {
            if ((all[index].Low < row) && (all[index].High >= row))
            {
                found.Add(index);
            }
        }

        for (var i = LowerBound(all, row - LongSpan); (i < all.Length) && (all[i].Low < row); i++)
        {
            if ((all[i].High >= row) && (all[i].High - all[i].Low <= LongSpan))
            {
                found.Add(i);
            }
        }

        return found;
    }

    private static int LowerBound((int Low, int High, GanttDependency Dependency)[] all, int low)
    {
        var lo = 0;
        var hi = all.Length;
        while (lo < hi)
        {
            var middle = (lo + hi) / 2;
            if (all[middle].Low < low)
            {
                lo = middle + 1;
            }
            else
            {
                hi = middle;
            }
        }

        return lo;
    }

    private (int Low, int High, GanttDependency Dependency)[] Spans()
    {
        if (spans is { } built)
        {
            return built;
        }

        var list = new List<(int Low, int High, GanttDependency Dependency)>(Snapshot.Dependencies.Length);
        foreach (var dependency in Snapshot.Dependencies)
        {
            var from = Snapshot.RowOf(dependency.PredecessorId);
            var to = Snapshot.RowOf(dependency.SuccessorId);
            if ((from < 0) || (to < 0))
            {
                continue;
            }

            var a = anchors[from];
            var b = anchors[to];
            if ((a >= 0) && (b >= 0) && (a != b))
            {
                list.Add((Math.Min(a, b), Math.Max(a, b), dependency));
            }
        }

        list.Sort(static (x, y) => x.Low.CompareTo(y.Low));
        var longs = new List<int>();
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].High - list[i].Low > LongSpan)
            {
                longs.Add(i);
            }
        }

        longSpans = [.. longs];
        spans = [.. list];
        return spans;
    }
}
