namespace MusselGantt;

using System.Buffers;
using System.Text;

public sealed record GanttEra(string Name, string ShortName, string Initial, DateOnly Start)
{
    public int FirstYear { get; init; } = 1;
}

public sealed class GanttCharacterMap
{
    private readonly Dictionary<string, string> characters = new(StringComparer.Ordinal);

    private readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> lookup;

    private readonly SearchValues<char> firstCharacters;

    public GanttCharacterMap(string from, string to)
    {
        var sources = Expand(from);
        var targets = Expand(to);
        if ((targets.Count != 1) && (sources.Count != targets.Count))
        {
            throw new ArgumentException($"The map '{from}' has {sources.Count} characters for {targets.Count}.", nameof(to));
        }

        for (var i = 0; i < sources.Count; i++)
        {
            characters[Char.ConvertFromUtf32(sources[i])] = Char.ConvertFromUtf32(targets[targets.Count == 1 ? 0 : i]);
        }

        lookup = characters.GetAlternateLookup<ReadOnlySpan<char>>();
        firstCharacters = SearchValues.Create(String.Concat(characters.Keys.Select(static x => x[0]).Distinct()));
    }

    internal string Convert(string text)
    {
        var rest = text.AsSpan();
        if (!rest.ContainsAny(firstCharacters))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        while (true)
        {
            var at = rest.IndexOfAny(firstCharacters);
            if (at < 0)
            {
                return builder.Append(rest).ToString();
            }

            builder.Append(rest[..at]);
            rest = rest[at..];
            var size = (rest.Length > 1) && Char.IsHighSurrogate(rest[0]) ? 2 : 1;
            if (lookup.TryGetValue(rest[..size], out var value))
            {
                builder.Append(value);
            }
            else
            {
                builder.Append(rest[..size]);
            }

            rest = rest[size..];
        }
    }

    private static List<int> Expand(string characters)
    {
        var codes = characters.EnumerateRunes().Select(static x => x.Value).ToArray();
        var result = new List<int>(codes.Length);
        for (var i = 0; i < codes.Length; i++)
        {
            if ((i + 2 < codes.Length) && (codes[i + 1] == '-'))
            {
                if (codes[i + 2] < codes[i])
                {
                    throw new ArgumentException($"The range '{Char.ConvertFromUtf32(codes[i])}-{Char.ConvertFromUtf32(codes[i + 2])}' is reversed.", nameof(characters));
                }

                for (var code = codes[i]; code <= codes[i + 2]; code++)
                {
                    result.Add(code);
                }

                i += 2;
            }
            else
            {
                result.Add(codes[i]);
            }
        }

        return result;
    }
}
