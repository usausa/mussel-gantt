namespace MusselGantt.Internal;

using System.Text.RegularExpressions;

internal static partial class ColorValues
{
    public static bool IsColor(string value) => ColorPattern().IsMatch(value);

    [GeneratedRegex(@"^(#([0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})|[a-z]+|var\(--[a-z0-9_-]+\)|(rgba?|hsla?|hwb|lab|lch|oklab|oklch|color|color-mix)\([0-9a-z.,% /+-]*\))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();
}
