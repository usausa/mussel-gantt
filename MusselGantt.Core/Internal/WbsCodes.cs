namespace MusselGantt.Internal;

using System.Globalization;

internal static class WbsCodes
{
    private const int LongestCode = 9;

    private const int LetterCount = 26;

    private static readonly GanttWbsLevel Plain = new();

    public static string CodeOf(SnapshotIndex index, GanttWbsFormat format, int slot)
    {
        var code = string.Empty;
        for (var current = slot; current != TaskTable.Root; current = index.Tasks[current].Parent)
        {
            var node = index.Tasks[current];
            var part = PartOf(LevelOf(format, node.Level), index.PositionOf(current));
            code = String.Concat(node.Level > 0 ? LevelOf(format, node.Level - 1).Separator : format.Prefix, part, code);
        }

        return code;
    }

    public static int Find(SnapshotIndex index, GanttWbsFormat format, string code) =>
        code.StartsWith(format.Prefix, StringComparison.OrdinalIgnoreCase) ? FindUnder(index, format, TaskTable.Root, 0, code.AsSpan(format.Prefix.Length)) : -1;

    public static GanttWbsFormat Convert(GanttWbsFormat format, Func<string, string> convert) =>
        new() { Prefix = convert(format.Prefix), Levels = [.. format.Levels.Select(x => x with { Separator = convert(x.Separator) })] };

    private static GanttWbsLevel LevelOf(GanttWbsFormat format, int level) => format.Levels.Count == 0 ? Plain : format.Levels[Math.Min(level, format.Levels.Count - 1)];

    private static int FindUnder(SnapshotIndex index, GanttWbsFormat format, int parent, int depth, ReadOnlySpan<char> code)
    {
        var level = LevelOf(format, depth);
        var children = index.Tasks[parent].Children;
        for (var length = Math.Min(code.Length, LongestCode); length > 0; length--)
        {
            var part = code[..length];
            var position = PositionOf(level, part);
            if ((position < 1) || (position > children.Count) || !part.Equals(PartOf(level, position), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var slot = children[position - 1];
            var rest = code[length..];
            if (rest.IsEmpty)
            {
                return slot;
            }

            if (rest.StartsWith(level.Separator, StringComparison.OrdinalIgnoreCase) && (FindUnder(index, format, slot, depth + 1, rest[level.Separator.Length..]) is >= 0 and var found))
            {
                return found;
            }
        }

        return -1;
    }

    private static string PartOf(GanttWbsLevel level, int position)
    {
        var length = Math.Clamp(level.Length, 0, LongestCode);
        if (level.Characters == GanttWbsCharacters.Numbers)
        {
            return position.ToString(CultureInfo.InvariantCulture).PadLeft(length, '0');
        }

        var first = level.Characters == GanttWbsCharacters.UppercaseLetters ? 'A' : 'a';
        Span<char> letters = stackalloc char[LongestCode];
        var start = letters.Length;
        if (length > 1)
        {
            for (var rest = position - 1; (rest > 0) || (letters.Length - start < length); rest /= LetterCount)
            {
                letters[--start] = (char)(first + (rest % LetterCount));
            }
        }
        else
        {
            for (var rest = position; rest > 0; rest = (rest - 1) / LetterCount)
            {
                letters[--start] = (char)(first + ((rest - 1) % LetterCount));
            }
        }

        return new string(letters[start..]);
    }

    private static int PositionOf(GanttWbsLevel level, ReadOnlySpan<char> part)
    {
        if (level.Characters == GanttWbsCharacters.Numbers)
        {
            return Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
        }

        var value = 0L;
        foreach (var letter in part)
        {
            value = (value * LetterCount) + (letter | 0x20) - 'a' + (level.Length > 1 ? 0 : 1);
        }

        return (int)Math.Min(value + (level.Length > 1 ? 1 : 0), Int32.MaxValue);
    }
}
