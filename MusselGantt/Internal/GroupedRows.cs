namespace MusselGantt.Internal;

internal sealed record RowGroup(string Name, int Index, int[] Rows);

internal sealed class GroupedRows : IRowOrder
{
    private readonly List<int> rows = [];

    private readonly List<RowGroup> owners = [];

    private readonly Dictionary<string, RowGroup> groups = new(StringComparer.Ordinal);

    private readonly int[] anchors;

    private readonly int offset;

    private readonly bool empty;

    public GroupedRows(GanttSnapshot snapshot, RowOptions options, RowGroups names)
    {
        offset = options.Total ? 1 : 0;
        empty = options.Empty;
        anchors = new int[snapshot.Tasks.Length];
        Array.Fill(anchors, -1);
        var members = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var row = 0; row < anchors.Length; row++)
        {
            if (snapshot.SizeAt(row) > 1)
            {
                continue;
            }

            var task = snapshot.Tasks[row];
            var name = names.NameOf(task);
            if (options.Filtered?.Contains(task.Id) == true)
            {
                FilteredCount++;
                continue;
            }

            if (!members.TryGetValue(name, out var list))
            {
                list = [];
                members[name] = list;
            }

            list.Add(row);
        }

        foreach (var name in names.Names)
        {
            if (members.TryGetValue(name, out var list))
            {
                Add(name, options.Sort is { } sort ? [.. sort.Order(snapshot, list, false).Select(x => list[x])] : [.. list], options.Collapsed.Contains(name));
            }
        }
    }

    public int Count => offset + rows.Count + (empty ? 1 : 0);

    public int FilteredCount { get; }

    public IEnumerable<string> Names => groups.Keys;

    public int this[int index]
    {
        get
        {
            var position = index - offset;
            return position < 0 ? RowLayout.TotalRow : position < rows.Count ? rows[position] : RowLayout.EmptyRow;
        }
    }

    public int AnchorOf(int taskRow) => anchors[taskRow];

    public bool HasUnfiltered(int first, int end) => false;

    public RowGroup? GroupAt(int index) => (index >= offset) && (index - offset < owners.Count) ? owners[index - offset] : null;

    public RowGroup? Find(string name) => groups.GetValueOrDefault(name);

    private void Add(string name, int[] members, bool collapsed)
    {
        var group = new RowGroup(name, offset + rows.Count, members);
        groups[name] = group;
        rows.Add(RowLayout.GroupRow);
        owners.Add(group);
        foreach (var row in members)
        {
            anchors[row] = collapsed ? group.Index : offset + rows.Count;
            if (!collapsed)
            {
                rows.Add(row);
                owners.Add(group);
            }
        }
    }
}
