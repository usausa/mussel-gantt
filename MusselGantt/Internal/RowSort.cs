namespace MusselGantt.Internal;

using System.Globalization;

internal sealed class RowSort(Dictionary<string, int> ranks)
{
    public static RowSort Of(GanttSnapshot snapshot, Func<int, IComparable?> valueOf, bool descending, CompareInfo compare)
    {
        var values = new IComparable?[snapshot.Tasks.Length];
        var rows = new int[values.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            values[row] = valueOf(row) is { } value and not string { Length: 0 } ? value : null;
            rows[row] = row;
        }

        Array.Sort(rows, Compare);
        var ranks = new Dictionary<string, int>(rows.Length, StringComparer.Ordinal);
        for (var i = 0; i < rows.Length; i++)
        {
            ranks[snapshot.Tasks[rows[i]].Id] = i;
        }

        return new RowSort(ranks);

        int Compare(int x, int y)
        {
            var (a, b) = (values[x], values[y]);
            var order = (a is null) || (b is null) ? (a is null).CompareTo(b is null) : (descending ? -1 : 1) * ((a is string text) && (b is string other) ? compare.Compare(text, other) : a.CompareTo(b));
            return order != 0 ? order : x.CompareTo(y);
        }
    }

    public RowSort Rename(Func<string, string> map) => new(ranks.ToDictionary(x => map(x.Key), static x => x.Value, StringComparer.Ordinal));

    public int[] Order(GanttSnapshot snapshot, IReadOnlyList<int> rows, bool nested)
    {
        var keys = new long[rows.Count];
        var following = new Dictionary<int, int>();
        for (var i = keys.Length - 1; i >= 0; i--)
        {
            var parent = nested ? snapshot.ParentAt(rows[i]) : -1;
            var place = following.GetValueOrDefault(parent, Int32.MaxValue);
            if (ranks.TryGetValue(snapshot.Tasks[rows[i]].Id, out var rank))
            {
                following[parent] = 2 * rank;
                place = (2 * rank) + 1;
            }

            keys[i] = ((long)place << 32) | (uint)i;
        }

        Array.Sort(keys);
        return Array.ConvertAll(keys, static x => (int)x);
    }
}
