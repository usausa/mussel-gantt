namespace MusselGantt.Internal;

internal sealed class ResourceNames
{
    private readonly GanttLanguage language;

    private readonly Dictionary<string, string> ids = new(StringComparer.Ordinal);

    private readonly int separators;

    public ResourceNames(GanttSnapshot snapshot, GanttLanguage language)
    {
        this.language = language;
        foreach (var resource in snapshot.Resources)
        {
            var key = Key(resource.Name);
            if (ids.TryAdd(key, resource.Id))
            {
                separators = Math.Max(separators, CountSeparators(key));
            }
        }
    }

    public string? Find(string name) => ids.GetValueOrDefault(Key(name));

    public void Add(string name, string id) => ids[Key(name)] = id;

    public List<(string Name, string? Units)> Split(string text)
    {
        var items = new List<(string Name, string? Units)>();
        var start = 0;
        while (start < text.Length)
        {
            var (end, next) = NextSeparator(text, start);
            var item = SplitUnits(text[start..end].Trim());
            var resume = next;
            for (var i = 0; (i < separators) && (next <= text.Length); i++)
            {
                (end, next) = NextSeparator(text, next);
                var longer = SplitUnits(text[start..end].Trim());
                if (Find(longer.Name) is not null)
                {
                    item = longer;
                    resume = next;
                }
            }

            if (item.Name.Length > 0)
            {
                items.Add(item);
            }

            start = resume;
        }

        return items;
    }

    private static string Key(string name) => TextReading.ToHalfwidth(name).Trim().ToUpperInvariant();

    private int CountSeparators(string text)
    {
        var count = 0;
        for (var (end, next) = NextSeparator(text, 0); end < text.Length; (end, next) = NextSeparator(text, next))
        {
            count++;
        }

        return count;
    }

    private (int End, int Next) NextSeparator(string text, int start)
    {
        var end = text.Length;
        var length = 1;
        foreach (var separator in language.ListSeparators)
        {
            if ((separator.Length > 0) && (text.IndexOf(separator, start, StringComparison.Ordinal) is >= 0 and var index) && (index < end))
            {
                end = index;
                length = separator.Length;
            }
        }

        return (end, end + length);
    }

    private (string Name, string? Units) SplitUnits(string item)
    {
        var open = item.AsSpan().LastIndexOfAny('[', '［');
        return (open > 0) && (item[^1] is ']' or '］') && (Find(item) is null) ? (item[..open].TrimEnd(), item[(open + 1)..^1]) : (item, null);
    }
}
