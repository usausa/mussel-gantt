namespace MusselGantt.Internal;

using System.Diagnostics.CodeAnalysis;

internal readonly record struct TaskInputs(TaskNode Node, RowTable? Rows, GanttTaskColor Color, GanttTaskPermissions Permissions, string? Classes, string? Tooltip, CriticalState Critical, string? Reasons = null);

internal sealed class KeptContents<TKey, TInputs, TContent>(IEqualityComparer<TKey>? comparer = null)
    where TKey : notnull
    where TInputs : struct, IEquatable<TInputs>
    where TContent : class
{
    private const int Limit = 1024;

    private Dictionary<TKey, Item> items = new(comparer);

    private Dictionary<TKey, Item> previous = new(comparer);

    private object? version;

    private object? options;

    public object Stamp { get; private set; } = new();

    public object Latest { get; private set; } = new();

    public bool Begin(object nextVersion, object nextOptions)
    {
        var sameOptions = Equals(options, nextOptions);
        if (sameOptions && ReferenceEquals(version, nextVersion))
        {
            return false;
        }

        version = nextVersion;
        options = nextOptions;
        Latest = new object();
        if (!sameOptions)
        {
            Stamp = new object();
        }

        if (items.Count > Limit)
        {
            (items, previous) = (previous, items);
            items.Clear();
        }

        return true;
    }

    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TContent content)
    {
        var item = Find(key);
        content = (item is not null) && ReferenceEquals(item.Version, version) && ReferenceEquals(item.Stamp, Stamp) ? item.Content : null;
        return content is not null;
    }

    public bool TryKeep(TKey key, TInputs inputs, [MaybeNullWhen(false)] out TContent content)
    {
        if ((Find(key) is not { } item) || !ReferenceEquals(item.Stamp, Stamp) || !item.Inputs.Equals(inputs))
        {
            content = null;
            return false;
        }

        item.Version = version;
        content = item.Content;
        return true;
    }

    public TContent Add(TKey key, TInputs inputs, TContent content)
    {
        var item = Find(key);
        if (item is null)
        {
            item = new Item { Content = content };
            items[key] = item;
        }
        else if (!item.Content.Equals(content))
        {
            item.Content = content;
        }

        item.Inputs = inputs;
        item.Version = version;
        item.Stamp = Stamp;
        return item.Content;
    }

    private Item? Find(TKey key)
    {
        if (items.TryGetValue(key, out var item))
        {
            return item;
        }

        if ((previous.Count == 0) || !previous.Remove(key, out item))
        {
            return null;
        }

        items.Add(key, item);
        return item;
    }

    private sealed class Item
    {
        public TInputs Inputs { get; set; }

        public required TContent Content { get; set; }

        public object? Version { get; set; }

        public object? Stamp { get; set; }
    }
}
