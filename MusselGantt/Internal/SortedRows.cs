namespace MusselGantt.Internal;

internal sealed class SortedRows : IRowOrder
{
    private readonly TaskRows rows;

    private readonly int[] order;

    private readonly int[] places;

    public SortedRows(GanttSnapshot snapshot, RowOptions options, RowSort sort)
    {
        rows = new TaskRows(snapshot, options);
        order = new int[rows.Count];
        places = new int[rows.Count];
        var offset = options.Total ? 1 : 0;
        var shown = new int[rows.Count - offset - (options.Empty ? 1 : 0)];
        for (var i = 0; i < shown.Length; i++)
        {
            shown[i] = rows[offset + i];
        }

        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        Arrange(snapshot, shown, sort.Order(snapshot, shown, true), offset);
        for (var i = 0; i < order.Length; i++)
        {
            places[order[i]] = i;
        }
    }

    public int Count => rows.Count;

    public int FilteredCount => rows.FilteredCount;

    public int this[int index] => rows[order[index]];

    public int AnchorOf(int taskRow) => rows.AnchorOf(taskRow) is >= 0 and var index ? places[index] : -1;

    public bool HasUnfiltered(int first, int end) => rows.HasUnfiltered(first, end);

    private void Arrange(GanttSnapshot snapshot, int[] shown, int[] sorted, int offset)
    {
        var first = new int[shown.Length + 1];
        var next = new int[shown.Length];
        Array.Fill(first, -1);
        for (var i = sorted.Length - 1; i >= 0; i--)
        {
            var item = sorted[i];
            var parent = snapshot.ParentAt(shown[item]) is >= 0 and var row ? rows.AnchorOf(row) - offset + 1 : 0;
            next[item] = first[parent];
            first[parent] = item;
        }

        var place = offset;
        var open = new Stack<int>();
        for (var item = first[0]; item >= 0;)
        {
            order[place++] = offset + item;
            if (next[item] >= 0)
            {
                open.Push(next[item]);
            }

            item = first[item + 1] >= 0 ? first[item + 1] : open.TryPop(out var waiting) ? waiting : -1;
        }
    }
}
