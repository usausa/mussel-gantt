namespace MusselGantt.Internal;

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class TextReading
{
    private static readonly SearchValues<char> WidthCharacters = SearchValues.Create(
        String.Concat(Enumerable.Range(0xFF01, 0xFF5E - 0xFF01 + 1).Select(static x => (char)x)) + "\u3000\u2212\u200E\u200F\u061C" +
        String.Concat(Enumerable.Range(0x80, 0xFF01 - 0x80).Select(static x => (char)x).Where(Char.IsDigit)));

    private static readonly char[] TrimCharacters =
    [
        '\t', '\n', '\v', '\f', '\r', ' ', '\u0085', '\u00A0', '\u1680', '\u2000', '\u2001', '\u2002', '\u2003', '\u2004', '\u2005',
        '\u2006', '\u2007', '\u2008', '\u2009', '\u200A', '\u2028', '\u2029', '\u202F', '\u205F', '\u3000', '\uFEFF'
    ];

    public static string ToHalfwidth(string text)
    {
        var first = text.AsSpan().IndexOfAny(WidthCharacters);
        if (first < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        builder.Append(text, 0, first);
        foreach (var c in text.AsSpan(first))
        {
            switch (c)
            {
                case >= '\uFF01' and <= '\uFF5E':
                    builder.Append((char)(c - 0xFEE0));
                    break;
                case '\u3000':
                    builder.Append(' ');
                    break;
                case '\u2212':
                    builder.Append('-');
                    break;
                case '\u200E' or '\u200F' or '\u061C':
                    break;
                case > '\u007F' when Char.IsDigit(c):
                    builder.Append((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)));
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        return builder.ToString();
    }

    public static string Normalize(string text, GanttLanguage language) => Convert(text, language).Trim(TrimCharacters);

    public static GanttWbsFormat Normalize(GanttWbsFormat format, GanttLanguage language) =>
        new() { Prefix = Convert(format.Prefix, language).TrimStart(TrimCharacters), Levels = [.. format.Levels.Select(x => x with { Separator = Convert(x.Separator, language) })] };

    private static string Convert(string text, GanttLanguage language)
    {
        var width = ToHalfwidth(text);
        return language.Readings?.Convert(width) ?? width;
    }

    public static string NormalizeDate(string text, GanttLanguage language)
    {
        var value = Normalize(text, language);
        return language.DateReadings?.Convert(value) ?? value;
    }

    public static bool TryReadDate(string text, GanttLanguage language, DateOnly reference, out DateOnly date)
    {
        if (language.Dates.TryRead(text, reference, out date) is { } read)
        {
            return read;
        }

        return TrySplitDate(text, language.DateOrder, out var year, out var month, out var day) &&
            TryCreateDate(year, Number(month), Number(day), reference, out date);
    }

    public static bool TryCreateDate(ReadOnlySpan<char> year, int month, int day, DateOnly reference, out DateOnly date)
    {
        if (year.IsEmpty)
        {
            var nearest = NearestYear(month, day, reference);
            date = nearest.GetValueOrDefault();
            return nearest.HasValue;
        }

        var number = Number(year);
        return TryCreateDate(year.Length == 2 ? FullYear(number) : number, month, day, out date);
    }

    public static bool TryCreateDate(int year, int month, int day, out DateOnly date)
    {
        date = default;
        if ((year is < 1 or > 9999) || (month is < 1 or > 12) || (day < 1) || (day > DateTime.DaysInMonth(year, month)))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    public static DateOnly? NearestYear(int month, int day, DateOnly reference)
    {
        DateOnly? best = null;
        for (var year = reference.Year - 1; year <= reference.Year + 1; year++)
        {
            if (TryCreateDate(year, month, day, out var candidate) &&
                ((best is not { } chosen) || (Math.Abs(candidate.DayNumber - reference.DayNumber) < Math.Abs(chosen.DayNumber - reference.DayNumber))))
            {
                best = candidate;
            }
        }

        return best;
    }

    public static int Number(ReadOnlySpan<char> text) => Int32.Parse(text, provider: CultureInfo.InvariantCulture);

    private static int FullYear(int year) => year < 30 ? 2000 + year : 1900 + year;

    private static bool TrySplitDate(string text, DateOrder order, out ReadOnlySpan<char> year, out ReadOnlySpan<char> month, out ReadOnlySpan<char> day)
    {
        year = month = day = default;
        text = text.Replace(". ", ".", StringComparison.Ordinal).TrimEnd('.').Trim(TrimCharacters);
        if (YearFirstDateText().Match(text) is { Success: true } iso)
        {
            year = iso.Groups[1].ValueSpan;
            month = iso.Groups[2].ValueSpan;
            day = iso.Groups[3].ValueSpan;
            return true;
        }

        var full = order == DateOrder.YearMonthDay ? ShortYearFirstDateText().Match(text) : YearLastDateText().Match(text);
        if (full.Success)
        {
            var (y, m, d) = order switch
            {
                DateOrder.YearMonthDay => (full.Groups[1], full.Groups[2], full.Groups[3]),
                DateOrder.MonthDayYear => (full.Groups[3], full.Groups[1], full.Groups[2]),
                _ => (full.Groups[3], full.Groups[2], full.Groups[1])
            };
            year = y.ValueSpan;
            month = m.ValueSpan;
            day = d.ValueSpan;
            return true;
        }

        if (YearlessDateText().Match(text) is { Success: true } yearless)
        {
            var dayFirst = order == DateOrder.DayMonthYear;
            month = yearless.Groups[dayFirst ? 2 : 1].ValueSpan;
            day = yearless.Groups[dayFirst ? 1 : 2].ValueSpan;
            return true;
        }

        if (DigitsDateText().IsMatch(text))
        {
            var digits = text.AsSpan();
            var yearFirst = order == DateOrder.YearMonthDay;
            var dayFirst = order == DateOrder.DayMonthYear;
            year = yearFirst ? digits[..^4] : digits[4..];
            var back = yearFirst ? digits[^4..] : digits[..4];
            month = dayFirst ? back[2..] : back[..2];
            day = dayFirst ? back[..2] : back[2..];
            return true;
        }

        return false;
    }

    [GeneratedRegex("^([0-9]{4})[/.-]([0-9]{1,2})[/.-]([0-9]{1,2})$")]
    private static partial Regex YearFirstDateText();

    [GeneratedRegex("^([0-9]{2})[/.-]([0-9]{1,2})[/.-]([0-9]{1,2})$")]
    private static partial Regex ShortYearFirstDateText();

    [GeneratedRegex("^([0-9]{1,2})[/.-]([0-9]{1,2})[/.-]([0-9]{2}|[0-9]{4})$")]
    private static partial Regex YearLastDateText();

    [GeneratedRegex("^([0-9]{1,2})[/.-]([0-9]{1,2})$")]
    private static partial Regex YearlessDateText();

    [GeneratedRegex("^(?:[0-9]{4}|[0-9]{6}|[0-9]{8})$")]
    private static partial Regex DigitsDateText();
}
