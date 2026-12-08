namespace MusselGantt.Internal;

using System.Globalization;

internal static class FillSeries
{
    public static int Mod(int position, int count) => ((position % count) + count) % count;

    public static Func<int, decimal?>? Numbers(decimal[] values, bool toggle)
    {
        if ((values.Length >= 2) == toggle)
        {
            return null;
        }

        if (values.Length == 1)
        {
            return position => Line(values[0], 1m, position);
        }

        var (start, step) = Step(values) is { } even ? (values[0], even) : Fit(values);
        return position => Line(start, step, position);
    }

    public static Func<int, string?>? Texts(string[] values, bool toggle)
    {
        if (toggle)
        {
            return null;
        }

        var parts = new Numbered[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            if (!TrySplit(values[i], out parts[i]))
            {
                return null;
            }
        }

        if ((parts.Length >= 2) && Array.TrueForAll(parts, x => String.Equals(x.Prefix, parts[0].Prefix, StringComparison.Ordinal) && String.Equals(x.Suffix, parts[0].Suffix, StringComparison.Ordinal)))
        {
            var numbers = Array.ConvertAll(parts, static x => (decimal)x.Number);
            var (start, step) = Step(numbers) is { } even ? (numbers[0], even) : Fit(numbers);
            return position => Line(start, step, position) is { } number ? Format(parts[0], Math.Round(number, MidpointRounding.AwayFromZero)) : null;
        }

        return position =>
        {
            var index = Mod(position, parts.Length);
            var round = (position - index) / parts.Length;
            return Format(parts[index], (decimal)parts[index].Number + round);
        };
    }

    public static Func<int, DateOnly?>? Days(DateOnly[] values, bool toggle, Func<DateOnly, DateOnly, int> between, Func<DateOnly, long, DateOnly> add)
    {
        if (toggle)
        {
            return null;
        }

        var first = values[0];
        if (values.Length == 1)
        {
            return position => Add(add, first, position);
        }

        var months = MonthIndex(values[1]) - MonthIndex(first);
        var monthly = (months != 0) && Array.TrueForAll(values, x => x.Day == first.Day);
        for (var i = 2; monthly && (i < values.Length); i++)
        {
            monthly = MonthIndex(values[i]) - MonthIndex(values[i - 1]) == months;
        }

        if (monthly)
        {
            return position => AddMonths(first, (long)months * position);
        }

        var offsets = Array.ConvertAll(values, x => (decimal)between(first, x));
        var (start, step) = Step(offsets) is { } even ? (0m, even) : Fit(offsets);
        return position => Line(start, step, position) is { } offset ? Add(add, first, (long)Math.Round(offset, MidpointRounding.AwayFromZero)) : null;
    }

    private static DateOnly? Add(Func<DateOnly, long, DateOnly> add, DateOnly date, long count)
    {
        try
        {
            return add(date, count);
        }
        catch (GanttException)
        {
            return null;
        }
    }

    private static bool TrySplit(string text, out Numbered part)
    {
        part = default;
        var end = text.Length;
        while ((end > 0) && !Char.IsAsciiDigit(text[end - 1]))
        {
            end--;
        }

        var start = end;
        while ((start > 0) && Char.IsAsciiDigit(text[start - 1]))
        {
            start--;
        }

        if ((start == end) || (end - start > 18))
        {
            return false;
        }

        part = new Numbered(text[..start], Int64.Parse(text.AsSpan(start, end - start), CultureInfo.InvariantCulture), end - start, text[end..]);
        return true;
    }

    private static decimal? Step(decimal[] values)
    {
        var step = values[1] - values[0];
        for (var i = 2; i < values.Length; i++)
        {
            if (values[i] - values[i - 1] != step)
            {
                return null;
            }
        }

        return step;
    }

    private static (decimal Start, decimal Step) Fit(decimal[] values)
    {
        var count = values.Length;
        var meanX = (count - 1) / 2m;
        var meanY = values.Average();
        var (sxy, sxx) = (0m, 0m);
        for (var i = 0; i < count; i++)
        {
            var dx = i - meanX;
            sxy += dx * (values[i] - meanY);
            sxx += dx * dx;
        }

        var step = sxy / sxx;
        return (meanY - (step * meanX), step);
    }

    private static decimal? Line(decimal start, decimal step, int position)
    {
        try
        {
            return start + (step * position);
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static int MonthIndex(DateOnly date) => (date.Year * 12) + date.Month - 1;

    private static DateOnly? AddMonths(DateOnly date, long months)
    {
        var index = MonthIndex(date) + months;
        if ((index < 12) || (index >= 10000 * 12))
        {
            return null;
        }

        var (year, month) = ((int)(index / 12), (int)(index % 12) + 1);
        return new DateOnly(year, month, Math.Min(date.Day, DateTime.DaysInMonth(year, month)));
    }

    private static string Format(Numbered part, decimal number) =>
        String.Concat(part.Prefix, Math.Abs(number).ToString(new string('0', part.Width), CultureInfo.InvariantCulture), part.Suffix);

    private readonly record struct Numbered(string Prefix, long Number, int Width, string Suffix);
}
