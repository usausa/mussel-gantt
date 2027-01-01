namespace MusselGantt.Internal;

using System.Globalization;

internal readonly record struct TableKey(object Rows, object Stamp, RowTable Table, RowOptions Options, ViewColumns Columns);

internal readonly record struct BarKey(object Rows, object Stamp, RowTable? Table, object? Groups);

internal readonly record struct ShapeKey(object Rows, object Stamp, BarRowData?[] Bars, BarArea Area, Rollup?[]? Rollups = null);

internal readonly record struct IndicatorKey(object Rows, object Stamp, BarRowData?[] Bars, double Width, int RowHeight);

internal readonly record struct BandKey(object Rows, object Stamp, double Left, double Right, int RowHeight);

internal readonly record struct LineKey(object Lines, object Stamp, RowOptions Options, object? Colors);

internal readonly record struct LinkKey(LineItem[] Lines, double Left, double Right, LinkMarkers Markers, TaskPathView? Path);

internal readonly record struct LabelKey(LinkItem[] Links);

internal readonly record struct BoundaryKey(TimeUnit Unit, ScaleRules Rules, DateOnly First, DateOnly Last, DateOnly Origin, double DayWidth, WorkCalendar? Shown, double Top, double Bottom);

internal readonly record struct BarArea(double Left, double Right, int RowHeight, string Hatch, TaskPathView? Path);

internal sealed class Kept<TKey, TValue>
    where TKey : struct, IEquatable<TKey>
    where TValue : class
{
    private TKey key;

    public TValue? Value { get; private set; }

    public bool Has(TKey next) => (Value is not null) && key.Equals(next);

    public TValue Set(TKey next, TValue value)
    {
        key = next;
        Value = value;
        return value;
    }
}

internal sealed class BlockPlace(int first, int top)
{
    public int First { get; } = first;

    public int Top { get; } = top;

    public string Number { get; } = first.ToString(CultureInfo.InvariantCulture);

    public string Transform { get; } = $"translate(0,{top.ToString(CultureInfo.InvariantCulture)})";

    public string Style { get; } = $"top:{top.ToString(CultureInfo.InvariantCulture)}px";
}

internal sealed class RowBlock(int key, int first, int count)
{
    private BlockPlace? place;

    public int Key { get; } = key;

    public int First { get; set; } = first;

    public int Count { get; set; } = count;

    public int Last => First + Count - 1;

    public object Rows { get; private set; } = new();

    public object Lines { get; private set; } = new();

    public bool ShowsNumbers { get; set; }

    public Kept<TableKey, TableRowItem[]> Table { get; } = new();

    public Kept<BarKey, BarRowData?[]> Bars { get; } = new();

    public Kept<RollupKey, Rollup?[]> Rollups => field ??= new();

    public Kept<ShapeKey, BarRowItem[]> Shapes { get; } = new();

    public Kept<ShapeKey, BaselineItem[]> Baselines { get; } = new();

    public Kept<IndicatorKey, IndicatorItem[]> Indicators { get; } = new();

    public Kept<BandKey, BandItem[]> Bands { get; } = new();

    public Kept<LineKey, LineItem[]> Routes { get; } = new();

    public Kept<LinkKey, LinkItem[]> Links { get; } = new();

    public Kept<LabelKey, LinkLabelItem[]> LinkLabels => field ??= new();

    public LoadItem[]? Loads { get; set; }

    public object? RouteStamp { get; set; }

    public BlockPlace PlaceAt(int top)
    {
        if ((place is null) || (place.First != First) || (place.Top != top))
        {
            place = new BlockPlace(First, top);
        }

        return place;
    }

    public void ChangeRows()
    {
        Rows = new object();
        Lines = new object();
    }

    public void ChangeLines() => Lines = new object();
}

internal sealed class RowBlocks
{
    public const int Size = 16;

    private const int Smallest = Size / 2;

    private List<RowBlock> items = [];

    private RowLayout? layout;

    private int first;

    private int last = -1;

    private int nextKey;

    public IReadOnlyList<RowBlock> Items => items;

    public RowBlock Above { get; } = new(-1, 0, 0);

    public static RowBlocks Of(RowLayout layout, int first, int last)
    {
        var blocks = new RowBlocks();
        blocks.MoveTo(layout, first, last, false, null, false);
        return blocks;
    }

    public void MoveTo(RowLayout next, int nextFirst, int nextLast, bool sameRows, IReadOnlyList<int>? differing, bool keepsOthers)
    {
        var previous = layout;
        layout = next;
        if ((previous is null) || (nextLast < nextFirst) || !(sameRows || CanFollow(previous, next)))
        {
            items = Aligned(nextFirst, nextLast);
        }
        else if (!sameRows)
        {
            Follow(index => IndexIn(next, previous, index), nextFirst, nextLast);
        }
        else if ((first != nextFirst) || (last != nextLast))
        {
            Follow(static index => index, nextFirst, nextLast);
        }

        first = nextFirst;
        last = nextLast;
        if ((previous is null) || ReferenceEquals(previous, next))
        {
            if (!keepsOthers)
            {
                ChangeAll();
            }

            return;
        }

        if ((differing is null) || !keepsOthers)
        {
            ChangeAll();
            return;
        }

        if (!sameRows)
        {
            foreach (var block in items)
            {
                block.ChangeLines();
            }
        }

        foreach (var slot in differing)
        {
            Change(next, slot, sameRows);
        }
    }

    private static bool CanFollow(RowLayout previous, RowLayout next) =>
        !previous.ByResource && !next.ByResource && ReferenceEquals(previous.Snapshot.Index.Tasks.Numbers, next.Snapshot.Index.Tasks.Numbers);

    private static int IndexIn(RowLayout next, RowLayout previous, int index)
    {
        var row = previous[index];
        if (row == RowLayout.TotalRow)
        {
            return (next.Count > 0) && (next[0] == RowLayout.TotalRow) ? 0 : -1;
        }

        if (row == RowLayout.EmptyRow)
        {
            return (next.Count > 0) && (next[^1] == RowLayout.EmptyRow) ? next.Count - 1 : -1;
        }

        if (row == RowLayout.GroupRow)
        {
            return next.IndexOfGroup(previous.GroupAt(index)!.Name);
        }

        var moved = next.Snapshot.RowOf(previous.Snapshot.Index.Rows.SlotAt(row));
        return moved < 0 ? -1 : next.IndexAt(moved);
    }

    private void ChangeAll()
    {
        foreach (var block in items)
        {
            block.ChangeRows();
        }
    }

    private void Change(RowLayout next, int slot, bool sameRows)
    {
        var row = next.Snapshot.RowOf(slot);
        if (row < 0)
        {
            return;
        }

        var index = next.AnchorOf(row);
        BlockAt(index)?.ChangeRows();
        if (!sameRows || (index < 0))
        {
            return;
        }

        foreach (var link in next.Snapshot.IncomingAt(row))
        {
            BlockAt(Math.Min(index, next.AnchorOf(next.Snapshot.RowOf(link.From))))?.ChangeLines();
        }

        foreach (var link in next.Snapshot.OutgoingAt(row))
        {
            BlockAt(Math.Min(index, next.AnchorOf(next.Snapshot.RowOf(link.To))))?.ChangeLines();
        }
    }

    private RowBlock? BlockAt(int index)
    {
        if ((index < first) || (index > last))
        {
            return null;
        }

        foreach (var block in items)
        {
            if (index <= block.Last)
            {
                return block;
            }
        }

        return null;
    }

    private List<RowBlock> Aligned(int start, int end)
    {
        var result = new List<RowBlock>();
        for (var index = start; index <= end; index += Size)
        {
            var count = Math.Min(Size, end - index + 1);
            var used = result.Count;
            if (used >= items.Count)
            {
                result.Add(new RowBlock(nextKey++, index, count));
                continue;
            }

            var block = items[used];
            (block.First, block.Count) = (index, count);
            block.ChangeRows();
            result.Add(block);
        }

        return result;
    }

    private void Follow(Func<int, int> indexOf, int start, int end)
    {
        var places = new List<(int Index, int Block)>();
        for (var i = 0; i < items.Count; i++)
        {
            for (var index = items[i].First; index <= items[i].Last; index++)
            {
                if ((indexOf(index) is var place) && (place >= start) && (place <= end))
                {
                    places.Add((place, i));
                }
            }
        }

        places = Rising(places);
        var result = new List<RowBlock>(items.Count + 1);
        var next = start;
        for (var i = 0; i < places.Count;)
        {
            var block = items[places[i].Block];
            var from = places[i].Index;
            var kept = i;
            while ((i < places.Count) && (places[i].Block == places[kept].Block))
            {
                i++;
            }

            kept = i - kept;
            if ((result.Count == 0) && (from - start >= Smallest))
            {
                Fill(result, start, from - 1);
                next = from;
            }

            var to = i < places.Count ? places[i].Index - 1 : end - places[i - 1].Index >= Smallest ? places[i - 1].Index : end;
            if ((kept != block.Count) || (to - next + 1 != kept))
            {
                block.ChangeRows();
            }

            (block.First, block.Count) = (next, to - next + 1);
            result.Add(block);
            if (block.Count > 2 * Size)
            {
                block.Count = Size;
                Fill(result, next + Size, to);
            }

            next = to + 1;
        }

        Fill(result, next, end);
        items = result;
    }

    private void Fill(List<RowBlock> result, int start, int end)
    {
        while (start <= end)
        {
            var rest = end - start + 1;
            var count = rest < Size + Smallest ? rest : Size;
            result.Add(new RowBlock(nextKey++, start, count));
            start += count;
        }
    }

    private static List<(int Index, int Block)> Rising(List<(int Index, int Block)> places)
    {
        var tails = new List<int>();
        var before = new int[places.Count];
        for (var i = 0; i < places.Count; i++)
        {
            var low = 0;
            var high = tails.Count;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (places[tails[middle]].Index < places[i].Index)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            before[i] = low > 0 ? tails[low - 1] : -1;
            if (low == tails.Count)
            {
                tails.Add(i);
            }
            else
            {
                tails[low] = i;
            }
        }

        if (tails.Count == places.Count)
        {
            return places;
        }

        var result = new (int Index, int Block)[tails.Count];
        for (var (i, at) = (tails.Count - 1, tails.Count > 0 ? tails[^1] : -1); at >= 0; at = before[at])
        {
            result[i--] = places[at];
        }

        return [.. result];
    }
}
