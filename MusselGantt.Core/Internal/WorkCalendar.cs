namespace MusselGantt.Internal;

using System.Runtime.CompilerServices;

internal sealed class WorkCalendar
{
    private static readonly ConditionalWeakTable<GanttCalendar, WorkCalendar> Cache = new();

    private readonly bool[] working = new bool[7];

    private readonly int perWeek;

    private readonly Dictionary<int, GanttCalendarDay> days = [];

    private readonly int[] changedDays;

    private readonly int[] changeSums;

    private WorkCalendar(GanttCalendar calendar)
    {
        Array.Fill(working, true);
        foreach (var day in calendar.NonWorkingDays)
        {
            if (day is >= DayOfWeek.Sunday and <= DayOfWeek.Saturday)
            {
                working[(int)day] = false;
            }
        }

        perWeek = working.Count(static x => x);
        var changes = new SortedDictionary<int, int>();
        foreach (var entry in calendar.Days)
        {
            var number = entry.Date.DayNumber;
            if (!days.TryAdd(number, entry))
            {
                continue;
            }

            var rule = working[Dates.Weekday(number)];
            var effective = entry.Kind switch
            {
                GanttDayKind.NonWorking => false,
                GanttDayKind.Working => true,
                _ => rule
            };
            if (effective != rule)
            {
                changes[number] = effective ? 1 : -1;
            }
        }

        changedDays = [.. changes.Keys];
        changeSums = new int[changedDays.Length + 1];
        var i = 0;
        foreach (var change in changes.Values)
        {
            changeSums[i + 1] = changeSums[i] + change;
            i++;
        }
    }

    public static WorkCalendar For(GanttCalendar calendar) => Cache.GetValue(calendar, static x => new WorkCalendar(x));

    public bool IsWorking(DateOnly date) => IsWorking(date.DayNumber);

    public GanttCalendarDay? FindDay(DateOnly date) => days.GetValueOrDefault(date.DayNumber);

    public int Count(DateOnly from, DateOnly to) => to < from ? 0 : Count(from.DayNumber, to.DayNumber);

    public int Between(DateOnly from, DateOnly to) =>
        to >= from ? Count(from, to) - (IsWorking(from) ? 1 : 0) : -(Count(to, from) - (IsWorking(to) ? 1 : 0));

    public DateOnly Add(DateOnly date, long count)
    {
        var day = date.DayNumber;
        if (count == 0)
        {
            return IsWorking(day) ? date : Forward(day, 1);
        }

        return count > 0 ? Forward(day, count) : Backward(day, -count);
    }

    public DateOnly FinishOf(DateOnly start, int duration) => IsWorking(start) ? Add(start, duration - 1) : Add(start, duration);

    public DateOnly StartFor(DateOnly finish, int duration) => Add(Add(finish, 0), -(duration - 1));

    private bool IsWorking(int day) =>
        (days.TryGetValue(day, out var entry) && (entry.Kind != GanttDayKind.Default)) ? entry.Kind == GanttDayKind.Working : working[Dates.Weekday(day)];

    private int Count(int from, int to)
    {
        var length = to - from + 1;
        var count = (length / 7) * perWeek;
        var weekday = Dates.Weekday(from);
        for (var i = 0; i < length % 7; i++)
        {
            if (working[(weekday + i) % 7])
            {
                count++;
            }
        }

        return count + ChangesBetween(from, to);
    }

    private int ChangesBetween(int from, int to)
    {
        if (changedDays.Length == 0)
        {
            return 0;
        }

        return changeSums[LowerBound(to + 1)] - changeSums[LowerBound(from)];
    }

    private int LowerBound(int day)
    {
        var index = Array.BinarySearch(changedDays, day);
        return index >= 0 ? index : ~index;
    }

    private int Estimate(long count) => perWeek == 0 ? Dates.SearchDays : (int)Math.Min(Dates.MaxDay, ((count / perWeek) + 2) * 7);

    private DateOnly Forward(int day, long count)
    {
        var first = day + 1;
        if (first > Dates.MaxDay)
        {
            throw Dates.OutOfRange();
        }

        var high = (int)Math.Min(Dates.MaxDay, (long)first + Estimate(count) - 1);
        long found = Count(first, high);
        while (found < count)
        {
            if (high == Dates.MaxDay)
            {
                throw Dates.OutOfRange();
            }

            var next = Math.Min(Dates.MaxDay, high + Dates.SearchDays);
            var more = Count(high + 1, next);
            if ((more == 0) && (next - high >= Dates.SearchDays))
            {
                throw Dates.NoWorkingDay();
            }

            found += more;
            high = next;
        }

        var low = first;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (Count(first, middle) >= count)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return DateOnly.FromDayNumber(low);
    }

    private DateOnly Backward(int day, long count)
    {
        var last = day - 1;
        if (last < 0)
        {
            throw Dates.OutOfRange();
        }

        var low = (int)Math.Max(0, (long)last - Estimate(count) + 1);
        long found = Count(low, last);
        while (found < count)
        {
            if (low == 0)
            {
                throw Dates.OutOfRange();
            }

            var next = Math.Max(0, low - Dates.SearchDays);
            var more = Count(next, low - 1);
            if ((more == 0) && (low - next >= Dates.SearchDays))
            {
                throw Dates.NoWorkingDay();
            }

            found += more;
            low = next;
        }

        var high = last;
        while (low < high)
        {
            var middle = low + ((high - low + 1) / 2);
            if (Count(middle, last) >= count)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return DateOnly.FromDayNumber(low);
    }
}
