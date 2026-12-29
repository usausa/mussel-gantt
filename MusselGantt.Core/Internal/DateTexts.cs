namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

internal enum DateOrder
{
    YearMonthDay,
    MonthDayYear,
    DayMonthYear
}

internal static partial class DateTexts
{
    public static CultureInfo Gregorian(CultureInfo culture)
    {
        if (culture.DateTimeFormat.Calendar is GregorianCalendar)
        {
            return culture;
        }

        var calendar = culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() ?? new GregorianCalendar();
        var clone = (CultureInfo)culture.Clone();
        clone.DateTimeFormat.Calendar = calendar;
        return clone;
    }

    public static string MonthDayPattern(CultureInfo culture)
    {
        var tokens = Tokenize(culture.DateTimeFormat.ShortDatePattern);
        var year = tokens.FindIndex(static x => (x.Kind == TokenKind.Field) && (x.Text[0] is 'y' or 'g'));
        while (year >= 0)
        {
            var end = year + 1;
            while ((end < tokens.Count) && (tokens[end].Kind == TokenKind.Literal))
            {
                end++;
            }

            var start = year;
            if ((end == tokens.Count) || ((end < tokens.Count) && (tokens[end].Kind != TokenKind.Separator) && (year > 0)))
            {
                while ((start > 0) && (tokens[start - 1].Kind == TokenKind.Separator))
                {
                    start--;
                }
            }
            else
            {
                while ((end < tokens.Count) && (tokens[end].Kind == TokenKind.Separator))
                {
                    end++;
                }

                if ((end < tokens.Count) && (tokens[end].Kind == TokenKind.Literal) && !tokens.Skip(end).Any(static x => x.Kind == TokenKind.Field))
                {
                    end = tokens.Count;
                    while ((start > 0) && (tokens[start - 1].Kind == TokenKind.Separator))
                    {
                        start--;
                    }
                }
            }

            tokens.RemoveRange(start, end - start);
            year = tokens.FindIndex(static x => (x.Kind == TokenKind.Field) && (x.Text[0] is 'y' or 'g'));
        }

        var hasMonth = tokens.Exists(static x => (x.Kind == TokenKind.Field) && (x.Text[0] == 'M'));
        var hasDay = tokens.Exists(static x => (x.Kind == TokenKind.Field) && (x.Text[0] == 'd'));
        if (!hasMonth || !hasDay)
        {
            return "M/d";
        }

        var builder = new StringBuilder();
        foreach (var token in tokens)
        {
            builder.Append(token.Text);
        }

        return builder.ToString().Trim();
    }

    public static string[] WeekdayInitials(CultureInfo culture)
    {
        var names = culture.DateTimeFormat.ShortestDayNames;
        var start = GetSharedLength(names);
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = StringInfo.GetNextTextElement(names[i], start);
        }

        return names;
    }

    private static int GetSharedLength(string[] names)
    {
        var first = names[0];
        var length = 0;
        while (length < first.Length)
        {
            var next = length + StringInfo.GetNextTextElementLength(first, length);
            foreach (var name in names)
            {
                if ((name.Length <= next) || (String.CompareOrdinal(name, length, first, length, next - length) != 0))
                {
                    return length;
                }
            }

            length = next;
        }

        return length;
    }

    public static DateOrder OrderOf(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortDatePattern;
        var (y, m, d) = (pattern.IndexOf('y', StringComparison.Ordinal), pattern.IndexOf('M', StringComparison.Ordinal), pattern.IndexOf('d', StringComparison.Ordinal));
        if ((y >= 0) && ((m < 0) || (y < m)) && ((d < 0) || (y < d)))
        {
            return DateOrder.YearMonthDay;
        }

        return (d >= 0) && (m >= 0) && (d < m) ? DateOrder.DayMonthYear : DateOrder.MonthDayYear;
    }

    public static string EditFormat(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortDatePattern;
        if (NumericDatePattern().IsMatch(pattern))
        {
            return YearDigits().Replace(pattern, "yyyy").Replace("/", "'/'", StringComparison.Ordinal);
        }

        return OrderOf(culture) switch
        {
            DateOrder.DayMonthYear => "dd'/'MM'/'yyyy",
            DateOrder.MonthDayYear => "MM'/'dd'/'yyyy",
            _ => "yyyy'/'MM'/'dd"
        };
    }

    private static List<Token> Tokenize(string pattern)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c is '\'' or '"')
            {
                var close = pattern.AsSpan(i + 1).IndexOf(c);
                var end = close < 0 ? pattern.Length : i + 2 + close;
                tokens.Add(new Token(TokenKind.Literal, pattern[i..end]));
                i = end;
            }
            else if (c == '\\')
            {
                var end = Math.Min(pattern.Length, i + 2);
                tokens.Add(new Token(TokenKind.Literal, pattern[i..end]));
                i = end;
            }
            else if (Char.IsAsciiLetter(c))
            {
                var end = i + 1;
                while ((end < pattern.Length) && (pattern[end] == c))
                {
                    end++;
                }

                tokens.Add(new Token(TokenKind.Field, pattern[i..end]));
                i = end;
            }
            else
            {
                tokens.Add(new Token(TokenKind.Separator, pattern[i..(i + 1)]));
                i++;
            }
        }

        return tokens;
    }

    [GeneratedRegex("^(?=[^y]*y)(?=[^M]*M)(?=[^d]*d)[yMd/.-]+$")]
    private static partial Regex NumericDatePattern();

    [GeneratedRegex("y+")]
    private static partial Regex YearDigits();

    private enum TokenKind
    {
        Field,
        Literal,
        Separator
    }

    private readonly record struct Token(TokenKind Kind, string Text);
}
