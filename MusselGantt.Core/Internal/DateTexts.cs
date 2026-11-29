namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

internal static class DateTexts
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

    public static string WeekdayInitial(DayOfWeek day, CultureInfo culture)
    {
        var name = culture.DateTimeFormat.GetShortestDayName(day);
        return name.Length == 0 ? string.Empty : StringInfo.GetNextTextElement(name);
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

    private enum TokenKind
    {
        Field,
        Literal,
        Separator
    }

    private readonly record struct Token(TokenKind Kind, string Text);
}
