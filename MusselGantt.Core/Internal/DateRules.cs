namespace MusselGantt.Internal;

using System.Text;
using System.Text.RegularExpressions;

internal sealed partial class DateRules
{
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(200);

    private readonly GanttEra[] eras;

    private readonly string? firstYear;

    private readonly Regex[] forms;

    public DateRules(IEnumerable<GanttEra> eras, string? firstYear, IEnumerable<string> forms)
    {
        this.eras = [.. eras];
        this.firstYear = firstYear;
        this.forms = [.. forms.Select(Pattern).OfType<string>().Select(static x => new Regex(x, RegexOptions.CultureInvariant, PatternTimeout))];
    }

    public static DateRules None { get; } = new([], null, []);

    public bool? TryRead(string text, DateOnly reference, out DateOnly date)
    {
        date = default;
        if (Match(text) is not { } match)
        {
            return null;
        }

        var month = TextReading.Number(match.Groups["month"].ValueSpan);
        var day = TextReading.Number(match.Groups["day"].ValueSpan);
        if (match.Groups["eraYear"] is not { Success: true } eraYear)
        {
            return TextReading.TryCreateDate(match.Groups["year"].ValueSpan, month, day, reference, out date);
        }

        var era = FindEra(match);
        var year = eraYear.ValueSpan.SequenceEqual(firstYear) ? era.FirstYear : TextReading.Number(eraYear.ValueSpan);
        return (year >= era.FirstYear) && TextReading.TryCreateDate(era.Start.Year + year - era.FirstYear, month, day, out date) && (date >= era.Start);
    }

    private static string Alternatives(IEnumerable<string> items) =>
        String.Join('|', items.Where(static x => x.Length > 0).OrderByDescending(static x => x.Length).Select(Literal));

    private static string EitherCase(string text) =>
        String.Concat(text.Select(static c => Char.IsAsciiLetter(c) ? $"[{Char.ToUpperInvariant(c)}{Char.ToLowerInvariant(c)}]" : Literal(c.ToString())));

    private static string Literal(string text) => SpecialCharacter().Replace(text, static x => $"\\{x.Value}");

    [GeneratedRegex(@"[.*+?^${}()|\[\]\\/-]")]
    private static partial Regex SpecialCharacter();

    private Match? Match(string text)
    {
        foreach (var form in forms)
        {
            var match = form.Match(text);
            if (match.Success)
            {
                return match;
            }
        }

        return null;
    }

    private GanttEra FindEra(Match match)
    {
        var (name, shortName, initial) = (match.Groups["era"], match.Groups["short"], match.Groups["initial"]);
        foreach (var era in eras)
        {
            if ((name.Success && name.ValueSpan.SequenceEqual(era.Name)) ||
                (shortName.Success && shortName.ValueSpan.SequenceEqual(era.ShortName)) ||
                (initial.Success && initial.ValueSpan.Equals(era.Initial, StringComparison.OrdinalIgnoreCase)))
            {
                return era;
            }
        }

        return eras[^1];
    }

    private string? Pattern(string form)
    {
        var builder = new StringBuilder("^");
        var fields = new HashSet<char>();
        var i = 0;
        while (i < form.Length)
        {
            var c = form[i];
            if (c is '\'' or '"')
            {
                var close = form.AsSpan(i + 1).IndexOf(c);
                var end = close < 0 ? form.Length : i + 1 + close;
                builder.Append(Literal(form[(i + 1)..end]));
                i = end + 1;
                continue;
            }

            if ((c == '\\') && (i + 1 < form.Length))
            {
                builder.Append(Literal(form[(i + 1)..(i + 2)]));
                i += 2;
                continue;
            }

            var count = 1;
            while ((i + count < form.Length) && (form[i + count] == c))
            {
                count++;
            }

            i += count;
            if ((c is 'g' or 'e' or 'y' or 'M' or 'd') && !fields.Add(c))
            {
                return null;
            }

            var part = Part(c, count);
            if (part.Length == 0)
            {
                return null;
            }

            builder.Append(part);
        }

        var hasDate = fields.Contains('M') && fields.Contains('d');
        var hasYears = !fields.Contains('y') || !fields.Contains('e');
        var hasEraYear = !fields.Contains('g') || fields.Contains('e');
        return hasDate && hasYears && hasEraYear ? builder.Append('$').ToString() : null;
    }

    private string Part(char symbol, int count)
    {
        switch (symbol)
        {
            case 'g':
                var names = count >= 3
                    ? Alternatives(eras.Select(static x => x.Name))
                    : count == 2
                        ? Alternatives(eras.Select(static x => x.ShortName))
                        : String.Join('|', eras.Where(static x => x.Initial.Length > 0).Select(static x => EitherCase(x.Initial)));
                return names.Length == 0 ? string.Empty : $"(?<{(count >= 3 ? "era" : count == 2 ? "short" : "initial")}>{names})";
            case 'e':
                var first = firstYear is { Length: > 0 } text ? $"{Literal(text)}|" : string.Empty;
                return eras.Length == 0 ? string.Empty : $"(?<eraYear>{first}[0-9]{{1,{Math.Max(count, 2)}}})";
            case 'y':
                return count == 2 ? "(?<year>[0-9]{2})" : "(?<year>[0-9]{4})";
            case 'M':
                return count >= 3 ? string.Empty : "(?<month>[0-9]{1,2})";
            case 'd':
                return count >= 3 ? string.Empty : "(?<day>[0-9]{1,2})";
            case '/':
                return String.Concat(Enumerable.Repeat("[/.-]", count));
            case ' ':
                return " *";
            default:
                return Literal(new string(symbol, count));
        }
    }
}
